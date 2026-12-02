import { initializeApp } from "https://www.gstatic.com/firebasejs/10.14.1/firebase-app.js";
import { getDatabase, ref, onValue, set } from "https://www.gstatic.com/firebasejs/10.14.1/firebase-database.js";
import { firebaseConfig, stationId as defaultStationId } from "./config.js";

const sid = new URLSearchParams(location.search).get("station") || defaultStationId || "station1";

const titleEl = document.getElementById("title");
const subEl = document.getElementById("sub");
const optionsEl = document.getElementById("options");
const measureEl = document.getElementById("measure");
const remainEl = document.getElementById("remain-value");
const countRowEl = document.getElementById("count-row");
const countEl = document.getElementById("count-value");
const waitingEl = document.getElementById("waiting");
const waitingTextEl = document.getElementById("waiting-text");
const exitFooterEl = document.getElementById("exit-footer");
const exitBtnEl = document.getElementById("btn-exit-main");
const offlineOverlayEl = document.getElementById("offline-overlay");
const offlineTitleEl = document.getElementById("offline-title");
const offlineSubEl = document.getElementById("offline-sub");

// 큰 화면(Unity)의 같은 기능 버튼과 같은 색. 목록에 없으면 베이지(선택지·이전/다음).
const BUTTON_COLOR = {
  start: "yellow", ok: "yellow", ready: "yellow", resume: "yellow", save: "yellow", again: "yellow",
  go_gym: "yellow", start_ex: "yellow", route_go: "yellow", close_benefit: "yellow",
  go_squat: "green", toggle_guide: "green", toggle_auto: "green",
  stop_ex: "red", route_end: "red",
  part_survey: "navy", go_intro: "red", home: "navy", rotate_cam: "navy",
};

const EMERGENCY_IDS = new Set(["stop_ex", "go_intro"]);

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
let unlockTimer = null;
let wakeLock = null;

function clearUnlockTimer() {
  if (unlockTimer !== null) {
    clearTimeout(unlockTimer);
    unlockTimer = null;
  }
}

function unlockButtons() {
  clearUnlockTimer();
  locked = false;
  optionsEl.querySelectorAll(".opt-btn").forEach((b) => {
    b.classList.remove("on", "locked");
  });
  if (exitBtnEl) exitBtnEl.classList.remove("on");
}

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

if (exitBtnEl) {
  exitBtnEl.addEventListener("click", (e) => {
    e.preventDefault();
    press({ id: "go_intro", label: "그만하기 · 메인으로 나가기" }, exitBtnEl);
  });
}

function setOffline(isOffline, title, sub) {
  if (!offlineOverlayEl) return;
  offlineTitleEl.textContent = title || "연결 중이에요…";
  offlineSubEl.textContent = sub || "잠시만 기다려 주세요";
  offlineOverlayEl.hidden = !isOffline;
}

function showWaiting(msg) {
  clearUnlockTimer();
  current = null;
  locked = false;
  titleEl.textContent = "미리와봄";
  setSub("");
  optionsEl.hidden = true;
  optionsEl.innerHTML = "";
  measureEl.hidden = true;
  waitingEl.hidden = false;
  if (exitFooterEl) exitFooterEl.hidden = true;
  if (exitBtnEl) exitBtnEl.classList.remove("on");
  waitingTextEl.textContent = msg || "큰 화면을 보고 잠시만 기다려 주세요.";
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
  if (!current || !db) return;
  // '운동 그만하기(stop_ex)' 및 '메인으로 나가기(go_intro)'는 잠금 중이어도 즉시 누를 수 있게 허용
  if (locked && !EMERGENCY_IDS.has(opt.id)) return;

  locked = true;
  clearUnlockTimer();
  const allBtns = optionsEl.querySelectorAll(".opt-btn");
  allBtns.forEach((b) => {
    b.classList.remove("on", "locked");
    if (b === btnEl) b.classList.add("on");
    else b.classList.add("locked");
  });
  if (exitBtnEl) {
    exitBtnEl.classList.toggle("on", btnEl === exitBtnEl);
  }

  // 네트워크 지연·seq 경합 등으로 새 화면이 오지 않아도 버튼이 영구 잠기지 않도록 자동 해제
  unlockTimer = setTimeout(() => {
    unlockButtons();
  }, 1800);

  if (typeof navigator.vibrate === "function") {
    navigator.vibrate(30);
  }
  acquireWakeLock();

  set(ref(db, `stations/${sid}/input`), {
    id: String(opt.id),
    seq: Number(current.seq),
    ts: Date.now(),
  }).catch((err) => {
    console.warn("[MiriRemote] 입력 전송 실패:", err);
    unlockButtons();
  });
}

function render(ui) {
  clearUnlockTimer();
  titleEl.textContent = ui.title || "";
  setSub(ui.sub);

  const opts = Array.isArray(ui.options) ? ui.options.slice(0, 7) : [];
  const hasRemain = ui.info && typeof ui.info.remain === "number" && ui.info.remain >= 0;
  const alreadyHasExitOpt = opts.some((o) => o && o.id === "go_intro");
  const isIntroStep = ui.step === "intro";

  if (exitFooterEl) {
    exitFooterEl.hidden = isIntroStep || alreadyHasExitOpt;
  }
  if (exitBtnEl) {
    exitBtnEl.classList.remove("on");
  }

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
      // iPad Safari에서 손가락 미세 흔들림으로 pointerup이 취소되는 문제 방지 (touch-action: manipulation으로 지연 없음)
      btn.addEventListener("click", (e) => {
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

function boot() {
  acquireWakeLock();

  if (!firebaseConfig || !firebaseConfig.databaseURL || firebaseConfig.databaseURL.trim() === "") {
    console.warn("[MiriRemote] config.js의 firebaseConfig.databaseURL이 비어 있습니다.");
    setOffline(true, "Firebase 설정 필요", "Tools/remote/config.js에 databaseURL을 넣어 주세요.");
    return;
  }

  try {
    const app = initializeApp(firebaseConfig);
    db = getDatabase(app);

    onValue(ref(db, ".info/connected"), (snap) => {
      setOffline(!snap.val());
    });

    onValue(ref(db, `stations/${sid}/ui`), (snap) => {
      const ui = snap.val();
      if (!ui) {
        showWaiting("큰 화면이 시작되기를 기다리고 있어요…");
        return;
      }
      if (current && ui.seq === current.seq && ui.step === current.step && ui.title === current.title) {
        current = ui;
        if (ui.sub && String(ui.sub).trim() !== "") setSub(ui.sub);
        updateInfo(ui.info, ui.step);
        return;
      }
      clearUnlockTimer();
      current = ui;
      locked = false;
      render(ui);
    });
  } catch (err) {
    console.error("[MiriRemote] Firebase 초기화 실패:", err);
    setOffline(true, "연결 오류", "인터넷과 Firebase 설정을 확인해 주세요.");
  }
}

boot();
