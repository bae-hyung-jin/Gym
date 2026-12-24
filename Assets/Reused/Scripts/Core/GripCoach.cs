using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MiriSquat
{
    // 주먹 꽉 쥐기 근전도 코칭 (2026-12-16)
    // 허벅지 밴드 없이 아래팔에 근력센서를 붙이고 "3초 꽉 쥐기 -> 3초 펴기"를 반복한다.
    // 센서 입력은 스쿼트와 같은 경로(Firebase stations/{sid}/emg -> PoseBridge.OnEmg -> MuscleActivation)를 그대로 쓴다.
    // 단계: Attach(센서 붙이기) -> Calibrate(편히 펴기 2초 + 한 번 꽉 쥐기 3초) -> Countdown -> Squeeze/Release 반복 -> Result
    // UI는 씬 Canvas의 오브젝트(Panel_Grip)를 연결해서 쓴다. 처음 한 번은 메뉴 Tools > 미리와봄 > 주먹 쥐기 UI 만들기 로 씬에 만든다.
    //
    // 2026-12-21 '힘 조절' 방식(Band) 추가, 기본값으로 함:
    //   그냥 꽉 쥐면 누구나 100% 가까이 나와 측정이 안 되므로, 회마다 '목표 구간'(예: 내 최대 힘의 30~50%)을 주고
    //   그 안에 힘을 머무르게 한 시간 비율을 점수(0~100)로 매긴다. 1회 -> 5회 점수 변화로 '힘 조절이 나아졌는지'를 본다.
    //   (근력 향상 증명이 아니라, 같은 자리에서 힘 조절 정확도가 오르는지를 보는 측정)
    //   예전 방식(목표선 위로 3초 유지)은 인스펙터 Score Mode = Hold 로 되돌릴 수 있다.
    public class GripCoach : MonoBehaviour
    {
        public enum Phase { Off, Attach, Calibrate, Countdown, Squeeze, Release, Result }
        public enum SensorChannel { Left, Right, Stronger }
        public enum ScoreMode { Hold, Band }

        [Header("▼ [핵심 컴포넌트 연결 (비우면 같은 오브젝트/씬에서 자동 탐색)]")]
        [SerializeField] ExperienceFlow flow;
        [SerializeField] MuscleActivation activation;
        [SerializeField] RemoteBridge remoteBridge;

        [Header("▼ [센서 채널] ESP32 GPIO34 = Left, GPIO35 = Right")]
        [SerializeField] SensorChannel channel = SensorChannel.Left;

        [Header("▼ [패널 (씬 Canvas 오브젝트)]")]
        [SerializeField] GameObject panelGrip;      // 전체 루트 (평소 꺼 둠)
        [SerializeField] GameObject groupAttach;    // 센서 붙이기 안내
        [SerializeField] GameObject groupExercise;  // 신호 막대 + 꽉/펴 + 카운트다운
        [SerializeField] GameObject groupResult;    // 결과 요약
        [SerializeField] GameObject signalBarRoot;  // 신호 막대 묶음 (결과 화면에서만 숨김)

        [Header("▼ [텍스트 슬롯 (TMP 또는 UI Text)]")]
        [SerializeField] UiTextSlot titleText;
        [SerializeField] UiTextSlot guideText;
        [SerializeField] UiTextSlot sensorStateText;
        [SerializeField] UiTextSlot phaseText;      // "꽉 쥐세요!" / "손을 펴세요"
        [SerializeField] UiTextSlot countdownText;  // 큰 숫자 3, 2, 1
        [SerializeField] UiTextSlot repText;        // "2 / 5회"
        [SerializeField] UiTextSlot signalText;     // "힘 64%"
        [SerializeField] UiTextSlot feedbackText;   // 힘이 약해요 / 좋아요 / 3초 유지 성공
        [SerializeField] UiTextSlot resultSuccessText;
        [SerializeField] UiTextSlot resultHoldText;
        [SerializeField] UiTextSlot resultCommentText;

        [Header("▼ [신호 막대]")]
        [SerializeField] Image signalFill;              // Image Type = Filled, Horizontal
        [SerializeField] RectTransform targetLine;      // 목표 힘 위치 표시선 (막대 안 자식)
        [SerializeField] Color weakColor = new Color(0.62f, 0.66f, 0.72f, 1f);
        [SerializeField] Color goodColor = new Color(1.00f, 0.77f, 0.19f, 1f);   // #FFC531
        [SerializeField] Color holdColor = new Color(0.30f, 0.75f, 0.45f, 1f);
        [SerializeField] Color disconnectedColor = new Color(0.55f, 0.58f, 0.62f, 1f);
        [SerializeField] Color feedbackTextColor = new Color(0.13f, 0.17f, 0.30f, 1f); // 네이비 #202C4D
        [SerializeField] Color feedbackGoodTextColor = new Color(0.16f, 0.55f, 0.30f, 1f);

        [Header("▼ [횟수·시간 설정]")]
        [SerializeField] int totalReps = 5;
        [SerializeField] float squeezeSeconds = 3f;
        [SerializeField] float releaseSeconds = 3f;
        [SerializeField] float restCalibSeconds = 2f;
        [SerializeField] float maxCalibSeconds = 3f;
        [SerializeField] float resultAutoResetSeconds = 30f;

        [Header("▼ [판정 기준 (내 최대 힘 대비 0~1)]")]
        [Range(0.1f, 0.9f)] [SerializeField] float targetLevel = 0.45f;   // 이 위로 쥐고 있으면 '유지 중'
        [Range(0.05f, 0.6f)] [SerializeField] float weakLevel = 0.25f;    // 이 아래면 '힘이 약해요'
        [Range(0.05f, 0.6f)] [SerializeField] float relaxLevel = 0.20f;   // 펴기 단계에서 이 아래로 내려가야 '잘 폈어요'
        [Range(0.3f, 1f)] [SerializeField] float holdRatioForSuccess = 0.7f; // 3초 중 70%(2.1초) 이상 유지하면 성공
        [Tooltip("아이패드 '목표 낮추기/높이기' 한 번에 바뀌는 양")]
        [Range(0.01f, 0.2f)] [SerializeField] float targetStep = 0.05f;

        [Header("▼ [힘 조절 점수 (Band) · 2026-12-21]")]
        [Tooltip("Band: 회마다 목표 구간 안에 힘을 맞추는 점수(기본). Hold: 예전 '목표선 위로 3초 유지'")]
        [SerializeField] ScoreMode scoreMode = ScoreMode.Band;
        [Tooltip("회마다 목표 구간의 가운데 (내 최대 힘 대비 0~1). 횟수보다 짧으면 처음부터 다시 쓴다")]
        [SerializeField] float[] bandTargets = { 0.30f, 0.50f, 0.40f, 0.60f, 0.40f };
        [Tooltip("목표 구간 반쪽 폭. 0.10이면 가운데 ±10%p (예: 40%면 30~50%)")]
        [Range(0.04f, 0.25f)] [SerializeField] float bandHalfWidth = 0.10f;
        [Tooltip("Band 방식에서 한 번 쥐는 시간(초). 센서 값이 0.5~1초마다 오므로 3초보다 길게")]
        [SerializeField] float bandSqueezeSeconds = 5f;
        [Tooltip("쥐기 시작하고 이 시간 동안은 점수에 안 넣는다 (힘을 올리는 시간 + 센서 지연)")]
        [SerializeField] float bandGraceSeconds = 1.2f;
        [SerializeField] Color bandColor = new Color(0.30f, 0.75f, 0.45f, 0.35f);
        [Tooltip("아이패드 '쉽게/어렵게' 한 번에 바뀌는 구간 폭")]
        [Range(0.01f, 0.05f)] [SerializeField] float bandWidthStep = 0.02f;

        public Phase CurrentPhase { get; private set; } = Phase.Off;
        public bool IsActive => CurrentPhase != Phase.Off;
        public int SuccessCount { get; private set; }
        public float Level { get; private set; } // 현재 0~1 (내 최대 힘 대비)

        readonly List<float> repHoldSeconds = new List<float>();
        readonly List<int> repScores = new List<int>();   // Band 방식 회별 점수 0~100
        float currentBandCenter;
        float inBandTimer;     // 구간 안에 있던 시간 (유예 시간 뒤부터)
        float countedTimer;    // 점수에 넣은 전체 시간 (유예 시간 뒤부터)
        Image bandImage;       // 막대 위 목표 구간 표시 (실행 중 만든다)

        bool BandMode => scoreMode == ScoreMode.Band;
        float SqueezeSeconds => BandMode ? bandSqueezeSeconds : squeezeSeconds;
        float BandLow => Mathf.Clamp01(currentBandCenter - bandHalfWidth);
        float BandHigh => Mathf.Clamp01(currentBandCenter + bandHalfWidth);
        public IReadOnlyList<int> RepScores => repScores;
        float phaseRemain;
        float holdTimer;
        float relaxedTimer;
        int repIndex;
        int lastPublishedRemain = -1;
        float resultIdleTimer;
        string lastFeedbackCode = "";
        Coroutine routine;

        void Awake()
        {
            if (flow == null) flow = GetComponent<ExperienceFlow>() ?? FindFirstObjectByType<ExperienceFlow>();
            if (activation == null) activation = GetComponent<MuscleActivation>() ?? FindFirstObjectByType<MuscleActivation>();
            if (remoteBridge == null) remoteBridge = GetComponent<RemoteBridge>() ?? RemoteBridge.Instance;
            if (panelGrip != null) panelGrip.SetActive(false);
            EnsureFillable(signalFill);
        }

        static Sprite fallbackWhiteSprite;

        // Source Image가 비어 있어도 Filled 막대가 동작하도록 1x1 흰 스프라이트를 넣는다 (ThighMuscleView와 같은 방식)
        static void EnsureFillable(Image img)
        {
            if (img == null) return;
            if (img.sprite == null)
            {
                if (fallbackWhiteSprite == null)
                {
                    var tex = Texture2D.whiteTexture;
                    fallbackWhiteSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
                }
                img.sprite = fallbackWhiteSprite;
            }
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillOrigin = (int)Image.OriginHorizontal.Left;
        }

        // ============================================================
        // ExperienceFlow에서 부르는 진입·종료·입력
        // ============================================================

        public void Begin() => Begin(skipAttach: false);

        public void Begin(bool skipAttach)
        {
            if (remoteBridge == null) remoteBridge = RemoteBridge.Instance;
            StopRoutine();
            SuccessCount = 0;
            repIndex = 0;
            repHoldSeconds.Clear();
            repScores.Clear();
            if (activation != null)
            {
                activation.SetRecording(false);
                activation.ResetCalibration();
            }
            if (panelGrip != null) panelGrip.SetActive(true);
            if (skipAttach) EnterCalibrate();
            else EnterAttach();
        }

        public void StopGrip()
        {
            StopRoutine();
            if (activation != null) activation.SetRecording(false);
            CurrentPhase = Phase.Off;
            Speech.Stop(); // 나갈 때 하던 안내가 다음 화면까지 이어지지 않게
            if (panelGrip != null) panelGrip.SetActive(false);
        }

        // 아이패드·모니터 버튼·직원 숫자키 입력 (ExperienceFlow가 0.5초 강조 뒤 넘겨 준다)
        public void HandleOption(string id)
        {
            resultIdleTimer = 0f;
            switch (CurrentPhase)
            {
                case Phase.Attach:
                    if (id == "ready") EnterCalibrate();
                    else if (id == "prev") ExitToIdle();
                    else if (id == "target_down") ChangeTarget(-1);
                    else if (id == "target_up") ChangeTarget(+1);
                    break;

                case Phase.Calibrate:
                case Phase.Countdown:
                case Phase.Squeeze:
                case Phase.Release:
                    if (id == "stop") FinishGrip();
                    break;

                case Phase.Result:
                    if (id == "again") Begin(skipAttach: true); // 센서는 이미 붙어 있으니 기준값부터 다시
                    else if (id == "squat") { StopGrip(); if (flow != null) flow.StartSquatFromGrip(); }
                    else if (id == "home") ExitToIdle();
                    else if (id == "target_down") ChangeTarget(-1);
                    else if (id == "target_up") ChangeTarget(+1);
                    break;
            }
        }

        // 아이패드에서 목표 힘(막대의 목표선)을 바꾼다. 쥐는 중에는 바꾸지 않고 준비·결과 화면에서만 받는다.
        void ChangeTarget(int dir)
        {
            if (BandMode)
            {
                // 힘 조절 방식: '목표 높이기' = 구간 좁히기(어렵게), '목표 낮추기' = 구간 넓히기(쉽게)
                bandHalfWidth = Mathf.Clamp(Mathf.Round((bandHalfWidth - dir * bandWidthStep) * 100f) / 100f, 0.04f, 0.25f);
                if (CurrentPhase == Phase.Attach) PublishAttach();
                else if (CurrentPhase == Phase.Result) PublishResult();
                return;
            }
            targetLevel = Mathf.Clamp(Mathf.Round((targetLevel + dir * targetStep) * 100f) / 100f, weakLevel + 0.05f, 0.9f);
            if (CurrentPhase == Phase.Attach) PublishAttach();
            else if (CurrentPhase == Phase.Result) PublishResult();
        }

        string TargetLabel => BandMode
            ? $"목표 구간 폭 ±{Mathf.RoundToInt(bandHalfWidth * 100f)}%"
            : $"목표 힘 {Mathf.RoundToInt(targetLevel * 100f)}%";

        // 직원 F4: 센서 붙이기 단계 건너뛰기
        public void SkipAttach()
        {
            if (CurrentPhase == Phase.Attach) EnterCalibrate();
        }

        // 직원 F2: 기준값 다시 맞추기
        public void Recalibrate()
        {
            if (CurrentPhase == Phase.Off || CurrentPhase == Phase.Result) return;
            EnterCalibrate();
        }

        // ============================================================
        // 단계 진입
        // ============================================================

        void EnterAttach()
        {
            StopRoutine();
            CurrentPhase = Phase.Attach;
            ShowGroups(attach: true, exercise: false, result: false);
            titleText.SetText("주먹 꽉 쥐기");
            guideText.SetText("직원이 아래팔 안쪽(손목과 팔꿈치 사이)에\n근력센서를 붙여 드려요.");
            PublishAttach();
            Say("주먹 꽉 쥐기를 해 볼게요. 직원이 아래팔에 센서를 붙여 드려요. 다 붙이면 다 붙였어요 버튼을 눌러 주세요.");
        }

        void EnterCalibrate()
        {
            StopRoutine();
            CurrentPhase = Phase.Calibrate;
            ShowGroups(attach: false, exercise: true, result: false);
            titleText.SetText("주먹 꽉 쥐기");
            Publish("grip_calib", "센서를 맞추고 있어요", "화면 안내를 따라 해 주세요", new List<RemoteOption>
            {
                new RemoteOption("stop", "그만할래요"),
            });
            routine = StartCoroutine(CalibrateRoutine());
        }

        IEnumerator CalibrateRoutine()
        {
            repText.SetText("");
            countdownText.SetText("");
            feedbackText.SetText("");

            // 1) 손을 편히 편 상태의 기준값
            phaseText.SetText("손을 편하게 펴세요");
            guideText.SetText("손에 힘을 빼고 2초만 가만히 계세요.");
            Say("손에 힘을 빼세요.");
            if (activation != null) activation.BeginRestCalibration();
            yield return new WaitForSeconds(restCalibSeconds);
            if (activation != null)
            {
                activation.EndRestCalibration();
                activation.BeginPracticePeakCapture();
            }

            // 2) 한 번 꽉 쥐어 내 최대 힘을 잡는다 (이 값이 100%)
            phaseText.SetText("한 번 꽉 쥐어 보세요!");
            guideText.SetText("편한 만큼 꽉 쥐어 보세요. 숨은 참지 말고 내쉬세요.");
            Say("주먹을 꽉 쥐세요!");
            float t = maxCalibSeconds;
            while (t > 0f)
            {
                countdownText.SetText(Mathf.CeilToInt(t).ToString());
                t -= Time.deltaTime;
                yield return null;
            }
            if (activation != null) activation.EndPracticePeakCapture();

            phaseText.SetText("좋아요! 손을 펴세요");
            countdownText.SetText("");
            yield return new WaitForSeconds(Mathf.Max(1.5f, Say("좋아요. 손을 펴세요.")));

            routine = null;
            EnterCountdown();
        }

        void EnterCountdown()
        {
            StopRoutine();
            CurrentPhase = Phase.Countdown;
            ShowGroups(attach: false, exercise: true, result: false);
            routine = StartCoroutine(CountdownRoutine());
        }

        IEnumerator CountdownRoutine()
        {
            if (BandMode)
                guideText.SetText($"초록 칸 안에 막대가 머물도록 힘을 맞춰요. {totalReps}번 해요.\n꽉 쥐는 게 아니라 '딱 맞게' 쥐는 연습이에요. 숨은 편하게 쉬세요.");
            else
                guideText.SetText($"3초 꽉 쥐고, 3초 펴기를 {totalReps}번 해요.\n'하나, 둘, 셋' 소리 내어 세면 숨을 참지 않아요.");
            phaseText.SetText("곧 시작해요");
            feedbackText.SetText("");
            repText.SetText($"0 / {totalReps}회");
            // 화면 넘김을 안내 음성 길이에 맞춘다 (음성이 '셋'에 잘리지 않게)
            string intro = BandMode
                ? $"초록 칸에 맞춰 힘을 조절해요. {Speech.KoreanCount(totalReps)} 번 해요."
                : $"3초 쥐고 3초 펴기를 {Speech.KoreanCount(totalReps)} 번 해요.";
            yield return new WaitForSeconds(Mathf.Max(2.5f, Say(intro)));

            string[] words = { "셋", "둘", "하나" };
            for (int i = 0; i < 3; i++)
            {
                countdownText.SetText((3 - i).ToString());
                if (remoteBridge != null) remoteBridge.UpdateInfo(3 - i, -1);
                Say(words[i]);
                yield return new WaitForSeconds(1f);
            }
            countdownText.SetText("");
            routine = null;

            if (activation != null)
            {
                activation.ResetRecording();
                // 기록 중에는 MuscleActivation이 최대값을 계속 올린다. 힘 조절 방식은 보정 때 잰 100%가 고정돼야 해서 켜지 않는다
                activation.SetRecording(!BandMode);
            }
            repIndex = 0;
            SuccessCount = 0;
            repHoldSeconds.Clear();
            repScores.Clear();
            Publish("grip_reps", "주먹 꽉 쥐기", "화면을 보고 따라 해 주세요", new List<RemoteOption>
            {
                new RemoteOption("stop", "그만할래요"),
            }, remain: Mathf.CeilToInt(SqueezeSeconds), count: 0);
            EnterSqueeze();
        }

        void EnterSqueeze()
        {
            CurrentPhase = Phase.Squeeze;
            repIndex++;
            phaseRemain = SqueezeSeconds;
            holdTimer = 0f;
            inBandTimer = 0f;
            countedTimer = 0f;
            lastFeedbackCode = "";
            lastPublishedRemain = -1;
            repText.SetText($"{repIndex} / {totalReps}회");
            feedbackText.SetText("");
            if (BandMode)
            {
                currentBandCenter = (bandTargets != null && bandTargets.Length > 0)
                    ? bandTargets[(repIndex - 1) % bandTargets.Length]
                    : 0.4f;
                string word = StrengthWord(currentBandCenter);
                phaseText.SetText($"{word} 쥐세요 · 초록 칸에 맞추기");
                Say($"{word} 쥐세요.");
            }
            else
            {
                phaseText.SetText("꽉 쥐세요!");
                Say("꽉!");
            }
        }

        void EnterRelease()
        {
            CurrentPhase = Phase.Release;
            phaseRemain = releaseSeconds;
            relaxedTimer = 0f;
            lastPublishedRemain = -1;

            if (BandMode)
            {
                int score = countedTimer > 0.01f ? Mathf.RoundToInt(100f * inBandTimer / countedTimer) : 0;
                repScores.Add(score);
                if (score >= 70) SuccessCount++;
                string msg = score >= 80 ? "아주 정확해요!" : score >= 50 ? "잘 맞췄어요" : "다음엔 막대를 보면서 천천히 맞춰요";
                SetFeedback("score" + repIndex, $"{repIndex}회 힘 조절 {score}점 · {msg}", score >= 50 ? feedbackGoodTextColor : feedbackTextColor);
                Debug.Log($"[GripCoach] {repIndex}회 목표 {Mathf.RoundToInt(BandLow * 100)}~{Mathf.RoundToInt(BandHigh * 100)}% 점수 {score} (구간 안 {inBandTimer:0.0}초 / {countedTimer:0.0}초)");
                Say($"{score}점. 손을 펴세요.");
                phaseText.SetText("손을 펴세요");
                if (remoteBridge != null) remoteBridge.UpdateInfo(Mathf.CeilToInt(releaseSeconds), SuccessCount);
                return;
            }

            bool success = holdTimer >= squeezeSeconds * holdRatioForSuccess;
            repHoldSeconds.Add(holdTimer);
            if (success)
            {
                SuccessCount++;
                SetFeedback("hold", $"3초 유지 성공! ({holdTimer:0.0}초)", feedbackGoodTextColor);
                Say($"{Speech.KoreanCount(SuccessCount)}! 손을 펴세요.");
            }
            else
            {
                SetFeedback("short", $"힘이 약했어요 ({holdTimer:0.0}초). 다음엔 조금 더 꽉!", feedbackTextColor);
                Say("펴세요. 다음엔 더 꽉!");
            }
            phaseText.SetText("손을 펴세요");
            if (remoteBridge != null) remoteBridge.UpdateInfo(Mathf.CeilToInt(releaseSeconds), SuccessCount);
        }

        void FinishGrip()
        {
            StopRoutine();
            if (activation != null) activation.SetRecording(false);
            CurrentPhase = Phase.Result;
            resultIdleTimer = 0f;
            ShowGroups(attach: false, exercise: false, result: true);

            int done = repHoldSeconds.Count;
            float avgHold = 0f;
            for (int i = 0; i < done; i++) avgHold += repHoldSeconds[i];
            avgHold = done > 0 ? avgHold / done : 0f;

            titleText.SetText("수고하셨어요!");
            guideText.SetText("");

            if (BandMode)
            {
                FinishBandResult();
                return;
            }

            resultSuccessText.SetText($"3초 유지 성공  {SuccessCount} / {totalReps}회");
            resultHoldText.SetText(done > 0 ? $"평균 유지 시간  {avgHold:0.0}초" : "평균 유지 시간  --");

            string comment;
            if (done == 0) comment = "다음에 다시 해 봐요. 손이 불편하면 쉬어 가도 괜찮아요.";
            else if (SuccessCount >= totalReps) comment = "모두 성공했어요! 쥐는 힘을 꾸준히 잘 쓰고 계세요.";
            else if (SuccessCount * 2 >= totalReps) comment = "잘하셨어요! 3초를 끝까지 버티면 더 좋아요.";
            else comment = "처음엔 누구나 어려워요. 매일 조금씩 쥐었다 펴면 좋아져요.";
            resultCommentText.SetText(comment);

            PublishResult();
            Say($"수고하셨어요! {totalReps}번 중 {SuccessCount}번 3초를 버텼어요. {comment}");
        }

        // 힘 조절 결과: 평균 점수 + 첫 회 -> 마지막 회 변화
        void FinishBandResult()
        {
            int n = repScores.Count;
            if (n == 0)
            {
                resultSuccessText.SetText("힘 조절 점수  --");
                resultHoldText.SetText("");
                resultCommentText.SetText("다음에 다시 해 봐요. 손이 불편하면 쉬어 가도 괜찮아요.");
                PublishResult();
                Say("수고하셨어요! 다음에 다시 해 봐요.");
                return;
            }

            int sum = 0;
            for (int i = 0; i < n; i++) sum += repScores[i];
            int avg = Mathf.RoundToInt(sum / (float)n);
            int first = repScores[0];
            int last = repScores[n - 1];
            int diff = last - first;

            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < n; i++)
            {
                if (i > 0) sb.Append(" → ");
                sb.Append(repScores[i]);
            }

            resultSuccessText.SetText($"힘 조절 점수  평균 {avg}점");
            resultHoldText.SetText(n >= 2
                ? $"회차별 {sb}  ({(diff >= 0 ? "+" : "")}{diff}점)"
                : $"회차별 {sb}");

            string comment;
            if (n >= 2 && diff >= 15) comment = "할수록 힘 조절이 좋아졌어요! 근육을 원하는 만큼 쓰는 연습이 됐어요.";
            else if (avg >= 70) comment = "처음부터 힘을 아주 잘 맞추셨어요!";
            else if (avg >= 40) comment = "잘하셨어요! 막대를 보면서 천천히 맞추면 더 정확해져요.";
            else comment = "처음엔 누구나 어려워요. 힘을 '조금씩' 주는 연습을 해 보세요.";
            resultCommentText.SetText(comment);

            Debug.Log($"[GripCoach] 힘 조절 결과: 회차별 {sb}, 평균 {avg}, 첫→끝 {diff:+#;-#;0}, 구간 폭 ±{Mathf.RoundToInt(bandHalfWidth * 100)}%");
            PublishResult();
            Say($"수고하셨어요! 힘 조절 평균 {avg}점이에요. {comment}");
        }

        // 목표 세기를 어르신이 알아듣기 쉬운 말로
        static string StrengthWord(float center)
        {
            if (center < 0.35f) return "살짝";
            if (center < 0.45f) return "조금";
            if (center < 0.55f) return "중간으로";
            return "조금 세게";
        }

        void PublishAttach()
        {
            Publish("grip_attach", "아래팔에 센서를 붙여요", $"{SensorSub()}\n{TargetLabel}", new List<RemoteOption>
            {
                new RemoteOption("ready", "다 붙였어요"),
                new RemoteOption("target_down", BandMode ? "쉽게" : "목표 낮추기"),
                new RemoteOption("target_up", BandMode ? "어렵게" : "목표 높이기"),
                new RemoteOption("prev", "← 뒤로"),
            });
        }

        void PublishResult()
        {
            var options = new List<RemoteOption> { new RemoteOption("again", "한 번 더") };
            // GripStation(주먹 쥐기 전용 씬)에서는 스쿼트로 넘어가지 않는다
            if (flow == null || !flow.StartInGrip) options.Add(new RemoteOption("squat", "앉았다 일어나기 하기"));
            options.Add(new RemoteOption("target_down", BandMode ? "쉽게" : "목표 낮추기"));
            options.Add(new RemoteOption("target_up", BandMode ? "어렵게" : "목표 높이기"));
            options.Add(new RemoteOption("home", "처음으로"));
            string summary;
            if (BandMode)
            {
                int n = repScores.Count, sum = 0;
                for (int i = 0; i < n; i++) sum += repScores[i];
                summary = n > 0 ? $"힘 조절 평균 {Mathf.RoundToInt(sum / (float)n)}점" : "힘 조절 점수 --";
            }
            else summary = $"3초 유지 성공 {SuccessCount}/{totalReps}회";
            Publish("grip_result", "수고하셨어요!", $"{summary}\n다음 {TargetLabel}", options);
        }

        void ExitToIdle()
        {
            StopGrip();
            if (flow == null) return;
            // GripStation에서는 대기 화면이 곧 주먹 쥐기라 메인(intro)으로 나간다
            if (flow.StartInGrip) flow.OnGoMain();
            else flow.GoIdle();
        }

        // ============================================================
        // 매 프레임: 신호 막대, 단계 타이머, 판정
        // ============================================================

        void Update()
        {
            if (CurrentPhase == Phase.Off) return;

            bool connected = activation != null && activation.IsConnected;
            Level = connected ? ReadLevel() : 0f;
            UpdateSignalBar(connected);

            switch (CurrentPhase)
            {
                case Phase.Attach:
                    sensorStateText.SetText(connected ? "센서 연결됨 · 주먹을 쥐면 막대가 올라가요" : "센서 연결 확인 중이에요");
                    if (remoteBridge != null) remoteBridge.UpdateSub($"{SensorSub()}\n{TargetLabel}");
                    break;

                case Phase.Squeeze:
                    UpdateSqueeze(connected);
                    break;

                case Phase.Release:
                    UpdateRelease(connected);
                    break;

                case Phase.Result:
                    resultIdleTimer += Time.deltaTime;
                    if (resultIdleTimer >= resultAutoResetSeconds) ExitToIdle();
                    break;
            }
        }

        void UpdateSqueeze(bool connected)
        {
            if (BandMode)
            {
                UpdateSqueezeBand(connected);
                return;
            }
            phaseRemain -= Time.deltaTime;
            if (connected && Level >= targetLevel) holdTimer += Time.deltaTime;

            int remainInt = Mathf.Max(0, Mathf.CeilToInt(phaseRemain));
            countdownText.SetText(remainInt > 0 ? remainInt.ToString() : "");
            PublishRemain(remainInt);

            if (!connected) SetFeedback("nosignal", "센서 신호가 없어요. 직원을 불러 주세요", disconnectedColor);
            else if (Level >= targetLevel) SetFeedback("good", "좋아요! 그대로 3초 유지하세요", feedbackGoodTextColor);
            else if (Level < weakLevel) SetFeedback("weak", "힘이 약해요. 조금 더 꽉 쥐어 보세요", feedbackTextColor);
            else SetFeedback("almost", "조금만 더 꽉!", feedbackTextColor);

            if (phaseRemain <= 0f) EnterRelease();
        }

        void UpdateSqueezeBand(bool connected)
        {
            phaseRemain -= Time.deltaTime;
            float elapsed = SqueezeSeconds - phaseRemain;
            bool inBand = connected && Level >= BandLow && Level <= BandHigh;
            if (elapsed >= bandGraceSeconds)
            {
                countedTimer += Time.deltaTime;
                if (inBand) inBandTimer += Time.deltaTime;
            }

            int remainInt = Mathf.Max(0, Mathf.CeilToInt(phaseRemain));
            countdownText.SetText(remainInt > 0 ? remainInt.ToString() : "");
            PublishRemain(remainInt);

            if (!connected) SetFeedback("nosignal", "센서 신호가 없어요. 직원을 불러 주세요", disconnectedColor);
            else if (inBand) SetFeedback("inband", "딱 좋아요! 그대로 유지하세요", feedbackGoodTextColor);
            else if (Level > BandHigh) SetFeedback("over", "너무 세요. 힘을 조금 빼세요", feedbackTextColor);
            else SetFeedback("under", "조금 더 쥐어 보세요", feedbackTextColor);

            if (phaseRemain <= 0f) EnterRelease();
        }

        void UpdateRelease(bool connected)
        {
            phaseRemain -= Time.deltaTime;
            if (!connected || Level <= relaxLevel) relaxedTimer += Time.deltaTime;

            int remainInt = Mathf.Max(0, Mathf.CeilToInt(phaseRemain));
            countdownText.SetText(remainInt > 0 ? remainInt.ToString() : "");
            PublishRemain(remainInt);

            // 펴는 단계 1초가 지나도 힘이 남아 있으면 한 번만 안내
            if (connected && phaseRemain < releaseSeconds - 1f && relaxedTimer < 0.3f)
                SetFeedback("relax", "힘을 빼고 손을 활짝 펴 주세요", feedbackTextColor);

            if (phaseRemain <= 0f)
            {
                if (repIndex >= totalReps) FinishGrip();
                else EnterSqueeze();
            }
        }

        float ReadLevel()
        {
            switch (channel)
            {
                case SensorChannel.Right: return activation.NormalizedRight;
                case SensorChannel.Stronger: return Mathf.Max(activation.NormalizedLeft, activation.NormalizedRight);
                default: return activation.NormalizedLeft;
            }
        }

        void UpdateSignalBar(bool connected)
        {
            if (BandMode)
            {
                UpdateSignalBarBand(connected);
                return;
            }
            if (bandImage != null) bandImage.gameObject.SetActive(false);
            if (targetLine != null) targetLine.gameObject.SetActive(true);
            if (signalFill != null)
            {
                signalFill.fillAmount = connected ? Mathf.Max(0.02f, Level) : 1f;
                Color c = !connected ? disconnectedColor
                        : (CurrentPhase == Phase.Squeeze && Level >= targetLevel) ? holdColor
                        : (Level >= targetLevel ? goodColor : weakColor);
                signalFill.color = c;
            }
            if (targetLine != null)
            {
                targetLine.anchorMin = new Vector2(targetLevel, targetLine.anchorMin.y);
                targetLine.anchorMax = new Vector2(targetLevel, targetLine.anchorMax.y);
                targetLine.anchoredPosition = new Vector2(0f, targetLine.anchoredPosition.y);
            }
            signalText.SetText(connected ? $"힘 {Mathf.RoundToInt(Level * 100f)}%" : "센서 확인 중");
        }

        // 힘 조절 방식 막대: 쥐는 중에만 초록 목표 구간을 보여 주고, 구간 안이면 초록·넘치면 노랑·모자라면 회색
        void UpdateSignalBarBand(bool connected)
        {
            bool showBand = CurrentPhase == Phase.Squeeze;
            EnsureBandImage();
            if (bandImage != null)
            {
                bandImage.gameObject.SetActive(showBand);
                if (showBand)
                {
                    var rt = bandImage.rectTransform;
                    rt.anchorMin = new Vector2(BandLow, 0f);
                    rt.anchorMax = new Vector2(BandHigh, 1f);
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                    bandImage.color = bandColor;
                }
            }
            if (targetLine != null) targetLine.gameObject.SetActive(false);

            if (signalFill != null)
            {
                signalFill.fillAmount = connected ? Mathf.Max(0.02f, Level) : 1f;
                Color c;
                if (!connected) c = disconnectedColor;
                else if (!showBand) c = Level >= relaxLevel ? goodColor : weakColor;
                else if (Level > BandHigh) c = goodColor;
                else if (Level >= BandLow) c = holdColor;
                else c = weakColor;
                signalFill.color = c;
            }
            signalText.SetText(!connected ? "센서 확인 중"
                : showBand ? $"힘 {Mathf.RoundToInt(Level * 100f)}%  (목표 {Mathf.RoundToInt(BandLow * 100f)}~{Mathf.RoundToInt(BandHigh * 100f)}%)"
                : $"힘 {Mathf.RoundToInt(Level * 100f)}%");
        }

        // 막대(signalFill) 위에 반투명 초록 칸을 하나 만든다. 씬을 고치지 않아도 된다.
        void EnsureBandImage()
        {
            if (bandImage != null || signalFill == null) return;
            // 막대 Image의 자식으로 둔다: 자식은 fillAmount에 잘리지 않고, 막대 전체 폭 기준 0~1 위치가 막대 값과 딱 맞는다
            var go = new GameObject("BandTarget (runtime)", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(signalFill.rectTransform, false);
            bandImage = go.GetComponent<Image>();
            bandImage.raycastTarget = false;
            bandImage.color = bandColor;
        }

        // ============================================================
        // 헬퍼
        // ============================================================

        void SetFeedback(string code, string message, Color color)
        {
            if (code == lastFeedbackCode) return;
            lastFeedbackCode = code;
            feedbackText.SetText(message);
            feedbackText.SetColor(color);
        }

        void PublishRemain(int remainInt)
        {
            if (remainInt == lastPublishedRemain) return;
            lastPublishedRemain = remainInt;
            if (remoteBridge != null) remoteBridge.UpdateInfo(remainInt, SuccessCount);
        }

        string SensorSub()
        {
            bool connected = activation != null && activation.IsConnected;
            return connected ? "센서가 연결되었어요! 준비되면 아래 버튼을 눌러 주세요." : "센서 연결 확인 중이에요";
        }

        void ShowGroups(bool attach, bool exercise, bool result)
        {
            if (groupAttach != null) groupAttach.SetActive(attach);
            if (groupExercise != null) groupExercise.SetActive(exercise);
            if (groupResult != null) groupResult.SetActive(result);
            if (signalBarRoot != null) signalBarRoot.SetActive(!result);
        }

        void Publish(string step, string title, string sub, List<RemoteOption> options, int remain = -1, int count = -1)
        {
            if (remoteBridge == null) remoteBridge = RemoteBridge.Instance;
            if (remoteBridge != null) remoteBridge.PublishUi(step, title, sub, options, remain, count);
        }

        // 안내를 말하고 대략 몇 초 걸리는지 돌려준다. Speech.Say는 앞 음성을 끊고 말하므로 쌓이지 않는다.
        // 3초짜리 쥐기·펴기 단계는 문구를 짧게 두고, 앞 단계 안내는 이 길이만큼 화면을 기다린다.
        static float Say(string text)
        {
            Speech.Say(text);
            int syllables = 0, pauses = 0;
            foreach (char c in text)
            {
                if ((c >= '\uAC00' && c <= '\uD7A3') || char.IsDigit(c)) syllables++;
                else if (c == '.' || c == '!' || c == '?' || c == ',') pauses++;
            }
            // shortcut: 브라우저 음성(속도 0.9) 기준 초당 약 5음절 추정, 음성 끝 이벤트를 받게 되면 그걸로 바꾼다
            return syllables / 5f + pauses * 0.25f + 0.3f;
        }

        void StopRoutine()
        {
            if (routine != null) { StopCoroutine(routine); routine = null; }
        }
    }
}
