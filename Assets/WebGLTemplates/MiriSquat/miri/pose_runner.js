// [추가] Unity 로드 완료 후 웹캠 + MediaPipe PoseLandmarker를 구동하고 MiriBridge로 OnPose 전송
import { FilesetResolver, PoseLandmarker } from 'https://cdn.jsdelivr.net/npm/@mediapipe/tasks-vision@0.10.14/vision_bundle.mjs';

const WASM_ROOT = 'https://cdn.jsdelivr.net/npm/@mediapipe/tasks-vision@0.10.14/wasm';
const MODEL_URL = 'https://storage.googleapis.com/mediapipe-models/pose_landmarker/pose_landmarker_lite/float16/1/pose_landmarker_lite.task';

let landmarker = null;
let running = false;
let previewAllowedByScene = false; // [추가] SquatStation 씬 진입 시에만 웹캠 미리보기 표시
let lastVideoTime = -1;
let lastSendMs = 0;
let lastNotFoundSendMs = 0;
let poseFrames = 0;
let poseFpsStart = performance.now();

function safeSend(unityInstance, method, payload) {
  if (!unityInstance) return;
  try {
    unityInstance.SendMessage('MiriBridge', method, payload);
  } catch (e) {
    // MiriBridge가 없는 다른 씬(intro, AIGym)에서는 조용히 무시
  }
}

async function startPoseRunner(unityInstance) {
  const cfg = window.MIRI_CONFIG || {};
  const previewWrap = document.getElementById('miri-preview-wrap');
  const video = document.getElementById('miri-video');
  const canvas = document.getElementById('miri-overlay');
  const ctx = canvas ? canvas.getContext('2d') : null;
  const perfEl = document.getElementById('miri-perf');

  if (previewWrap) {
    // [수정] 처음에는 숨겨 두고 SquatStation(PoseBridge)이 활성화될 때만 표시
    previewWrap.style.display = (cfg.showPreview !== false && previewAllowedByScene) ? 'block' : 'none';
  }

  const width = cfg.cameraWidth || 640;
  const height = cfg.cameraHeight || 480;
  const maxFps = Math.max(1, cfg.maxPoseFps || 30);
  const minIntervalMs = 1000 / maxFps;

  // 1) 웹캠 시작
  try {
    const stream = await navigator.mediaDevices.getUserMedia({
      video: { width: { ideal: width }, height: { ideal: height }, frameRate: { ideal: 30 } },
      audio: false,
    });
    video.srcObject = stream;
    await video.play();
    if (canvas) {
      canvas.width = video.videoWidth || width;
      canvas.height = video.videoHeight || height;
    }
  } catch (err) {
    console.warn('[MiriPoseRunner] 카메라 권한/장치 오류:', err);
    safeSend(unityInstance, 'OnPoseStatus', 'camera_error');
    return;
  }

  // 2) MediaPipe Lite 모델 로드
  try {
    const vision = await FilesetResolver.forVisionTasks(WASM_ROOT);
    landmarker = await PoseLandmarker.createFromOptions(vision, {
      baseOptions: {
        modelAssetPath: MODEL_URL,
        delegate: cfg.poseDelegate || 'GPU',
      },
      runningMode: 'VIDEO',
      numPoses: 1,
      minPoseDetectionConfidence: 0.5,
      minPosePresenceConfidence: 0.5,
      minTrackingConfidence: 0.5,
    });
  } catch (err) {
    console.warn('[MiriPoseRunner] MediaPipe 모델 로드 실패:', err);
    safeSend(unityInstance, 'OnPoseStatus', 'model_error');
    return;
  }

  safeSend(unityInstance, 'OnPoseStatus', 'ready');
  running = true;

  function tick() {
    if (!running) return;
    requestAnimationFrame(tick);

    const nowMs = performance.now();
    if (nowMs - lastSendMs < minIntervalMs) return;
    if (!landmarker || video.readyState < 2) return;
    if (video.currentTime === lastVideoTime) return;
    lastVideoTime = video.currentTime;

    const result = landmarker.detectForVideo(video, nowMs);
    const frame = window.MiriPoseCore.extractPoseFrame(result, nowMs / 1000);

    if (ctx && cfg.showPreview !== false) {
      window.MiriPoseCore.drawPoseOverlay(ctx, result.landmarks && result.landmarks[0], canvas.width, canvas.height);
    }

    if (frame.ok) {
      lastSendMs = nowMs;
      safeSend(unityInstance, 'OnPose', JSON.stringify(frame));
    } else if (nowMs - lastNotFoundSendMs >= 500) {
      // 사람 미감지 시 1초에 2번만 ok:false 전송
      lastNotFoundSendMs = nowMs;
      lastSendMs = nowMs;
      safeSend(unityInstance, 'OnPose', JSON.stringify(frame));
    }

    poseFrames++;
    if (cfg.showPerfBadge && perfEl && nowMs - poseFpsStart >= 1000) {
      const pfps = (poseFrames * 1000) / (nowMs - poseFpsStart);
      perfEl.style.display = 'block';
      perfEl.textContent = `Pose ${pfps.toFixed(1)} fps | ${frame.ok ? `무릎 ${frame.lk}/${frame.rk}°` : '미감지'}`;
      poseFrames = 0;
      poseFpsStart = nowMs;
    }
  }

  tick();
}

window.MiriPoseRunner = { start: startPoseRunner };

// [추가] Unity PoseBridge(SquatStation)에서 호출해 웹캠 미리보기 표시/숨김 제어
window.miriSetPreviewVisible = function (visible) {
  previewAllowedByScene = !!visible;
  const cfg = window.MIRI_CONFIG || {};
  const previewWrap = document.getElementById('miri-preview-wrap');
  if (previewWrap) {
    previewWrap.style.display = (cfg.showPreview !== false && previewAllowedByScene) ? 'block' : 'none';
  }
};
