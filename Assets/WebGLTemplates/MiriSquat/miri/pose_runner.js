// Unity 로드 완료 후 웹캠 + MediaPipe PoseLandmarker를 구동하고 MiriBridge로 OnPose 전송 (P1-2)
import { FilesetResolver, PoseLandmarker } from "https://cdn.jsdelivr.net/npm/@mediapipe/tasks-vision@0.10.14/vision_bundle.mjs";
import {
  showPreview as cfgShowPreview,
  poseDelegate as cfgPoseDelegate,
  cameraWidth as cfgCameraWidth,
  cameraHeight as cfgCameraHeight,
  maxPoseFps as cfgMaxPoseFps,
  showPerfBadge as cfgShowPerfBadge,
} from "./config.js";
import * as cfgAll from "./config.js"; // 손 커서 설정은 옛 config.js에 없어도 모듈이 깨지지 않게 이름공간으로 읽는다

const WASM_ROOT = "https://cdn.jsdelivr.net/npm/@mediapipe/tasks-vision@0.10.14/wasm";
const MODEL_URL = "https://storage.googleapis.com/mediapipe-models/pose_landmarker/pose_landmarker_lite/float16/1/pose_landmarker_lite.task";

let landmarker = null;
let running = false;
let sceneActive = false; // SquatStation(PoseBridge) 활성 상태에서만 추론·미리보기 실행
let lastVideoTime = -1;
let lastSendMs = 0;
let lastNotFoundSendMs = 0;
let poseFrames = 0;
let poseFpsStart = performance.now();
let lastInferMs = 0;
let lastHandOk = false;
let lastHandMissMs = 0;

const handCursorOn = cfgAll.handCursor !== false;
const handIntervalMs = 1000 / Math.max(1, cfgAll.handFps || 15);

function sendHand(unityInstance, result, nowMs) {
  const hand = window.MiriPoseCore.extractHand(result && result.landmarks && result.landmarks[0]);
  if (hand.ok) {
    lastHandOk = true;
    sendTo(unityInstance, "MiriHandCursor", "OnHand", JSON.stringify(hand));
  } else if (lastHandOk || nowMs - lastHandMissMs >= 500) {
    // 손을 내리면 바로 한 번, 그 뒤로는 0.5초마다 한 번만 알린다
    lastHandOk = false;
    lastHandMissMs = nowMs;
    sendTo(unityInstance, "MiriHandCursor", "OnHand", '{"ok":0}');
  }
}

function sendTo(unityInstance, objectName, method, payload) {
  if (!unityInstance) return;
  try {
    unityInstance.SendMessage(objectName, method, payload);
  } catch (_) {}
}

function safeSend(unityInstance, method, payload) {
  if (!unityInstance) return;
  try {
    unityInstance.SendMessage("MiriBridge", method, payload);
  } catch (_) {
    // MiriBridge가 없는 다른 씬(intro, AIGym)에서는 조용히 무시
  }
}

function syncPreviewVisibility() {
  const previewWrap = document.getElementById("miri-preview-wrap");
  if (!previewWrap) return;
  previewWrap.style.display = (cfgShowPreview !== false && sceneActive) ? "block" : "none";
}

async function startPoseRunner(unityInstance) {
  const video = document.getElementById("miri-video");
  const canvas = document.getElementById("miri-overlay");
  const ctx = canvas ? canvas.getContext("2d") : null;
  const perfEl = document.getElementById("miri-perf");

  syncPreviewVisibility();

  const width = cfgCameraWidth || 640;
  const height = cfgCameraHeight || 480;
  const maxFps = Math.max(1, cfgMaxPoseFps || 30);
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
    console.warn("[MiriPoseRunner] 카메라 권한/장치 오류:", err);
    safeSend(unityInstance, "OnPoseStatus", "camera_error");
    return;
  }

  // 2) MediaPipe Lite 모델 로드
  try {
    const vision = await FilesetResolver.forVisionTasks(WASM_ROOT);
    landmarker = await PoseLandmarker.createFromOptions(vision, {
      baseOptions: {
        modelAssetPath: MODEL_URL,
        delegate: cfgPoseDelegate || "GPU",
      },
      runningMode: "VIDEO",
      numPoses: 1,
      minPoseDetectionConfidence: 0.5,
      minPosePresenceConfidence: 0.5,
      minTrackingConfidence: 0.5,
    });
  } catch (err) {
    console.warn("[MiriPoseRunner] MediaPipe 모델 로드 실패:", err);
    safeSend(unityInstance, "OnPoseStatus", "model_error");
    return;
  }

  safeSend(unityInstance, "OnPoseStatus", "ready");
  running = true;

  function tick() {
    if (!running) return;
    requestAnimationFrame(tick);

    // SquatStation 외 씬(intro, AIGym 등)에서는 손 커서용으로만 느리게(handFps) 추론해 WebGL 프레임 확보
    if (!sceneActive && !handCursorOn) return;

    const nowMs = performance.now();
    const interval = sceneActive ? minIntervalMs : handIntervalMs;
    if (nowMs - lastInferMs < interval) return;
    if (!landmarker || video.readyState < 2) return;
    if (video.currentTime === lastVideoTime) return;
    lastVideoTime = video.currentTime;
    lastInferMs = nowMs;

    const result = landmarker.detectForVideo(video, nowMs);
    if (handCursorOn) sendHand(unityInstance, result, nowMs);
    if (!sceneActive) return; // 스쿼트 자세 값은 SquatStation에서만 보낸다

    const frame = window.MiriPoseCore.extractPoseFrame(result, nowMs / 1000);

    if (ctx && cfgShowPreview !== false) {
      window.MiriPoseCore.drawPoseOverlay(ctx, result.landmarks && result.landmarks[0], canvas.width, canvas.height);
    }

    if (frame.ok) {
      lastSendMs = nowMs;
      safeSend(unityInstance, "OnPose", JSON.stringify(frame));
    } else if (nowMs - lastNotFoundSendMs >= 500) {
      // 사람 미감지 시 1초에 2번만 ok:false 전송 (4-1 규격)
      lastNotFoundSendMs = nowMs;
      lastSendMs = nowMs;
      safeSend(unityInstance, "OnPose", JSON.stringify(frame));
    }

    poseFrames++;
    if (cfgShowPerfBadge && perfEl && nowMs - poseFpsStart >= 1000) {
      const pfps = (poseFrames * 1000) / (nowMs - poseFpsStart);
      perfEl.style.display = "block";
      perfEl.textContent = `Pose ${pfps.toFixed(1)} fps | ${frame.ok ? `무릎 ${frame.lk}/${frame.rk}°` : "미감지"}`;
      poseFrames = 0;
      poseFpsStart = nowMs;
    }
  }

  tick();
}

window.MiriPoseRunner = { start: startPoseRunner };

// Unity PoseBridge(SquatStation)에서 호출해 미리보기 표시 및 추론 활성 제어 (4-9 MiriSetPreview)
window.miriSetPreview = function (on) {
  sceneActive = !!on;
  syncPreviewVisibility();
};
window.miriSetPreviewVisible = window.miriSetPreview;
