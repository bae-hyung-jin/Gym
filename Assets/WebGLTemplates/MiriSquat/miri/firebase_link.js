// 미리와봄 Firebase Realtime Database 단일 연결 모듈 (P3-2)
// 담당: stations/{sid}/ui 쓰기, stations/{sid}/input·emg 구독, .info/connected, records/{yyyy-MM-dd} 저장·구독
import { initializeApp } from "https://www.gstatic.com/firebasejs/10.14.1/firebase-app.js";
import { getDatabase, ref, onValue, set, push } from "https://www.gstatic.com/firebasejs/10.14.1/firebase-database.js";
import { firebaseConfig, stationId as defaultStationId } from "./config.js";

const sid = new URLSearchParams(location.search).get("station") || defaultStationId || "station1";

let db = null;
let unity = null;
let initialized = false;
let pendingUiJson = null;

function safeSend(method, payload, warnOnError = false) {
  const inst = unity || window.unityInstance;
  if (!inst) return;
  try {
    inst.SendMessage("MiriBridge", method, payload);
  } catch (err) {
    if (warnOnError) {
      console.warn(`[MiriFirebase] SendMessage(MiriBridge.${method}) 실패:`, err);
    }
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
  if (!db) return;
  try {
    const ui = JSON.parse(json);
    ui.ts = Date.now();
    set(ref(db, `stations/${sid}/ui`), ui).catch((err) => {
      console.warn("[MiriFirebase] ui 쓰기 실패:", err);
    });
  } catch (err) {
    console.warn("[MiriFirebase] ui JSON 파싱 실패:", err);
  }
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

    // 4-4: 유니티 페이지 시작 시 지난 input을 지워 화면이 저절로 넘어가는 것을 방지
    set(ref(db, `stations/${sid}/input`), null).catch((err) => {
      console.warn("[MiriFirebase] 초기 input 정리 실패:", err);
    });

    // Unity가 연결 전에 발행한 UI가 있으면 즉시 동기화
    if (pendingUiJson) {
      window.miriPublishUi(pendingUiJson);
    }

    // 1) 아이패드 입력 구독 -> OnRemote
    onValue(ref(db, `stations/${sid}/input`), (snap) => {
      const v = snap.val();
      if (!v || typeof v !== "object") return;
      safeSend("OnRemote", JSON.stringify({
        id: String(v.id || ""),
        seq: Number(v.seq) || 0,
        ts: Number(v.ts) || 0,
      }), true);
    }, (err) => {
      console.warn("[MiriFirebase] input 구독 오류:", err);
    });

    // 2) 온라인/오프라인 상태 -> OnRemoteStatus
    onValue(ref(db, ".info/connected"), (snap) => {
      safeSend("OnRemoteStatus", snap.val() ? "online" : "offline");
    });

    // 3) 근전도(ESP32) 구독 -> OnEmg (4-2 고정 경로: stations/{sid}/emg)
    onValue(ref(db, `stations/${sid}/emg`), (snap) => {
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

    console.info(`[MiriFirebase] 연결 완료 (station=${sid}, today=${today})`);
  } catch (err) {
    console.warn("[MiriFirebase] 초기화 실패:", err);
    safeSend("OnRemoteStatus", "offline");
  }
}

window.MiriFirebaseLink = { start: startFirebaseLink };
