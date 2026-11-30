// [추가] 미리와봄 의자 스쿼트 WebGL 실행 설정 (배포·라즈베리파이 성능 튜닝 시 이 파일만 수정)
window.MIRI_CONFIG = {
  // 오른쪽 아래 웹캠 + 관절 점 미리보기 표시 여부
  showPreview: true,
  // MediaPipe 추론 장치: "GPU" 또는 "CPU" (라즈베리파이5에서 GPU 경합 시 "CPU" 권장)
  poseDelegate: 'GPU',
  // 웹캠 입력 해상도 (라즈베리파이에서 느리면 320x240으로 낮춤)
  cameraWidth: 640,
  cameraHeight: 480,
  // Unity로 OnPose를 보내는 최대 초당 횟수
  maxPoseFps: 30,
  // T10 성능 측정용 FPS 배지 표시 여부
  showPerfBadge: false,
  // Firebase Realtime Database 설정 (비워 두면 EMG 구독을 자동으로 건너뜀)
  firebase: {
    apiKey: '',
    authDomain: '',
    databaseURL: '',
    projectId: '',
    emgPath: 'emg/station1',
  },
};
