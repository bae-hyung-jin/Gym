// 미리와봄 Firebase Realtime Database 단일 연결 모듈 (P3-2)
// 담당: stations/{code}/ui 쓰기, stations/{code}/input·owner 구독, stations/{emgSid}/emg 구독, .info/connected, records/{yyyy-MM-dd} 저장·구독
//
// [리모컨 짝짓기] 예전에는 모든 화면과 리모컨이 같은 stations/station1을 써서, 리모컨 주소를 연 사람이면 누구나
// 남의 화면을 바꿀 수 있었다. 이제 큰 화면이 켜질 때마다 4자리 연결 번호를 새로 만들어 화면 오른쪽 위에 작은 배지로 띄우고,
// 배지를 누르면 중앙에 큰 QR 팝업이 열려 멀리서도 편하게 찍을 수 있다.
// ui·input은 stations/{번호} 아래에서만 주고받는다. 같은 번호로 처음 들어온 리모컨이 owner가 되고, 다른 리모컨의 입력은 무시한다.
// 근전도(ESP32)는 기기에 박힌 고정 경로를 쓰므로 stations/{stationId}/emg를 그대로 구독한다.
import { initializeApp } from "https://www.gstatic.com/firebasejs/10.14.1/firebase-app.js";
import { getDatabase, ref, onValue, set, push, get, onDisconnect } from "https://www.gstatic.com/firebasejs/10.14.1/firebase-database.js";
import { firebaseConfig, stationId as defaultStationId, remoteUrl } from "./config.js";

const params = new URLSearchParams(location.search);
const emgSid = params.get("station") || defaultStationId || "station1";
const CODE_KEY = "miri.pairCode";
const STALE_MS = 10 * 60 * 1000; // 10분 넘게 갱신이 없는 번호는 비어 있는 것으로 본다

let code = null;           // 이 화면의 연결 번호 (stations/{code})
let ownerCid = null;       // 이 화면을 조종하는 리모컨 id (없으면 아직 연결된 리모컨 없음)
let currentStep = "";      // 현재 Unity 화면 step (우상단 버튼과 안 겹치게 배지 위치 조정)
let modalOpen = false;     // 중앙 QR 팝업 열림 여부
let escListenerBound = false;
let db = null;
let unity = null;
let initialized = false;
let pendingUiJson = null;

function safeSend(method, payload) {
  const inst = unity || window.unityInstance;
  if (!inst) return;
  try {
    inst.SendMessage("MiriBridge", method, payload);
  } catch (_) {
    // MiriBridge가 없는 다른 씬(intro, AIGym 등)에서는 조용히 무시
  }
}

function getTodayKey() {
  const d = new Date();
  const y = d.getFullYear();
  const m = String(d.getMonth() + 1).padStart(2, "0");
  const day = String(d.getDate()).padStart(2, "0");
  return `${y}-${m}-${day}`;
}

window.miriPublishUi = function (json) {
  pendingUiJson = json;
  let ui;
  try {
    ui = JSON.parse(json);
  } catch (err) {
    console.warn("[MiriFirebase] ui JSON 파싱 실패:", err);
    return;
  }
  if (ui && typeof ui.step === "string" && ui.step !== currentStep) {
    currentStep = ui.step;
    updatePairPosition();
  }
  if (!db || !code) return;
  ui.ts = Date.now();
  set(ref(db, `stations/${code}/ui`), ui).catch((err) => {
    console.warn("[MiriFirebase] ui 쓰기 실패:", err);
  });
};

window.miriSaveRecord = function (json) {
  if (!db) {
    console.warn("[MiriFirebase] Firebase 미연결로 기록 저장 생략");
    return;
  }
  try {
    const rec = JSON.parse(json);
    if (!rec.ts || rec.ts <= 0) rec.ts = Date.now();
    const today = getTodayKey();
    push(ref(db, `records/${today}`), {
      nick: String(rec.nick || "").slice(0, 20),
      age: String(rec.age || "70-74"),
      sex: rec.sex === "M" ? "M" : "F",
      count: Math.max(0, Math.min(60, Math.round(Number(rec.count) || 0))),
      ts: Number(rec.ts) || Date.now(),
      team: !!rec.team,
    }).catch((err) => {
      console.warn("[MiriFirebase] 기록 저장 실패:", err);
    });
  } catch (err) {
    console.warn("[MiriFirebase] 기록 JSON 파싱 실패:", err);
  }
};

// ---------------------------------------------------------------------------
// 리모컨 짝짓기
// ---------------------------------------------------------------------------

function randomCode() {
  // 0000~9999. 어르신이 읽고 누르기 쉬운 4자리 숫자
  const n = crypto.getRandomValues(new Uint32Array(1))[0] % 10000;
  return String(n).padStart(4, "0");
}

// 다른 화면이 지금 쓰고 있는 번호인지 확인 (최근 10분 안에 ui가 갱신됐으면 사용 중)
async function isCodeBusy(c) {
  try {
    const snap = await get(ref(db, `stations/${c}/ui`));
    const ui = snap.val();
    return !!(ui && typeof ui.ts === "number" && Date.now() - ui.ts < STALE_MS);
  } catch (_) {
    return false;
  }
}

async function chooseCode() {
  // 같은 탭에서 새로 고침하면 번호를 그대로 써서, 짝지어 둔 리모컨이 계속 이어지게 한다
  let saved = null;
  try { saved = sessionStorage.getItem(CODE_KEY); } catch (_) {}
  if (saved && /^\d{4}$/.test(saved)) return saved;

  let c = randomCode();
  for (let i = 0; i < 8 && (await isCodeBusy(c)); i++) c = randomCode();
  try { sessionStorage.setItem(CODE_KEY, c); } catch (_) {}
  return c;
}

// 큰 화면 탭이 닫히거나 인터넷이 끊기면 이 번호의 ui·input·owner를 지워, 리모컨이 "큰 화면이 꺼졌어요"로 바뀌게 한다
function armDisconnectCleanup() {
  if (!db || !code) return;
  for (const key of ["ui", "input", "owner"]) {
    onDisconnect(ref(db, `stations/${code}/${key}`)).remove().catch(() => {});
  }
}

async function startPairing() {
  code = await chooseCode();
  renderPairBadge();

  // 4-4: 유니티 페이지 시작 시 지난 input을 지워 화면이 저절로 넘어가는 것을 방지
  set(ref(db, `stations/${code}/input`), null).catch((err) => {
    console.warn("[MiriFirebase] 초기 input 정리 실패:", err);
  });

  armDisconnectCleanup();

  // Unity가 번호가 정해지기 전에 발행한 UI가 있으면 즉시 동기화
  if (pendingUiJson) {
    window.miriPublishUi(pendingUiJson);
  }

  // 이 화면을 조종하는 리모컨 (먼저 들어온 리모컨이 owner를 적는다)
  onValue(ref(db, `stations/${code}/owner`), (snap) => {
    const v = snap.val();
    const prevOwner = ownerCid;
    ownerCid = v && typeof v.cid === "string" ? v.cid : null;
    // 방금 리모컨이 연결되면 열려 있던 QR 팝업을 자동으로 닫아 운동 화면을 바로 보여 준다
    if (!prevOwner && ownerCid && modalOpen) {
      closePairModal();
    }
    renderPairBadge();
    if (modalOpen) renderPairModal();
  }, (err) => {
    console.warn("[MiriFirebase] owner 구독 오류:", err);
  });

  // 1) 아이패드 입력 구독 -> OnRemote (짝지은 리모컨의 입력만)
  onValue(ref(db, `stations/${code}/input`), (snap) => {
    const v = snap.val();
    if (!v || typeof v !== "object") return;
    // owner가 정해져 있으면 그 리모컨 입력만 받는다.
    // (Firebase 규칙을 아직 올리지 않아 owner를 못 쓰는 동안은 번호만으로 구분한다)
    if (ownerCid && v.cid !== ownerCid) {
      console.info("[MiriFirebase] 짝짓지 않은 리모컨 입력 무시");
      return;
    }
    safeSend("OnRemote", JSON.stringify({
      id: String(v.id || ""),
      seq: Number(v.seq) || 0,
      ts: Number(v.ts) || 0,
    }));
  }, (err) => {
    console.warn("[MiriFirebase] input 구독 오류:", err);
  });

  console.info(`[MiriFirebase] 리모컨 연결 번호 ${code}`);
}

// 화면 오른쪽 위 작은 배지 + 클릭 시 중앙 QR 팝업
// (하단 트레이너 코칭 말풍선·캐릭터와 겹치지 않도록 우상단에 작은 알약으로 두고, 필요할 때만 QR을 크게 띄운다)
const GYM_TOP_RIGHT_STEPS = new Set(["gym_parts", "gym_machines", "gym_at_machine", "gym_route"]);
const FREE_TOP_RIGHT_STEPS = new Set([
  "", "intro", "how_to", "gx_studio",
  "gym_exercising", "gym_survey", "gym_result", "gym_video", "gym_benefit",
]);

const QR_MINI_ICON =
  `<svg class="pair-icon" viewBox="0 0 20 20" aria-hidden="true">` +
  `<rect x="2" y="2" width="6" height="6" rx="1" fill="none" stroke="currentColor" stroke-width="2"/>` +
  `<rect x="12" y="2" width="6" height="6" rx="1" fill="none" stroke="currentColor" stroke-width="2"/>` +
  `<rect x="2" y="12" width="6" height="6" rx="1" fill="none" stroke="currentColor" stroke-width="2"/>` +
  `<rect x="12" y="12" width="2.5" height="2.5" fill="currentColor"/>` +
  `<rect x="15.5" y="15.5" width="2.5" height="2.5" fill="currentColor"/>` +
  `<rect x="15.5" y="12" width="2.5" height="2.5" fill="currentColor"/>` +
  `</svg>`;

function remoteLink() {
  const base = (remoteUrl || "").trim();
  if (!base) return "";
  return `${base}${base.includes("?") ? "&" : "?"}code=${code}`;
}

function buildQrSvg(cellSize) {
  const link = remoteLink();
  if (!link || typeof window.qrcode !== "function") return "";
  try {
    const qr = window.qrcode(0, "M");
    qr.addData(link);
    qr.make();
    return qr.createSvgTag({ cellSize, margin: 2 });
  } catch (err) {
    console.warn("[MiriFirebase] QR 만들기 실패:", err);
    return "";
  }
}

function pairOffsetClass() {
  if (GYM_TOP_RIGHT_STEPS.has(currentStep)) return "offset-gym";
  if (!FREE_TOP_RIGHT_STEPS.has(currentStep)) return "offset-station";
  return "";
}

function updatePairPosition() {
  const el = document.getElementById("miri-pair");
  if (!el) return;
  el.classList.remove("offset-gym", "offset-station");
  const cls = pairOffsetClass();
  if (cls) el.classList.add(cls);
}

function bindEscHandler() {
  if (escListenerBound) return;
  escListenerBound = true;
  // 캡처 단계에서 가로채 QR 팝업을 닫을 때 Unity의 ESC(운동 그만하기)가 같이 눌리지 않게 한다
  window.addEventListener("keydown", (e) => {
    if (e.key === "Escape" && modalOpen) {
      e.preventDefault();
      e.stopImmediatePropagation();
      closePairModal();
    }
  }, true);
}

function openPairModal() {
  if (!code) return;
  modalOpen = true;
  bindEscHandler();
  renderPairModal();
}

function closePairModal() {
  modalOpen = false;
  const modal = document.getElementById("miri-pair-modal");
  if (modal) modal.remove();
}

function renderPairModal() {
  if (!code || !modalOpen) return;
  let modal = document.getElementById("miri-pair-modal");
  if (!modal) {
    modal = document.createElement("div");
    modal.id = "miri-pair-modal";
    modal.setAttribute("role", "dialog");
    modal.setAttribute("aria-modal", "true");
    modal.setAttribute("aria-label", "리모컨 연결 QR");
    modal.addEventListener("click", (e) => {
      e.stopPropagation();
      if (e.target === modal) closePairModal();
    });
    modal.addEventListener("pointerdown", (e) => e.stopPropagation());
    document.body.appendChild(modal);
  }

  const digits = code.split("").join(" ");
  const qrSvg = buildQrSvg(6);
  const statusHtml = ownerCid
    ? `<div class="pair-modal-status paired"><span class="pair-dot"></span>리모컨 연결됨</div>`
    : `<div class="pair-modal-status waiting">리모컨 연결 대기 중</div>`;

  modal.innerHTML =
    `<div class="pair-modal-card">` +
      statusHtml +
      `<div class="pair-modal-title">리모컨 연결 번호</div>` +
      (qrSvg ? `<div class="pair-modal-qr">${qrSvg}</div>` : "") +
      `<div class="pair-modal-code">${digits}</div>` +
      `<div class="pair-modal-hint">${qrSvg ? "휴대폰·아이패드 카메라로 찍거나<br>리모컨 화면에 위 번호를 눌러 주세요" : "리모컨 화면에 위 번호를 눌러 주세요"}</div>` +
      `<button type="button" class="pair-modal-close">닫기</button>` +
    `</div>`;

  const closeBtn = modal.querySelector(".pair-modal-close");
  if (closeBtn) {
    closeBtn.addEventListener("click", (e) => {
      e.stopPropagation();
      closePairModal();
    });
  }
}

function renderPairBadge() {
  if (!code) return;
  let el = document.getElementById("miri-pair");
  if (!el) {
    el = document.createElement("button");
    el.id = "miri-pair";
    el.type = "button";
    el.setAttribute("aria-live", "polite");
    el.addEventListener("pointerdown", (e) => e.stopPropagation());
    el.addEventListener("click", (e) => {
      e.stopPropagation();
      if (modalOpen) closePairModal();
      else openPairModal();
    });
    document.body.appendChild(el);
  }

  const digits = code.split("").join(" ");
  const offsetCls = pairOffsetClass();
  if (ownerCid) {
    el.className = `paired${offsetCls ? " " + offsetCls : ""}`;
    el.setAttribute("aria-label", `리모컨 연결됨 ${code}. 누르면 QR 코드 보기`);
    el.innerHTML =
      `<span class="pair-dot"></span>` +
      `<span class="pair-small">리모컨 연결됨 · ${digits}</span>`;
    return;
  }

  el.className = `waiting${offsetCls ? " " + offsetCls : ""}`;
  el.setAttribute("aria-label", `리모컨 연결 번호 ${code}. 누르면 QR 코드 크게 보기`);
  el.innerHTML =
    QR_MINI_ICON +
    `<span class="pair-label">리모컨</span>` +
    `<span class="pair-code">${digits}</span>` +
    `<span class="pair-pill">QR</span>`;
}

function startFirebaseLink(unityInstance) {
  unity = unityInstance;
  if (initialized) return;

  if (!firebaseConfig || !firebaseConfig.databaseURL || firebaseConfig.databaseURL.trim() === "") {
    console.warn("[MiriFirebase] config.js의 firebaseConfig.databaseURL이 비어 있어 Firebase 연결을 생략합니다.");
    safeSend("OnRemoteStatus", "offline");
    return;
  }

  try {
    const app = initializeApp(firebaseConfig);
    db = getDatabase(app);
    initialized = true;

    // 연결 번호를 정한 뒤 ui 발행·input 구독을 시작한다 (번호가 정해지기 전 ui는 pendingUiJson에 쌓였다가 보낸다)
    startPairing().catch((err) => {
      console.warn("[MiriFirebase] 리모컨 연결 번호 준비 실패:", err);
    });

    // 2) 온라인/오프라인 상태 -> OnRemoteStatus
    //    잠깐 끊겼다 다시 붙으면 onDisconnect가 ui를 지웠을 수 있으니 마지막 ui를 다시 올린다
    onValue(ref(db, ".info/connected"), (snap) => {
      const online = !!snap.val();
      safeSend("OnRemoteStatus", online ? "online" : "offline");
      if (online && code) {
        armDisconnectCleanup();
        if (pendingUiJson) window.miriPublishUi(pendingUiJson);
      }
    });

    // 3) 근전도(ESP32) 구독 -> OnEmg (4-2 고정 경로: stations/{stationId}/emg, 리모컨 번호와 상관없음)
    onValue(ref(db, `stations/${emgSid}/emg`), (snap) => {
      const v = snap.val();
      if (!v || typeof v !== "object") return;
      safeSend("OnEmg", JSON.stringify({
        l: Number(v.l) || 0,
        r: Number(v.r) || 0,
        ms: Number(v.ms) || 0,
      }));
    }, (err) => {
      console.warn("[MiriFirebase] emg 구독 오류:", err);
    });

    // 4) 오늘의 기록 구독 -> OnRecords ({ items: [...] })
    const today = getTodayKey();
    onValue(ref(db, `records/${today}`), (snap) => {
      const val = snap.val();
      const items = [];
      if (val && typeof val === "object") {
        for (const key of Object.keys(val)) {
          const r = val[key];
          if (!r || typeof r !== "object") continue;
          items.push({
            nick: String(r.nick || ""),
            age: String(r.age || ""),
            sex: r.sex === "M" ? "M" : "F",
            count: Number(r.count) || 0,
            ts: Number(r.ts) || 0,
            team: !!r.team,
          });
        }
      }
      safeSend("OnRecords", JSON.stringify({ items }));
    }, (err) => {
      console.warn("[MiriFirebase] records 구독 오류:", err);
    });

    console.info(`[MiriFirebase] 연결 완료 (emg station=${emgSid}, today=${today})`);
  } catch (err) {
    console.warn("[MiriFirebase] 초기화 실패:", err);
    safeSend("OnRemoteStatus", "offline");
  }
}

window.MiriFirebaseLink = { start: startFirebaseLink };
