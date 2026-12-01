// 미리와봄 WebGL 실행 설정 (배포·라즈베리파이 성능 튜닝 시 이 파일만 수정)
export const firebaseConfig = {
  apiKey: "",
  authDomain: "",
  databaseURL: "",
  projectId: "",
  storageBucket: "",
  messagingSenderId: "",
  appId: "",
};

export const stationId = "station1";
export const coachUrl = "";        // Cloudflare Worker /coach 주소 (예: https://miri-coach-worker.xxx.workers.dev/coach)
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
  coachUrl,
  showPreview,
  poseDelegate,
  cameraWidth,
  cameraHeight,
  maxPoseFps,
  showPerfBadge,
};
