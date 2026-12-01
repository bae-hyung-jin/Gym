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
const offlineOverlayEl = document.getElementById("offline-overlay");
const offlineTitleEl = document.getElementById("offline-title");
const offlineSubEl = document.getElementById("offline-sub");

let db = null;
let current = null;
let locked = false;
let wakeLock = null;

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

function showWaiting(msg) {
  current = null;
  locked = false;
  titleEl.textContent = "미리와봄";
  subEl.hidden = true;
  optionsEl.hidden = true;
  optionsEl.innerHTML = "";
  measureEl.hidden = true;
  waitingEl.hidden = false;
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
  }).catch((err) => {
    console.warn("[MiriRemote] 입력 전송 실패:", err);
    locked = false;
    btnEl.classList.remove("on");
    allBtns.forEach((b) => b.classList.remove("locked"));
  });
}

// 꾹 누르기 버튼: 누르는 동안 "id:down", 뗄 때 "id:up"을 보낸다. 같은 화면에서 여러 번 눌러도 된다.
function sendInput(id) {
  if (!current || !db) return Promise.resolve();
  return set(ref(db, `stations/${sid}/input`), {
    id: String(id),
    seq: Number(current.seq),
    ts: Date.now(),
  }).catch((err) => console.warn("[MiriRemote] 입력 전송 실패:", err));
}

function makeHoldButton(opt) {
  const btn = document.createElement("button");
  btn.type = "button";
  btn.className = "opt-btn hold";
  const main = document.createElement("span");
  main.textContent = opt.label || opt.id;
  const hint = document.createElement("span");
  hint.className = "hold-hint";
  hint.textContent = "누르고 있는 동안 움직여요";
  btn.append(main, hint);

  let down = false;
  const start = (e) => {
    e.preventDefault();
    if (down) return;
    down = true;
    btn.classList.add("holding");
    if (typeof navigator.vibrate === "function") navigator.vibrate(20);
    acquireWakeLock();
    try { btn.setPointerCapture(e.pointerId); } catch (_) {}
    sendInput(`${opt.id}:down`);
  };
  const stop = (e) => {
    if (e) e.preventDefault();
    if (!down) return;
    down = false;
    btn.classList.remove("holding");
    sendInput(`${opt.id}:up`);
  };
  btn.addEventListener("pointerdown", start);
  btn.addEventListener("pointerup", stop);
  btn.addEventListener("pointercancel", stop);
  btn.addEventListener("lostpointercapture", stop);
  btn.addEventListener("contextmenu", (e) => e.preventDefault());
  return btn;
}

function render(ui) {
  titleEl.textContent = ui.title || "";
  if (ui.sub && String(ui.sub).trim() !== "") {
    subEl.textContent = ui.sub;
    subEl.hidden = false;
  } else {
    subEl.textContent = "";
    subEl.hidden = true;
  }

  const opts = Array.isArray(ui.options) ? ui.options.slice(0, 8) : [];
  const hasRemain = ui.info && typeof ui.info.remain === "number" && ui.info.remain >= 0;

  if (opts.length > 0) {
    measureEl.hidden = true;
    waitingEl.hidden = true;
    optionsEl.hidden = false;
    optionsEl.className = `options count-${opts.length}${opts.length > 5 ? " grid" : ""}`;
    optionsEl.innerHTML = "";

    for (const opt of opts) {
      if (opt.hold) {
        optionsEl.appendChild(makeHoldButton(opt));
        continue;
      }
      const btn = document.createElement("button");
      btn.type = "button";
      btn.className = "opt-btn";
      btn.textContent = opt.label || opt.id;
      btn.addEventListener("pointerup", (e) => {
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
      if (current && ui.seq === current.seq) {
        current = ui;
        updateInfo(ui.info, ui.step);
        return;
      }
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
