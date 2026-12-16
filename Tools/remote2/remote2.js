import { initializeApp } from "https://www.gstatic.com/firebasejs/10.14.1/firebase-app.js";
import { getDatabase, ref, onValue, set, runTransaction } from "https://www.gstatic.com/firebasejs/10.14.1/firebase-database.js";
import { firebaseConfig } from "./config.js";

// [리모컨 짝짓기] 큰 화면마다 4자리 연결 번호가 있고, 리모컨은 그 번호(stations/{번호})로만 주고받는다.
// 번호는 QR 주소의 ?code= 로 오거나, 숫자 버튼으로 넣는다. 같은 번호에 먼저 들어온 리모컨이 owner가 된다.
const CODE_KEY = "miri.remoteCode";
const CID_KEY = "miri.remoteCid";

function readCodeFromUrl() {
  const c = new URLSearchParams(location.search).get("code");
  return c && /^\d{4}$/.test(c) ? c : null;
}

function loadCid() {
  // 이 기기를 구분하는 id. 새로 고침해도 같은 리모컨으로 이어지도록 기기에 저장한다
  let id = null;
  try { id = localStorage.getItem(CID_KEY); } catch (_) {}
  if (!id) {
    const bytes = crypto.getRandomValues(new Uint8Array(8));
    id = "r" + Array.from(bytes, (b) => b.toString(16).padStart(2, "0")).join("");
    try { localStorage.setItem(CID_KEY, id); } catch (_) {}
  }
  return id;
}

const cid = loadCid();
let sid = readCodeFromUrl();
if (sid) {
  try { sessionStorage.setItem(CODE_KEY, sid); } catch (_) {}
} else {
  try { sid = sessionStorage.getItem(CODE_KEY); } catch (_) {}
}

const titleEl = document.getElementById("title");
const subEl = document.getElementById("sub");
const optionsEl = document.getElementById("options");
const measureEl = document.getElementById("measure");
const remainEl = document.getElementById("remain-value");
const countRowEl = document.getElementById("count-row");
const countEl = document.getElementById("count-value");
const waitingEl = document.getElementById("waiting");
const waitingTextEl = document.getElementById("waiting-text");
const offlineOverlayEl = document.getElementById("offline-overlay");
const offlineTitleEl = document.getElementById("offline-title");
const offlineSubEl = document.getElementById("offline-sub");
const rekeyBtn = document.getElementById("rekey-btn");
const pairEl = document.getElementById("pair");
const pairDigitEls = Array.from(document.querySelectorAll(".pair-digit"));
const pairErrorEl = document.getElementById("pair-error");
const keypadEl = document.getElementById("keypad");
const homeBtn = document.getElementById("home-btn");

// 시험 모드: ?demo=parts|intro|measure|survey|result|video|pair 이면 Firebase 없이 가짜 화면을 그리고, 누른 버튼은 콘솔에만 찍는다
const DEMO = new URLSearchParams(location.search).get("demo");
const DEMO_UI = {
  parts: {
    seq: 1, step: "parts", title: "어느 부위를 운동할까요?", sub: "추천 운동 · 1 / 4",
    options: [
      { id: "part_survey", label: "맞춤 코스 선택" },
      { id: "part_upper", label: "가슴 · 팔 운동" },
      { id: "part_back", label: "등 · 바른 자세" },
      { id: "part_legs", label: "허벅지 · 무릎" },
      { id: "part_cardio", label: "계단 · 숨 차는 체력" },
      { id: "go_squat", label: "의자 앉았다 일어나기" },
      { id: "go_grip", label: "주먹 꽉 쥐기" },
    ],
  },
  intro: {
    seq: 1, step: "intro", title: "미리와봄에 오신 걸 환영해요",
    options: [{ id: "start", label: "시작하기" }, { id: "how_to", label: "사용 방법" }],
  },
  measure: { seq: 1, step: "measure", title: "의자 앉았다 일어나기", options: [], info: { remain: 30, count: 5 } },
  survey: {
    seq: 1, step: "gym_survey", title: "오늘 불편한 부위가 있으신가요?", sub: "여러 개 골라도 돼요 · 다 고르면 '분석받기'",
    options: [
      { id: "pain_0", label: "✓ 허리 (숙이기 불편해요)" },
      { id: "pain_1", label: "✓ 무릎 (굽히기 불편해요)" },
      { id: "pain_2", label: "어깨·팔 (팔을 들기 불편해요)" },
      { id: "pain_3", label: "하체·체력 (오래 서 있기 힘들어요)" },
      { id: "pain_4", label: "불편한 곳 없음 (자유 탐색)" },
      { id: "analyze", label: "분석받기" },
      { id: "back_parts", label: "← 뒤로" },
    ],
  },
  result: {
    seq: 1, step: "gym_result", title: "허리를 편안하게 지키는 좌식 균형 코스예요!",
    sub: "1단계 · 앉아서 가슴 운동 (체스트프레스)\n2단계 · 허벅지 안쪽 운동 (힙 어덕션)\n3단계 · 허벅지 앞 운동 (레그 익스텐션)\n4단계 · 팔 운동 (암컬 머신)",
    options: [{ id: "route_start", label: "추천 코스 시작하기" }, { id: "video_course", label: "루틴 영상보기" }, { id: "part_survey", label: "← 다시 고르기" }],
  },
  video: {
    seq: 1, step: "gym_video", title: "2단계 · 허벅지 안쪽 운동 (힙 어덕션)", sub: "2 / 4 · 큰 화면을 보세요",
    options: [
      { id: "video_prev", label: "< 이전" }, { id: "video_replay", label: "다시 보기" },
      { id: "video_next", label: "다음 >" }, { id: "video_close", label: "닫고 헬스장으로 돌아가기" },
    ],
  },
};

// '메인으로' 버튼: 연결 전·번호 화면·기다림 화면, 처음 화면(intro), 목록에 go_intro가 이미 있으면 숨긴다 (자리는 유지)
function updateHome(ui) {
  const opts = ui && Array.isArray(ui.options) ? ui.options : [];
  const show = !!ui && ui.step !== "intro" && !opts.some((o) => o && o.id === "go_intro");
  homeBtn.style.visibility = show ? "visible" : "hidden";
  homeBtn.classList.remove("on");
}

// 큰 화면(Unity)의 같은 기능 버튼과 같은 색. 목록에 없으면 베이지(선택지·이전/다음).
const BUTTON_COLOR = {
  start: "yellow", ok: "yellow", how_to_close: "yellow", ready: "yellow", resume: "yellow", save: "yellow", again: "yellow",
  go_gym: "yellow", start_ex: "yellow", route_go: "yellow", close_benefit: "yellow", analyze: "yellow",
  go_squat: "green", go_grip: "green", toggle_guide: "green", toggle_auto: "green",
  squat_soon: "soon", // 준비 중: 회색이고 눌리지 않는다
  stop_ex: "red", route_end: "red",
  part_survey: "navy", how_to: "navy", go_intro: "navy", home: "navy", rotate_cam: "navy",
};

// "추천 운동 · 1 / 4"처럼 단계 숫자가 든 짧은 부제는 큰 화면처럼 노란 배지로 보여 준다
function setSub(text) {
  const t = text ? String(text).trim() : "";
  subEl.textContent = t;
  subEl.hidden = t === "";
  subEl.classList.toggle("chip", t.length <= 20 && /\d+\s*\/\s*\d+/.test(t));
}

let db = null;
let current = null;
let locked = false;
let wakeLock = null;

let lastUi = null;          // 이 번호의 최신 ui (없으면 큰 화면이 꺼졌거나 번호가 틀림)
let ownerCid = null;        // 이 번호를 조종하는 리모컨 id
let lockSupported = true;   // Firebase 규칙에 owner가 없으면 false (번호만으로 구분)
let claiming = false;
let unsubs = [];
let typed = "";

async function acquireWakeLock() {
  if (!("wakeLock" in navigator)) return;
  try {
    wakeLock = await navigator.wakeLock.request("screen");
  } catch (_) {
    // iOS/배터리 절약 모드 등에서 거절되면 조용히 무시
  }
}

document.addEventListener("visibilitychange", () => {
  if (document.visibilityState === "visible") {
    acquireWakeLock();
  }
});

// 핀치 줌/더블탭 확대 추가 방지 (iPad Safari 대응)
document.addEventListener("gesturestart", (e) => e.preventDefault());

function setOffline(isOffline, title, sub) {
  if (!offlineOverlayEl) return;
  offlineTitleEl.textContent = title || "연결 중이에요…";
  offlineSubEl.textContent = sub || "잠시만 기다려 주세요";
  offlineOverlayEl.hidden = !isOffline;
}

function showWaiting(msg, showRekey = false) {
  current = null;
  locked = false;
  updateHome(null);
  titleEl.textContent = "미리와봄";
  setSub("");
  optionsEl.hidden = true;
  optionsEl.innerHTML = "";
  measureEl.hidden = true;
  pairEl.hidden = true;
  document.getElementById("app").classList.remove("pairing");
  waitingEl.hidden = false;
  waitingTextEl.textContent = msg || "큰 화면을 보고 잠시만 기다려 주세요.";
  rekeyBtn.hidden = !showRekey;
}

function updateInfo(info, step) {
  if (!info || typeof info.remain !== "number" || info.remain < 0) return;

  if (step === "countdown") {
    remainEl.textContent = info.remain > 0 ? `${info.remain}` : "시작!";
    countRowEl.hidden = true;
  } else {
    remainEl.textContent = `${Math.max(0, Math.round(info.remain))}초`;
    if (typeof info.count === "number" && info.count >= 0) {
      countRowEl.hidden = false;
      countEl.textContent = `${info.count}회`;
    } else {
      countRowEl.hidden = true;
    }
  }
}

function press(opt, btnEl) {
  if (DEMO) {
    console.log("[remote2] 시험 모드 입력:", { id: String(opt.id), seq: current ? Number(current.seq) : null });
    return;
  }
  if (locked || !current || !db) return;
  locked = true;
  btnEl.classList.add("on");
  const allBtns = optionsEl.querySelectorAll(".opt-btn");
  allBtns.forEach((b) => {
    if (b !== btnEl) b.classList.add("locked");
  });

  if (typeof navigator.vibrate === "function") {
    navigator.vibrate(30);
  }
  acquireWakeLock();

  set(ref(db, `stations/${sid}/input`), {
    id: String(opt.id),
    seq: Number(current.seq),
    ts: Date.now(),
    cid,
  }).catch((err) => {
    console.warn("[remote2] 입력 전송 실패:", err);
    locked = false;
    btnEl.classList.remove("on");
    allBtns.forEach((b) => b.classList.remove("locked"));
  });
}

function render(ui) {
  document.getElementById("app").classList.remove("pairing");
  updateHome(ui);
  pairEl.hidden = true;
  rekeyBtn.hidden = true;
  titleEl.textContent = ui.title || "";
  setSub(ui.sub);

  const opts = Array.isArray(ui.options) ? ui.options.slice(0, 7) : [];
  const hasRemain = ui.info && typeof ui.info.remain === "number" && ui.info.remain >= 0;

  if (opts.length > 0) {
    measureEl.hidden = true;
    waitingEl.hidden = true;
    optionsEl.hidden = false;
    optionsEl.className = `options count-${opts.length}`;
    optionsEl.innerHTML = "";

    for (const opt of opts) {
      const btn = document.createElement("button");
      btn.type = "button";
      btn.className = "opt-btn";
      btn.textContent = opt.label || opt.id;
      const color = BUTTON_COLOR[opt.id];
      if (color) btn.classList.add(color);
      if (color === "soon") btn.disabled = true;
      else btn.addEventListener("pointerup", (e) => {
        e.preventDefault();
        press(opt, btn);
      });
      optionsEl.appendChild(btn);
    }
  } else if (hasRemain) {
    optionsEl.hidden = true;
    optionsEl.innerHTML = "";
    waitingEl.hidden = true;
    measureEl.hidden = false;
    updateInfo(ui.info, ui.step);
  } else {
    optionsEl.hidden = true;
    optionsEl.innerHTML = "";
    measureEl.hidden = true;
    waitingEl.hidden = false;
    waitingTextEl.textContent = ui.sub || "큰 화면을 보며 천천히 움직여 주세요.";
  }
}

// ---------------------------------------------------------------------------
// 연결 번호 넣기
// ---------------------------------------------------------------------------

function drawTyped() {
  pairDigitEls.forEach((el, i) => {
    el.textContent = typed[i] || "";
    el.classList.toggle("filled", i < typed.length);
  });
}

function showPair(errorMsg) {
  unsubscribeAll();
  sid = null;
  current = null;
  locked = false;
  typed = "";
  drawTyped();
  updateHome(null);
  titleEl.textContent = "큰 화면의 번호 4자리를 눌러 주세요";
  document.getElementById("app").classList.add("pairing");
  setSub("");
  optionsEl.hidden = true;
  optionsEl.innerHTML = "";
  measureEl.hidden = true;
  waitingEl.hidden = true;
  pairEl.hidden = false;
  pairErrorEl.textContent = errorMsg || "";
  pairErrorEl.hidden = !errorMsg;
}

keypadEl.addEventListener("pointerup", (e) => {
  const btn = e.target.closest(".key");
  if (!btn) return;
  e.preventDefault();
  if (typeof navigator.vibrate === "function") navigator.vibrate(20);
  const k = btn.dataset.k;
  if (k === "del") {
    typed = typed.slice(0, -1);
  } else if (k === "ok") {
    if (typed.length === 4) connect(typed);
    else {
      pairErrorEl.textContent = "숫자 4개를 모두 눌러 주세요";
      pairErrorEl.hidden = false;
    }
    return;
  } else if (typed.length < 4) {
    typed += k;
  }
  pairErrorEl.hidden = true;
  drawTyped();
  if (typed.length === 4) connect(typed); // 4자리를 다 누르면 바로 연결
});

homeBtn.addEventListener("pointerup", (e) => {
  e.preventDefault();
  if (homeBtn.style.visibility === "hidden") return;
  press({ id: "go_intro" }, homeBtn);
});

rekeyBtn.addEventListener("pointerup", (e) => {
  e.preventDefault();
  try { sessionStorage.removeItem(CODE_KEY); } catch (_) {}
  showPair();
});

// ---------------------------------------------------------------------------
// 번호로 연결
// ---------------------------------------------------------------------------

function unsubscribeAll() {
  unsubs.forEach((u) => { try { u(); } catch (_) {} });
  unsubs = [];
  lastUi = null;
  ownerCid = null;
  claiming = false;
}

function isMine() {
  return !lockSupported || ownerCid === cid;
}

// 큰 화면이 켜져 있고 아직 아무 리모컨도 없으면 이 리모컨이 owner가 된다
function claimIfFree() {
  if (!lockSupported || claiming || !lastUi || ownerCid) return;
  claiming = true;
  const code = sid;
  runTransaction(ref(db, `stations/${code}/owner`), (cur) => {
    if (!cur || cur.cid === cid) return { cid, ts: Date.now() };
    return undefined; // 다른 리모컨이 먼저 들어옴
  }).catch((err) => {
    // 규칙에 owner가 없어 거절되면, 번호만으로 구분하는 방식으로 계속 쓴다
    console.warn("[remote2] owner 등록 실패, 번호만으로 연결합니다:", err && err.message);
    if (code === sid) {
      lockSupported = false;
      refresh();
    }
  }).finally(() => {
    claiming = false;
  });
}

// lastUi·ownerCid가 바뀔 때마다 지금 보여 줄 화면을 고른다
function refresh() {
  if (!sid) return;
  if (!lastUi) {
    showWaiting(`큰 화면을 찾고 있어요. 큰 화면 번호가 ${sid.split("").join(" ")}이 맞는지 봐 주세요.`, true);
    return;
  }
  if (lockSupported && !ownerCid) {
    showWaiting("큰 화면과 연결하고 있어요…");
    claimIfFree();
    return;
  }
  if (!isMine()) {
    showWaiting("이 화면은 다른 리모컨이 쓰고 있어요. 큰 화면 번호를 다시 확인해 주세요.", true);
    return;
  }

  const ui = lastUi;
  if (current && ui.seq === current.seq && ui.step === current.step && ui.title === current.title) {
    current = ui;
    if (ui.sub && String(ui.sub).trim() !== "") setSub(ui.sub);
    updateInfo(ui.info, ui.step);
    return;
  }
  current = ui;
  locked = false;
  render(ui);
}

function connect(code) {
  if (DEMO) {
    console.log("[remote2] 시험 모드 번호:", code);
    return;
  }
  unsubscribeAll();
  sid = code;
  lockSupported = true;
  try { sessionStorage.setItem(CODE_KEY, code); } catch (_) {}
  showWaiting("큰 화면과 연결하고 있어요…");

  unsubs.push(onValue(ref(db, `stations/${code}/ui`), (snap) => {
    if (code !== sid) return;
    const ui = snap.val();
    lastUi = ui && typeof ui === "object" ? ui : null;
    refresh();
  }));

  unsubs.push(onValue(ref(db, `stations/${code}/owner`), (snap) => {
    if (code !== sid) return;
    const v = snap.val();
    ownerCid = v && typeof v.cid === "string" ? v.cid : null;
    refresh();
  }, (err) => {
    console.warn("[remote2] owner 구독 오류:", err && err.message);
  }));
}

function boot() {
  acquireWakeLock();

  if (DEMO) {
    console.log("[remote2] 시험 모드:", DEMO);
    if (DEMO === "pair") showPair();
    else if (DEMO_UI[DEMO]) { current = DEMO_UI[DEMO]; render(current); }
    else showWaiting(`시험 모드 이름이 없어요: ${DEMO}`);
    return;
  }

  if (!firebaseConfig || !firebaseConfig.databaseURL || firebaseConfig.databaseURL.trim() === "") {
    console.warn("[remote2] config.js의 firebaseConfig.databaseURL이 비어 있습니다.");
    setOffline(true, "Firebase 설정 필요", "리모컨 폴더의 config.js에 databaseURL을 넣어 주세요.");
    return;
  }

  try {
    const app = initializeApp(firebaseConfig);
    db = getDatabase(app);

    onValue(ref(db, ".info/connected"), (snap) => {
      setOffline(!snap.val());
    });

    if (sid) connect(sid);
    else showPair();
  } catch (err) {
    console.error("[remote2] Firebase 초기화 실패:", err);
    setOffline(true, "연결 오류", "인터넷과 Firebase 설정을 확인해 주세요.");
  }
}

boot();
