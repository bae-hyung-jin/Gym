// [추가] Firebase Realtime Database(emg/station1) 구독 -> MiriBridge.OnEmg 전송 (T6)
import { initializeApp } from 'https://www.gstatic.com/firebasejs/10.14.1/firebase-app.js';
import { getDatabase, ref, onValue } from 'https://www.gstatic.com/firebasejs/10.14.1/firebase-database.js';

function startEmgFirebase(unityInstance) {
  const cfg = (window.MIRI_CONFIG && window.MIRI_CONFIG.firebase) || {};
  // Firebase 설정이 비어 있으면 에러 없이 조용히 스킵
  if (!cfg.databaseURL || cfg.databaseURL.trim() === '') {
    console.info('[MiriEmgFirebase] databaseURL이 비어 있어 EMG 구독을 생략합니다.');
    return;
  }

  try {
    const app = initializeApp({
      apiKey: cfg.apiKey || '',
      authDomain: cfg.authDomain || '',
      databaseURL: cfg.databaseURL,
      projectId: cfg.projectId || '',
    });
    const db = getDatabase(app);
    const emgRef = ref(db, cfg.emgPath || 'emg/station1');

    onValue(emgRef, (snapshot) => {
      const val = snapshot.val();
      if (!val || typeof val !== 'object') return;
      const payload = JSON.stringify({
        l: Number(val.l) || 0,
        r: Number(val.r) || 0,
        ms: Number(val.ms) || 0,
      });
      try {
        unityInstance.SendMessage('MiriBridge', 'OnEmg', payload);
      } catch (e) {
        // MiriBridge 없는 씬에서는 무시
      }
    }, (err) => {
      console.warn('[MiriEmgFirebase] 구독 오류:', err);
    });
  } catch (err) {
    console.warn('[MiriEmgFirebase] 초기화 실패:', err);
  }
}

window.MiriEmgFirebase = { start: startEmgFirebase };
