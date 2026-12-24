// 미리와봄 WebGL 실행 설정 (배포·라즈베리파이 성능 튜닝 시 이 파일만 수정)
export const firebaseConfig = {
  apiKey: "AIzaSyAfYfAuinK-5n8OopURZobikhaSnMCUNOc",
  authDomain: "miriwabom.firebaseapp.com",
  databaseURL: "https://miriwabom-default-rtdb.asia-southeast1.firebasedatabase.app",
  projectId: "miriwabom",
  storageBucket: "miriwabom.firebasestorage.app",
  messagingSenderId: "176450002400",
  appId: "1:176450002400:web:af42af766f24927dd95f85",
};

export const stationId = "station1"; // 근전도(ESP32)가 쓰는 고정 경로 이름. 리모컨은 화면마다 새로 만드는 4자리 번호를 쓴다
export const remoteUrl = "https://seowon2003.duckdns.org/s202210674/remote/"; // 리모컨 페이지 주소. 큰 화면 QR이 이 주소?code=번호 로 연결된다
export const coachUrl = "";        // 비워 두면 결과 카드 코칭은 Gemini 중계 서버를 쓴다. Cloudflare Worker를 따로 올렸을 때만 /coach 주소를 넣는다 (예: https://miri-coach-worker.xxx.workers.dev/coach)
export const showPreview = true;   // 오른쪽 아래 웹캠 + 관절 점 미리보기

// 라즈베리파이5 성능 튜닝 옵션
export const poseDelegate = "GPU"; // GPU 경합 시 "CPU"로 변경
export const cameraWidth = 640;    // 느리면 320
export const cameraHeight = 480;   // 느리면 240
export const maxPoseFps = 30;      // 느리면 15
export const showPerfBadge = false;

window.MIRI_CONFIG = {
  firebaseConfig,
  stationId,
  remoteUrl,
  coachUrl,
  showPreview,
  poseDelegate,
  cameraWidth,
  cameraHeight,
  maxPoseFps,
  showPerfBadge,
};
