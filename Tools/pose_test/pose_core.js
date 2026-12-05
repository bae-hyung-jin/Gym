// [추가] 미리와봄 의자 스쿼트 공통 자세 계산 모듈 (T1 단독 테스트 & T2 WebGL 템플릿 공용)
// MediaPipe PoseLandmarker 랜드마크 번호:
//   어깨: 11(왼), 12(오른) / 엉덩이: 23(왼), 24(오른) / 무릎: 25(왼), 26(오른) / 발목: 27(왼), 28(오른)

(function (global) {
  'use strict';

  const IDX = {
    L_SHOULDER: 11, R_SHOULDER: 12,
    L_HIP: 23,      R_HIP: 24,
    L_KNEE: 25,     R_KNEE: 26,
    L_ANKLE: 27,    R_ANKLE: 28,
  };

  const CONNECTIONS = [
    [11, 12], [11, 23], [12, 24], [23, 24],
    [23, 25], [25, 27], [24, 26], [26, 28],
    [11, 13], [13, 15], [12, 14], [14, 16],
  ];

  // 세 점 A-B-C(B가 꼭짓점)의 3D 각도(도) 계산
  function angle3D(a, b, c) {
    if (!a || !b || !c) return 180;
    const v1x = a.x - b.x, v1y = a.y - b.y, v1z = (a.z || 0) - (b.z || 0);
    const v2x = c.x - b.x, v2y = c.y - b.y, v2z = (c.z || 0) - (b.z || 0);
    const len1 = Math.hypot(v1x, v1y, v1z);
    const len2 = Math.hypot(v2x, v2y, v2z);
    if (len1 < 1e-5 || len2 < 1e-5) return 180;
    const dot = (v1x * v2x + v1y * v2y + v1z * v2z) / (len1 * len2);
    const clamped = Math.max(-1, Math.min(1, dot));
    return Math.acos(clamped) * (180 / Math.PI);
  }

  // 2D 랜드마크 기준 상체 기울기(수직에서 몇 도 기울었는지, 0 = 꼿꼿함)
  function computeTorsoLean2D(lm) {
    if (!lm) return 0;
    const ls = lm[IDX.L_SHOULDER], rs = lm[IDX.R_SHOULDER];
    const lh = lm[IDX.L_HIP],      rh = lm[IDX.R_HIP];
    if (!ls || !rs || !lh || !rh) return 0;
    const midShoulderX = (ls.x + rs.x) * 0.5;
    const midShoulderY = (ls.y + rs.y) * 0.5;
    const midHipX = (lh.x + rh.x) * 0.5;
    const midHipY = (lh.y + rh.y) * 0.5;
    // 이미지 좌표계는 아래쪽이 +Y이므로 엉덩이->어깨 위쪽 방향은 (dx, hipY - shoulderY)
    const dx = Math.abs(midShoulderX - midHipX);
    const dy = Math.max(1e-4, midHipY - midShoulderY);
    return Math.atan2(dx, dy) * (180 / Math.PI);
  }

  // 하체(엉덩이·무릎·발목 6개 점) 가시성 평균(0~1)
  function computeLowerBodyVisibility(lm) {
    if (!lm) return 0;
    const ids = [IDX.L_HIP, IDX.R_HIP, IDX.L_KNEE, IDX.R_KNEE, IDX.L_ANKLE, IDX.R_ANKLE];
    let sum = 0, count = 0;
    for (let i = 0; i < ids.length; i++) {
      const p = lm[ids[i]];
      if (p) {
        sum += (typeof p.visibility === 'number') ? p.visibility : 1;
        count++;
      }
    }
    return count > 0 ? sum / count : 0;
  }

  function round1(v) {
    return Math.round(v * 10) / 10;
  }

  function round2(v) {
    return Math.round(v * 100) / 100;
  }

  // MediaPipe PoseLandmarker 결과를 고정 OnPose JSON 객체로 변환
  // { t, ok, lk, rk, lean, vis }
  function extractPoseFrame(result, timeSec) {
    const t = Math.round(timeSec * 1000) / 1000;
    const lm = result && result.landmarks && result.landmarks[0];
    const wlm = result && result.worldLandmarks && result.worldLandmarks[0];

    if (!lm || lm.length < 29) {
      return { t: t, ok: false, lk: 180, rk: 180, lean: 0, vis: 0 };
    }

    const vis = computeLowerBodyVisibility(lm);
    const ok = vis >= 0.5;
    const src = (wlm && wlm.length >= 29) ? wlm : lm;

    const lk = angle3D(src[IDX.L_HIP], src[IDX.L_KNEE], src[IDX.L_ANKLE]);
    const rk = angle3D(src[IDX.R_HIP], src[IDX.R_KNEE], src[IDX.R_ANKLE]);
    const lean = computeTorsoLean2D(lm);

    return {
      t: t,
      ok: ok,
      lk: round1(lk),
      rk: round1(rk),
      lean: round1(lean),
      vis: round2(vis),
    };
  }

  // 웹캠 오버레이 캔버스에 관절 점·선 그리기
  function drawPoseOverlay(ctx, lm, width, height) {
    ctx.clearRect(0, 0, width, height);
    if (!lm || lm.length < 29) return;

    ctx.lineWidth = Math.max(2, width / 160);
    ctx.strokeStyle = '#38ef7d';
    ctx.beginPath();
    for (let i = 0; i < CONNECTIONS.length; i++) {
      const a = lm[CONNECTIONS[i][0]];
      const b = lm[CONNECTIONS[i][1]];
      if (!a || !b) continue;
      if ((a.visibility !== undefined && a.visibility < 0.35) || (b.visibility !== undefined && b.visibility < 0.35)) continue;
      ctx.moveTo(a.x * width, a.y * height);
      ctx.lineTo(b.x * width, b.y * height);
    }
    ctx.stroke();

    const keyPts = [11, 12, 23, 24, 25, 26, 27, 28];
    const r = Math.max(4, width / 90);
    for (let i = 0; i < keyPts.length; i++) {
      const p = lm[keyPts[i]];
      if (!p) continue;
      const isKnee = (keyPts[i] === 25 || keyPts[i] === 26);
      ctx.fillStyle = isKnee ? '#ff5252' : '#ffd54f';
      ctx.beginPath();
      ctx.arc(p.x * width, p.y * height, isKnee ? r * 1.3 : r, 0, Math.PI * 2);
      ctx.fill();
    }
  }

  // T1 단독 테스트용 간단 스쿼트 카운터 (T3 C# SquatCounter와 동일 규칙)
  function createSimpleSquatCounter(options) {
    const cfg = Object.assign({
      alpha: 0.35,
      sitAngle: 115,
      standAngle: 155,
      leanLimit: 50,
      asymLimit: 20,
      asymHoldSec: 0.5,
      minRepSec: 1.2,
      lostHoldSec: 0.5,
      feedbackCooldownSec: 4.0,
    }, options || {});

    let smoothed = 170;
    let initialized = false;
    let state = 'Standing';
    let count = 0;
    let sitStartT = 0;
    let lostStartT = -1;
    let asymStartT = -1;
    let lastFeedback = '';
    let lastFeedbackT = -99;

    function emitFeedback(msg, t) {
      if (!msg) return;
      if (msg === lastFeedback && (t - lastFeedbackT) < cfg.feedbackCooldownSec) return;
      lastFeedback = msg;
      lastFeedbackT = t;
    }

    return {
      reset: function () {
        smoothed = 170;
        initialized = false;
        state = 'Standing';
        count = 0;
        sitStartT = 0;
        lostStartT = -1;
        asymStartT = -1;
        lastFeedback = '';
        lastFeedbackT = -99;
      },
      update: function (frame) {
        const t = frame.t;
        if (!frame.ok) {
          if (lostStartT < 0) lostStartT = t;
          if ((t - lostStartT) >= cfg.lostHoldSec) {
            emitFeedback('몸 전체가 화면에 보이게 서 주세요', t);
          }
          return { count: count, smoothed: round1(smoothed), state: state, feedback: lastFeedback };
        }
        lostStartT = -1;

        const avg = (frame.lk + frame.rk) * 0.5;
        smoothed = initialized ? (cfg.alpha * avg + (1 - cfg.alpha) * smoothed) : avg;
        initialized = true;

        const diff = Math.abs(frame.lk - frame.rk);
        if (diff > cfg.asymLimit) {
          if (asymStartT < 0) asymStartT = t;
        } else {
          asymStartT = -1;
        }

        if (state === 'Standing' && smoothed < cfg.sitAngle) {
          state = 'Sitting';
          sitStartT = t;
        } else if (state === 'Sitting' && smoothed > cfg.standAngle) {
          state = 'Standing';
          const dur = t - sitStartT;
          count++;
          if (dur < cfg.minRepSec) {
            emitFeedback('조금만 천천히 해 볼까요', t);
          } else if (count % 3 === 0) {
            emitFeedback('아주 잘하고 계세요', t);
          } else {
            emitFeedback('좋아요!', t);
          }
        }

        // 실시간 자세 피드백 (우선순위: 상체 숙임 > 좌우 불균형)
        if (state === 'Sitting' && frame.lean > cfg.leanLimit) {
          emitFeedback('가슴을 펴고 천천히 일어나 볼까요', t);
        } else if (asymStartT >= 0 && (t - asymStartT) >= cfg.asymHoldSec) {
          emitFeedback('양쪽 다리에 고르게 힘을 주세요', t);
        }

        return { count: count, smoothed: round1(smoothed), state: state, feedback: lastFeedback };
      },
    };
  }

  // [추가] 손 커서: 팔꿈치보다 높이 든 손목을 찾아 화면 좌표(0~1, 왼쪽 위가 0)로 바꾼다.
  // 어깨 너비를 기준으로 "편하게 닿는 상자"를 화면 전체로 늘리고, 거울처럼 좌우를 뒤집는다.
  const HAND_BOX_W = 2.4;   // 어깨 너비의 몇 배를 화면 가로로 쓸지
  const HAND_BOX_H = 1.8;   // 어깨 너비의 몇 배를 화면 세로로 쓸지
  const HAND_BOX_UP = 0.3;  // 상자 가운데를 어깨선보다 어깨 너비의 몇 배만큼 위에 둘지

  function vis(p) { return (p && typeof p.visibility === 'number') ? p.visibility : (p ? 1 : 0); }
  function clamp01(v) { return Math.max(0, Math.min(1, v)); }
  function round3(v) { return Math.round(v * 1000) / 1000; }

  function extractHand(lm) {
    if (!lm || lm.length < 17) return { ok: 0 };
    const ls = lm[11], rs = lm[12];
    if (vis(ls) < 0.5 || vis(rs) < 0.5) return { ok: 0 };
    const sw = Math.hypot(ls.x - rs.x, ls.y - rs.y);
    if (sw < 0.03) return { ok: 0 };

    let best = null;
    const pairs = [[15, 13], [16, 14]]; // [손목, 팔꿈치] 왼쪽·오른쪽
    for (let i = 0; i < pairs.length; i++) {
      const w = lm[pairs[i][0]], e = lm[pairs[i][1]];
      if (vis(w) < 0.5 || !e) continue;
      if (w.y >= e.y) continue;              // 손목이 팔꿈치보다 아래면 손을 내린 것
      if (!best || w.y < best.y) best = w;   // 둘 다 들면 더 높은 손
    }
    if (!best) return { ok: 0 };

    const cx = (ls.x + rs.x) * 0.5;
    const cy = (ls.y + rs.y) * 0.5 - sw * HAND_BOX_UP;
    const x = clamp01(0.5 - (best.x - cx) / (sw * HAND_BOX_W)); // 거울 모드
    const y = clamp01(0.5 + (best.y - cy) / (sw * HAND_BOX_H));
    return { ok: 1, x: round3(x), y: round3(y) };
  }

  global.MiriPoseCore = {
    IDX: IDX,
    angle3D: angle3D,
    computeTorsoLean2D: computeTorsoLean2D,
    computeLowerBodyVisibility: computeLowerBodyVisibility,
    extractPoseFrame: extractPoseFrame,
    extractHand: extractHand,
    drawPoseOverlay: drawPoseOverlay,
    createSimpleSquatCounter: createSimpleSquatCounter,
  };
})(window);
