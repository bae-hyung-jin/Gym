using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace MiriSquat
{
    // P3-5: 의자 스쿼트 13단계 체험 상태 기계 (아이패드 리모컨 · 모니터 버튼 · 직원 키 단일 처리)
    // 2026-12-16: 처음 화면에서 '주먹 꽉 쥐기'(GripCoach)로 갈 수 있다. 허벅지 밴드가 없어 useThighSensor 기본값은 끔(카메라만으로 스쿼트)
    // 4-5 상태: idle -> safety -> condition_age -> condition_sex -> condition_discomfort
    //           -> sensor -> practice -> countdown -> test <-> paused -> result -> save_nick -> saved
    public class ExperienceFlow : MonoBehaviour
    {
        public enum Step
        {
            Idle = 0,
            Safety = 1,
            ConditionAge = 2,
            ConditionSex = 3,
            ConditionDiscomfort = 4,
            Sensor = 5,
            Practice = 6,
            Countdown = 7,
            Test = 8,
            Paused = 9,
            Result = 10,
            SaveNick = 11,
            Saved = 12,
            Grip = 13, // 주먹 꽉 쥐기 (GripCoach가 진행)
        }

        [Header("▼ [핵심 컴포넌트 연결]")]
        [SerializeField] SquatCounter counter;
        [SerializeField] MuscleActivation muscleActivation;
        [SerializeField] ResultCard resultCard;
        [SerializeField] RemoteBridge remoteBridge;
        [SerializeField] RecordStore recordStore;
        [SerializeField] RecordBoardView recordBoardView;
        [SerializeField] StationHud stationHud;

        [Header("▼ [주먹 꽉 쥐기 · 근력센서 (2026-12-16)]")]
        [SerializeField] GripCoach gripCoach; // 비우면 같은 오브젝트에서 찾는다. 없으면 처음 화면에 '주먹 쥐기' 버튼이 안 나온다
        [Tooltip("허벅지 밴드로 근력센서를 붙일 때만 켠다. 끄면 스쿼트는 센서 단계 없이 카메라만으로 진행한다")]
        [SerializeField] bool useThighSensor = false;
        [Tooltip("허벅지 센서 전용 표시(3D 허벅지, 근육 게이지 등). useThighSensor가 꺼져 있으면 숨긴다")]
        [SerializeField] GameObject[] thighSensorObjects;
        [Tooltip("GripStation 씬에서 켠다. 대기 화면 대신 바로 주먹 꽉 쥐기로 시작하고, 뒤로·처음으로는 메인(intro)으로 간다")]
        [SerializeField] bool startInGrip = false;
        public bool StartInGrip => startInGrip && gripCoach != null;

        [Header("▼ [기본 6패널 (기존 씬 호환)]")]
        [SerializeField] GameObject panelSafety;
        [SerializeField] GameObject panelProfile;
        [SerializeField] GameObject panelPractice;
        [SerializeField] GameObject panelCountdown;
        [SerializeField] GameObject panelMeasure;
        [SerializeField] GameObject panelResult;

        [Header("▼ [세부 13단계 패널 (선택 연결 — 비우면 기본 패널과 HUD로 자동 표시)]")]
        [SerializeField] GameObject panelIdle;
        [SerializeField] GameObject panelAge;
        [SerializeField] GameObject panelSex;
        [SerializeField] GameObject panelDiscomfort;
        [SerializeField] GameObject panelSensor;
        [SerializeField] GameObject panelPaused;
        [SerializeField] GameObject panelSaveNick;
        [SerializeField] GameObject panelSaved;

        [Header("▼ [단계별 텍스트 슬롯 (TMP 또는 UI Text)]")]
        [SerializeField] UiTextSlot profileSummaryText;
        [SerializeField] UiTextSlot discomfortGuideText;
        [SerializeField] UiTextSlot practiceGuideText;
        [SerializeField] UiTextSlot countdownNumberText;
        [SerializeField] UiTextSlot measureTimerText;
        [SerializeField] UiTextSlot measureCountText;
        [SerializeField] UiTextSlot measureFeedbackText;
        [SerializeField] UiTextSlot subtitleText;
        [SerializeField] UiTextSlot saveNickText;
        [SerializeField] GameObject pauseOverlay;

        [Header("▼ [선택 버튼 하이라이트용 (비워도 이름 자동 탐색)]")]
        [SerializeField] Button[] ageButtons;
        [SerializeField] Button[] sexButtons;
        [SerializeField] Button[] discomfortButtons;

        [Header("▼ [시간 설정]")]
        [SerializeField] float measureDurationSeconds = 30f;
        [SerializeField] float practiceRestCalibSeconds = 2f;
        [SerializeField] float missingPauseThresholdSeconds = 5f;
        [SerializeField] float resultAutoResetSeconds = 30f;
        [SerializeField] float optionHighlightSeconds = 0.5f;

        public Step CurrentStep { get; private set; } = Step.Idle;
        public string AgeGroup { get; private set; } = "70-74";
        public string Sex { get; private set; } = "F";
        public string Discomfort { get; private set; } = "none";
        public float RemainingTime => remainingTime;
        public string PendingNickname => pendingNickname;

        public event Action<Step> StepChanged;
        public event Action<string, string> OptionHighlighted; // (id, label)

        int selectedStartAge = 70;
        bool selectedFemale = true;
        int selectedDiscomfort = 0; // 0=none, 1=knee, 2=back

        float remainingTime;
        int lastPublishedRemain = -1;
        int lastPublishedCount = -1;
        float resultIdleTimer;
        int lastFinalCount;
        string pendingNickname = "";
        int renickUsedCount;
        bool hasSavedCurrentResult;
        bool awaitingTransition;
        Coroutine stepRoutine;
        Coroutine highlightRoutine;
        Coroutine recalibRoutine;

        static readonly Color BtnNormalColor = new Color(0.18f, 0.25f, 0.36f, 1f);
        static readonly Color BtnSelectedColor = new Color(1.00f, 0.77f, 0.19f, 1f); // #FFC531

        void Awake()
        {
            if (remoteBridge == null) remoteBridge = GetComponent<RemoteBridge>() ?? RemoteBridge.Instance;
            if (recordStore == null) recordStore = GetComponent<RecordStore>() ?? RecordStore.Instance;
            if (recordBoardView == null) recordBoardView = GetComponent<RecordBoardView>();
            if (stationHud == null) stationHud = GetComponent<StationHud>();
            if (gripCoach == null) gripCoach = GetComponent<GripCoach>();
        }

        void OnEnable()
        {
            Speech.SubtitleChanged += OnSubtitleChanged;
            if (counter != null)
            {
                counter.RepCompleted += OnRepCompleted;
                counter.FeedbackChanged += OnFeedbackChanged;
            }
            if (PoseBridge.Instance != null)
                PoseBridge.Instance.StatusChanged += OnBridgeStatus;
            if (remoteBridge != null)
                remoteBridge.OptionChosen += OnRemoteOptionChosen;
        }

        void OnDisable()
        {
            Speech.SubtitleChanged -= OnSubtitleChanged;
            if (counter != null)
            {
                counter.RepCompleted -= OnRepCompleted;
                counter.FeedbackChanged -= OnFeedbackChanged;
            }
            if (PoseBridge.Instance != null)
                PoseBridge.Instance.StatusChanged -= OnBridgeStatus;
            if (remoteBridge != null)
                remoteBridge.OptionChosen -= OnRemoteOptionChosen;
        }

        void Start()
        {
            if (remoteBridge == null)
            {
                remoteBridge = RemoteBridge.Instance;
                if (remoteBridge != null)
                {
                    remoteBridge.OptionChosen -= OnRemoteOptionChosen;
                    remoteBridge.OptionChosen += OnRemoteOptionChosen;
                }
            }
            if (recordStore == null) recordStore = RecordStore.Instance;

            if (thighSensorObjects != null)
            {
                foreach (var go in thighSensorObjects)
                    if (go != null) go.SetActive(useThighSensor);
            }

            AutoBindProfileButtons();
            GoIdle();
        }

        void Update()
        {
            if (CurrentStep == Step.Sensor && remoteBridge != null && muscleActivation != null)
            {
                string sub = muscleActivation.IsConnected
                    ? "허벅지 띠가 연결되었어요! 준비되면 아래 버튼을 눌러 주세요."
                    : "허벅지 띠 연결 확인 중이에요 (없어도 진행할 수 있어요)";
                remoteBridge.UpdateSub(sub);
            }
            else if (CurrentStep == Step.Test)
            {
                UpdateTestStep();
            }
            else if (CurrentStep == Step.Result || CurrentStep == Step.SaveNick || CurrentStep == Step.Saved)
            {
                // 결과 이후 30초 무입력 시 자동으로 처음(idle) 화면 복귀
                if (HasAnyPointerOrKeyInput()) resultIdleTimer = 0f;
                resultIdleTimer += Time.deltaTime;
                if (resultIdleTimer >= resultAutoResetSeconds)
                {
                    GoIdle();
                }
            }
        }

        // ============================================================
        // 단일 입력 진입점 (아이패드 · 모니터 버튼 · 직원 숫자키 공통)
        // ============================================================

        public void ChooseOption(string optionId)
        {
            if (remoteBridge != null)
                remoteBridge.TriggerOptionById(optionId);
            else
                OnRemoteOptionChosen(optionId);
        }

        void OnRemoteOptionChosen(string id)
        {
            if (awaitingTransition || string.IsNullOrEmpty(id)) return;
            resultIdleTimer = 0f;

            string label = FindOptionLabel(id);
            OptionHighlighted?.Invoke(id, label);
            if (stationHud != null) stationHud.ShowSelectionHighlight(id, label);

            if (highlightRoutine != null) StopCoroutine(highlightRoutine);
            highlightRoutine = StartCoroutine(ApplyOptionAfterHighlight(id));
        }

        IEnumerator ApplyOptionAfterHighlight(string id)
        {
            awaitingTransition = true;
            if (optionHighlightSeconds > 0f)
                yield return new WaitForSeconds(optionHighlightSeconds);
            awaitingTransition = false;
            highlightRoutine = null;
            ProcessOption(id);
        }

        void ProcessOption(string id)
        {
            // 리모컨 맨 위 '메인으로': 어느 단계에서든 intro로
            if (id == "go_intro") { OnGoMain(); return; }

            switch (CurrentStep)
            {
                case Step.Idle:
                    if (id == "start") EnterSafety();
                    else if (id == "grip") EnterGrip();
                    else if (id == "prev") OnGoMain();
                    break;

                case Step.Grip:
                    if (gripCoach != null) gripCoach.HandleOption(id);
                    break;

                case Step.Safety:
                    if (id == "prev") GoIdle();
                    else if (id == "ok") EnterConditionAge();
                    break;

                case Step.ConditionAge:
                    if (id == "prev") { EnterSafety(); break; }
                    ApplyAgeGroup(id);
                    EnterConditionSex();
                    break;

                case Step.ConditionSex:
                    if (id == "prev") { EnterConditionAge(); break; }
                    ApplySex(id);
                    EnterConditionDiscomfort();
                    break;

                case Step.ConditionDiscomfort:
                    if (id == "prev") { EnterConditionSex(); break; }
                    ApplyDiscomfort(id);
                    if (useThighSensor) EnterSensor();
                    else EnterPractice();
                    break;

                case Step.Sensor:
                    if (id == "ready") EnterPractice();
                    else if (id == "prev") EnterConditionDiscomfort();
                    break;

                case Step.Paused:
                    if (id == "resume") ResumeTestFromPause();
                    else if (id == "home") GoIdle();
                    break;

                case Step.Result:
                    if (id == "save") EnterSaveNick();
                    else if (id == "again") OnRetryMeasure();
                    else if (id == "home") GoIdle();
                    break;

                case Step.SaveNick:
                    if (id == "ok") ConfirmSaveRecord();
                    else if (id == "renick") RerollNickname();
                    else if (id == "back") ReturnToResultWithoutSaving();
                    break;

                case Step.Saved:
                    if (id == "again") OnRetryMeasure();
                    else if (id == "home") GoIdle();
                    break;
            }
        }

        // ============================================================
        // 13단계 상태 진입 로직 (4-5 표와 1:1 일치)
        // ============================================================

        public void GoIdle()
        {
            StopActiveRoutines();
            Speech.Stop();
            if (gripCoach != null && gripCoach.IsActive) gripCoach.StopGrip();

            AgeGroup = "70-74";
            Sex = "F";
            Discomfort = "none";
            selectedStartAge = 70;
            selectedFemale = true;
            selectedDiscomfort = 0;
            resultIdleTimer = 0f;
            lastFinalCount = 0;
            pendingNickname = "";
            renickUsedCount = 0;
            hasSavedCurrentResult = false;

            if (pauseOverlay != null) pauseOverlay.SetActive(false);
            if (counter != null)
            {
                counter.SetCounting(false);
                counter.SetEasyMode(false);
                counter.ResetCount();
            }
            if (muscleActivation != null)
            {
                muscleActivation.SetRecording(false);
                muscleActivation.ResetCalibration();
            }

            if (StartInGrip)
            {
                EnterGrip();
                return;
            }

            SetStep(Step.Idle);
            // 큰 화면은 대기 단계에 panelSafety('의자 앉았다 일어나기 체험', '시작할게요')와 오른쪽 위 '메인으로'를 보여 준다. 리모컨도 같은 버튼만 낸다.
            // 주먹 쥐기는 첫 화면의 '주먹 꽉 쥐기'(GripStation)로 간다.
            var idleOptions = new List<RemoteOption> { new RemoteOption("start", "시작할게요"), new RemoteOption("prev", "메인으로") };
            Publish("idle", "의자 앉았다 일어나기 체험", "의자에 깊숙이 앉고, 발은 어깨너비로 바닥에 붙여 주세요", idleOptions);
            Speech.Say("안녕하세요! 의자 앉았다 일어나기 체험을 해 볼까요? 준비되면 시작할게요를 눌러 주세요.");
        }

        // 주먹 꽉 쥐기: 근력센서 코칭은 GripCoach가 맡고, 여기서는 스쿼트 화면을 모두 숨긴다
        void EnterGrip()
        {
            if (gripCoach == null) return;
            StopActiveRoutines();
            if (counter != null) counter.SetCounting(false);
            if (pauseOverlay != null) pauseOverlay.SetActive(false);
            SetStep(Step.Grip);
            gripCoach.Begin();
        }

        // GripCoach 결과 화면의 '앉았다 일어나기 하기'
        public void StartSquatFromGrip()
        {
            EnterSafety();
        }

        void EnterSafety()
        {
            StopActiveRoutines();
            SetStep(Step.Safety);
            // 큰 화면은 대기와 같은 panelSafety('시작할게요')를 보여 준다
            Publish("safety", "시작하기 전에 확인해 주세요",
                "의자에 깊숙이 앉고 발은 어깨너비로 바닥에 붙여 주세요",
                new List<RemoteOption> { new RemoteOption("ok", "시작할게요"), new RemoteOption("prev", "← 뒤로") });
            Speech.Say("의자에 깊숙이 앉고, 발은 어깨너비로 바닥에 붙여 주세요. 무릎이나 허리가 아프면 바로 멈춰도 됩니다. 시작할게요 버튼을 눌러 주세요.");
        }

        void EnterConditionAge()
        {
            StopActiveRoutines();
            SetStep(Step.ConditionAge);
            UpdateProfileSummary();
            Publish("condition_age", "나이를 골라 주세요", "",
                new List<RemoteOption>
                {
                    new RemoteOption("60-64", "60~64세"),
                    new RemoteOption("65-69", "65~69세"),
                    new RemoteOption("70-74", "70~74세"),
                    new RemoteOption("75-79", "75~79세"),
                    new RemoteOption("80+", "80세 이상"),
                    new RemoteOption("prev", "← 뒤로"),
                });
            Speech.Say("나이를 골라 주세요.");
        }

        void EnterConditionSex()
        {
            StopActiveRoutines();
            SetStep(Step.ConditionSex);
            UpdateProfileSummary();
            Publish("condition_sex", "성별을 골라 주세요", "",
                new List<RemoteOption>
                {
                    new RemoteOption("F", "여성"),
                    new RemoteOption("M", "남성"),
                    new RemoteOption("prev", "← 뒤로"),
                });
            Speech.Say("성별을 골라 주세요.");
        }

        void EnterConditionDiscomfort()
        {
            StopActiveRoutines();
            SetStep(Step.ConditionDiscomfort);
            UpdateProfileSummary();
            Publish("condition_discomfort", "불편한 곳이 있나요?", "",
                new List<RemoteOption>
                {
                    new RemoteOption("none", "없어요"),
                    new RemoteOption("knee", "무릎이 불편해요"),
                    new RemoteOption("back", "허리가 불편해요"),
                    new RemoteOption("prev", "← 뒤로"),
                });
            Speech.Say("무릎이나 허리에 불편한 곳이 있나요?");
        }

        void EnterSensor()
        {
            StopActiveRoutines();
            SetStep(Step.Sensor);
            string sub = (muscleActivation != null && muscleActivation.IsConnected)
                ? "허벅지 띠가 연결되었어요! 준비되면 아래 버튼을 눌러 주세요."
                : "허벅지 띠 연결 확인 중이에요 (없어도 진행할 수 있어요)";
            Publish("sensor", "직원이 허벅지에 밴드를 감아 드려요", sub,
                new List<RemoteOption> { new RemoteOption("ready", "다 감았어요"), new RemoteOption("prev", "← 뒤로") });
            Speech.Say("직원이 허벅지에 밴드를 감아 드려요. 다 감으면 아이패드에서 다 감았어요 버튼을 눌러 주세요.");
        }

        void EnterPractice()
        {
            StopActiveRoutines();
            SetStep(Step.Practice);
            Publish("practice", "한 번 앉았다 일어나 보세요", "가만히 2초 앉은 뒤 한 번만 연습해요", new List<RemoteOption>());
            stepRoutine = StartCoroutine(PracticeRoutine());
        }

        IEnumerator PracticeRoutine()
        {
            if (counter != null)
            {
                counter.SetCounting(false);
                counter.ResetCount();
            }

            if (useThighSensor)
            {
                practiceGuideText.SetText("허벅지 센서를 맞추고 있어요.\n2초만 가만히 앉아 계세요.");
                Speech.Say("잠시 가만히 앉아 계세요. 센서를 맞추고 있어요.");
                if (muscleActivation != null) muscleActivation.BeginRestCalibration();
            }
            else
            {
                practiceGuideText.SetText("의자에 편하게 앉아 계세요.\n카메라가 몸을 찾고 있어요.");
                Speech.Say("잠시 의자에 편하게 앉아 계세요.");
            }

            yield return new WaitForSeconds(practiceRestCalibSeconds);

            if (useThighSensor && muscleActivation != null)
            {
                muscleActivation.EndRestCalibration();
                muscleActivation.BeginPracticePeakCapture();
            }

            practiceGuideText.SetText("좋아요! 이제 한 번 앉았다 일어나 보세요.");
            Speech.Say("한 번 앉았다 일어나 보세요.");
            if (counter != null)
            {
                counter.ResetCount();
                counter.SetCounting(true);
            }
            stepRoutine = null;
        }

        void EnterCountdown()
        {
            StopActiveRoutines();
            SetStep(Step.Countdown);
            Publish("countdown", "곧 시작해요", "화면의 숫자를 보고 따라 해 주세요", new List<RemoteOption>(), remain: 3, count: -1);
            stepRoutine = StartCoroutine(CountdownRoutine());
        }

        IEnumerator CountdownRoutine()
        {
            if (counter != null) counter.SetCounting(false);

            int[] nums = { 3, 2, 1 };
            string[] words = { "셋", "둘", "하나" };
            for (int i = 0; i < 3; i++)
            {
                countdownNumberText.SetText(nums[i].ToString());
                if (remoteBridge != null) remoteBridge.UpdateInfo(nums[i], -1);
                Speech.Say(words[i]);
                yield return new WaitForSeconds(1f);
            }

            countdownNumberText.SetText("시작!");
            if (remoteBridge != null) remoteBridge.UpdateInfo(0, 0);
            Speech.Say("시작하세요!");
            yield return new WaitForSeconds(0.5f);

            stepRoutine = null;
            EnterTest(resetTimer: true);
        }

        void EnterTest(bool resetTimer)
        {
            SetStep(Step.Test);
            if (resetTimer)
            {
                remainingTime = measureDurationSeconds;
                if (counter != null)
                {
                    counter.ResetCount();
                    counter.SetCounting(true);
                }
                if (useThighSensor && muscleActivation != null)
                {
                    muscleActivation.ResetRecording();
                    muscleActivation.SetRecording(true);
                }
            }
            else
            {
                if (counter != null) counter.SetCounting(true);
                if (useThighSensor && muscleActivation != null) muscleActivation.SetRecording(true);
            }

            if (pauseOverlay != null) pauseOverlay.SetActive(false);

            int remainInt = Mathf.CeilToInt(remainingTime);
            int curCount = counter != null ? counter.Count : 0;
            lastPublishedRemain = remainInt;
            lastPublishedCount = curCount;

            Publish("test", "의자에서 앉았다 일어나세요", "", new List<RemoteOption>(), remain: remainInt, count: curCount);
            measureCountText.SetText($"{curCount}회");
            measureTimerText.SetText($"{remainInt}초");
            measureFeedbackText.SetText(resetTimer ? "편안하게 앉았다 일어나세요" : "다시 이어서 해 볼까요!");
        }

        void UpdateTestStep()
        {
            // 5초 이상 미감지 시 paused 상태로 전환
            if (counter != null && !counter.IsTracking && counter.NotVisibleDuration >= missingPauseThresholdSeconds)
            {
                EnterPaused();
                return;
            }

            remainingTime -= Time.deltaTime;
            if (remainingTime < 0f) remainingTime = 0f;

            int remainInt = Mathf.CeilToInt(remainingTime);
            int curCount = counter != null ? counter.Count : 0;
            measureTimerText.SetText($"{remainInt}초");

            if (remainInt != lastPublishedRemain || curCount != lastPublishedCount)
            {
                lastPublishedRemain = remainInt;
                lastPublishedCount = curCount;
                if (remoteBridge != null) remoteBridge.UpdateInfo(remainInt, curCount);
            }

            if (remainingTime <= 0f)
            {
                FinishTest();
            }
        }

        void EnterPaused()
        {
            if (counter != null) counter.SetCounting(false);
            if (muscleActivation != null) muscleActivation.SetRecording(false);
            if (pauseOverlay != null) pauseOverlay.SetActive(true);

            SetStep(Step.Paused);
            measureFeedbackText.SetText("잠시 멈췄어요. 몸 전체가 보이게 서 주세요");
            Publish("paused", "잠깐 멈췄어요", "몸 전체가 화면에 보이게 자리한 뒤 눌러 주세요",
                new List<RemoteOption>
                {
                    new RemoteOption("resume", "다시 하기"),
                    new RemoteOption("home", "처음으로"),
                });
            Speech.Say("잠시 멈췄어요. 몸 전체가 화면에 보이게 서 주신 뒤 다시 하기 버튼을 눌러 주세요.");
        }

        void ResumeTestFromPause()
        {
            Speech.Say("다시 이어서 시작할게요.");
            EnterTest(resetTimer: false);
        }

        void FinishTest()
        {
            if (counter != null) counter.SetCounting(false);
            if (muscleActivation != null) muscleActivation.SetRecording(false);
            if (pauseOverlay != null) pauseOverlay.SetActive(false);

            SetStep(Step.Result);
            resultIdleTimer = 0f;
            hasSavedCurrentResult = false;
            renickUsedCount = 0;
            pendingNickname = "";

            lastFinalCount = counter != null ? counter.Count : 0;
            string[] tags = counter != null ? counter.GetDistinctFeedbackTags().ToArray() : Array.Empty<string>();

            // 허벅지 센서를 쓰지 않으면(useThighSensor 끔) 근육 카드에 아래팔 신호가 섞이지 않게 0으로 넘긴다
            bool thigh = useThighSensor && muscleActivation != null;
            float avgL = thigh ? muscleActivation.AvgLeft : 0f;
            float avgR = thigh ? muscleActivation.AvgRight : 0f;
            float peakL = thigh ? muscleActivation.PeakLeft : 0f;
            float peakR = thigh ? muscleActivation.PeakRight : 0f;
            bool hadEmg = thigh && (muscleActivation.IsConnected || peakL > 0.01f || peakR > 0.01f);

            if (resultCard != null)
            {
                resultCard.ShowResult(lastFinalCount, selectedStartAge, selectedFemale, Discomfort, avgL, avgR, peakL, peakR, hadEmg, tags);
            }

            PublishResultOptions();
        }

        void PublishResultOptions()
        {
            var opts = new List<RemoteOption>();
            if (!hasSavedCurrentResult)
                opts.Add(new RemoteOption("save", "기록 남기기"));
            opts.Add(new RemoteOption("again", "한 번 더"));
            opts.Add(new RemoteOption("home", "처음으로"));
            Publish("result", "수고하셨어요!", "결과를 확인한 뒤 아래 버튼을 눌러 주세요", opts);
        }

        void EnterSaveNick()
        {
            SetStep(Step.SaveNick);
            resultIdleTimer = 0f;
            renickUsedCount = 0;
            pendingNickname = NicknameGenerator.Generate();
            PublishSaveNickOptions();
            Speech.Say($"{pendingNickname} 이름으로 오늘의 기록을 남길까요?");
        }

        void RerollNickname()
        {
            renickUsedCount++;
            pendingNickname = NicknameGenerator.Generate(pendingNickname);
            resultIdleTimer = 0f;
            PublishSaveNickOptions();
            Speech.Say($"{pendingNickname} 이름은 어떠세요?");
        }

        void PublishSaveNickOptions()
        {
            saveNickText.SetText($"오늘의 별명: {pendingNickname}");
            var opts = new List<RemoteOption> { new RemoteOption("ok", "네") };
            // P4-5: renick으로 1번 더 바꿀 수 있음
            if (renickUsedCount < 1)
                opts.Add(new RemoteOption("renick", "다른 이름"));
            opts.Add(new RemoteOption("back", "안 남길래요"));

            Publish("save_nick", "이 이름으로 남길까요?", pendingNickname, opts);
        }

        void ReturnToResultWithoutSaving()
        {
            SetStep(Step.Result);
            resultIdleTimer = 0f;
            PublishResultOptions();
        }

        void ConfirmSaveRecord()
        {
            hasSavedCurrentResult = true;
            RecordItem saved = default;
            if (recordStore != null)
            {
                saved = recordStore.SaveRecord(pendingNickname, AgeGroup, Sex, lastFinalCount);
            }
            else
            {
                saved = new RecordItem
                {
                    nick = pendingNickname,
                    age = AgeGroup,
                    sex = Sex,
                    count = lastFinalCount,
                    ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    team = false,
                };
            }

            SetStep(Step.Saved);
            resultIdleTimer = 0f;

            if (recordBoardView != null)
                recordBoardView.ShowBoard(saved);

            Publish("saved", "기록을 남겼어요!", $"{saved.nick} · {saved.count}회",
                new List<RemoteOption>
                {
                    new RemoteOption("again", "한 번 더"),
                    new RemoteOption("home", "처음으로"),
                });
            Speech.Say("오늘의 기록을 남겼어요! 정말 잘하셨어요.");
        }

        // ============================================================
        // 직원용 기능 (StaffKeys) 및 기존 버튼 호환 public 메서드
        // ============================================================

        // F4: 센서 단계 건너뛰기 (근전도 없이 진행)
        public void SkipSensorStep()
        {
            if (CurrentStep == Step.Grip)
            {
                if (gripCoach != null) gripCoach.SkipAttach();
                return;
            }
            if (CurrentStep == Step.Sensor)
            {
                Speech.Say("허벅지 띠 없이 카메라만으로 진행할게요.");
                EnterPractice();
            }
            else if (CurrentStep == Step.Practice)
            {
                OnSkipPractice();
            }
        }

        // F2: 근전도 기준값 다시 맞추기
        public void RecalibrateEmg()
        {
            if (CurrentStep == Step.Grip)
            {
                if (gripCoach != null) gripCoach.Recalibrate();
                return;
            }
            if (muscleActivation == null) return;
            if (recalibRoutine != null) StopCoroutine(recalibRoutine);
            recalibRoutine = StartCoroutine(RecalibrateEmgRoutine());
        }

        IEnumerator RecalibrateEmgRoutine()
        {
            muscleActivation.BeginRestCalibration();
            subtitleText.SetText("허벅지 센서를 다시 맞추고 있어요 (2초)...");
            yield return new WaitForSeconds(practiceRestCalibSeconds);
            muscleActivation.EndRestCalibration();
            subtitleText.SetText("허벅지 센서 기준값을 다시 맞췄어요.");
            recalibRoutine = null;
        }

        // 기존 모니터 UI 버튼 호환 메서드 (모두 단일 처리 경로 사용)
        public void OnSafetyConfirmed() => ChooseOption(CurrentStep == Step.Idle ? "start" : "ok");

        public void OnAgeSelected(int startAge)
        {
            string code = startAge >= 80 ? "80+" : $"{startAge}-{startAge + 4}";
            if (CurrentStep == Step.ConditionAge) ChooseOption(code);
            else ApplyAgeGroup(code);
        }

        public void OnSexSelected(bool female)
        {
            string code = female ? "F" : "M";
            if (CurrentStep == Step.ConditionSex) ChooseOption(code);
            else ApplySex(code);
        }

        public void OnDiscomfortSelected(int kind)
        {
            string code = kind == 1 ? "knee" : (kind == 2 ? "back" : "none");
            if (CurrentStep == Step.ConditionDiscomfort) ChooseOption(code);
            else ApplyDiscomfort(code);
        }

        public void OnProfileConfirmed()
        {
            if (CurrentStep == Step.ConditionAge) EnterConditionSex();
            else if (CurrentStep == Step.ConditionSex) EnterConditionDiscomfort();
            else if (CurrentStep == Step.ConditionDiscomfort) { if (useThighSensor) EnterSensor(); else EnterPractice(); }
            else if (CurrentStep == Step.Sensor) EnterPractice();
        }

        public void OnSkipPractice()
        {
            if (CurrentStep != Step.Practice) return;
            if (muscleActivation != null) muscleActivation.EndPracticePeakCapture();
            EnterCountdown();
        }

        public void OnRetryMeasure()
        {
            StopActiveRoutines();
            Speech.Stop();
            resultIdleTimer = 0f;
            if (pauseOverlay != null) pauseOverlay.SetActive(false);
            if (counter != null)
            {
                counter.SetCounting(false);
                counter.ResetCount();
            }
            if (muscleActivation != null)
            {
                muscleActivation.SetRecording(false);
                muscleActivation.ResetRecording();
            }
            EnterCountdown();
        }

        public void OnRestart() => GoIdle();

        public void OnGoMain()
        {
            Speech.Stop();
            // 새 메인 화면(intro)이 생기기 전에는 지금 장면을 다시 연다
            SceneManager.LoadScene(Application.CanStreamedLevelBeLoaded("intro") ? "intro" : SceneManager.GetActiveScene().name);
        }

        // ============================================================
        // 내부 헬퍼 및 이벤트 핸들러
        // ============================================================

        void ApplyAgeGroup(string code)
        {
            switch (code)
            {
                case "60-64": selectedStartAge = 60; AgeGroup = "60-64"; break;
                case "65-69": selectedStartAge = 65; AgeGroup = "65-69"; break;
                case "70-74": selectedStartAge = 70; AgeGroup = "70-74"; break;
                case "75-79": selectedStartAge = 75; AgeGroup = "75-79"; break;
                default:      selectedStartAge = 80; AgeGroup = "80+"; break;
            }
            UpdateProfileSummary();
        }

        void ApplySex(string code)
        {
            selectedFemale = code != "M";
            Sex = selectedFemale ? "F" : "M";
            UpdateProfileSummary();
        }

        void ApplyDiscomfort(string code)
        {
            if (code == "knee")
            {
                selectedDiscomfort = 1;
                Discomfort = "knee";
                if (counter != null) counter.SetEasyMode(true);
                discomfortGuideText.SetText("편한 만큼만 앉았다 일어나세요");
                Speech.Say("편한 만큼만 앉았다 일어나세요.");
            }
            else if (code == "back")
            {
                selectedDiscomfort = 2;
                Discomfort = "back";
                if (counter != null) counter.SetEasyMode(false);
                discomfortGuideText.SetText("허리를 무리하게 숙이지 말고 천천히 움직여 주세요");
            }
            else
            {
                selectedDiscomfort = 0;
                Discomfort = "none";
                if (counter != null) counter.SetEasyMode(false);
                discomfortGuideText.SetText("바른 자세로 편안하게 진행해요");
            }
            UpdateProfileSummary();
        }

        void OnRepCompleted(int count)
        {
            if (CurrentStep == Step.Practice)
            {
                if (muscleActivation != null) muscleActivation.EndPracticePeakCapture();
                practiceGuideText.SetText("잘하셨어요! 곧 본 측정을 시작할게요.");
                EnterCountdown();
            }
            else if (CurrentStep == Step.Test)
            {
                measureCountText.SetText($"{count}회");
                lastPublishedCount = count;
                if (remoteBridge != null) remoteBridge.UpdateInfo(Mathf.CeilToInt(remainingTime), count);
                Speech.Say(Speech.KoreanCount(count));
            }
        }

        void OnFeedbackChanged(string code, string message)
        {
            if (CurrentStep == Step.Test)
            {
                measureFeedbackText.SetText(message);
                // 횟수 낭독 직후 기본 칭찬은 겹치지 않게 교정/미감지 안내만 음성 재생
                if (code != "good")
                    Speech.Say(message);
            }
            else if (CurrentStep == Step.Practice)
            {
                practiceGuideText.SetText(message);
            }
        }

        void OnSubtitleChanged(string text)
        {
            subtitleText.SetText(text);
        }

        void OnBridgeStatus(string status)
        {
            if (status == "camera_error")
                subtitleText.SetText("카메라를 찾을 수 없어요. 카메라 연결과 권한을 확인해 주세요.");
            else if (status == "model_error")
                subtitleText.SetText("자세 인식 모델을 불러오지 못했어요. 인터넷 연결을 확인해 주세요.");
            else if (status == "no_korean_voice")
                subtitleText.SetText("자막 안내로 진행할게요.");
        }

        void Publish(string step, string title, string sub, List<RemoteOption> options, int remain = -1, int count = -1)
        {
            if (remoteBridge != null)
                remoteBridge.PublishUi(step, title, sub, options, remain, count);
        }

        string FindOptionLabel(string id)
        {
            if (remoteBridge != null && remoteBridge.CurrentUi != null && remoteBridge.CurrentUi.options != null)
            {
                var opts = remoteBridge.CurrentUi.options;
                for (int i = 0; i < opts.Count; i++)
                {
                    if (opts[i].id == id) return opts[i].label;
                }
            }
            return id;
        }

        void SetStep(Step step)
        {
            // [추가] 다른 화면으로 넘어가면 앞 화면에서 읽던 음성을 바로 끊는다 (새 화면 안내는 SetStep 다음에 나온다).
            // 측정 시작(Test)은 바로 앞의 "시작하세요!", "다시 이어서 시작할게요."를 살리려고 끊지 않는다.
            if (step != CurrentStep && step != Step.Test) Speech.Stop();
            CurrentStep = step;

            bool hasSplitProfilePanels = panelAge != null || panelSex != null || panelDiscomfort != null;
            bool isConditionStep = step == Step.ConditionAge || step == Step.ConditionSex || step == Step.ConditionDiscomfort;

            if (panelIdle != null) panelIdle.SetActive(step == Step.Idle);
            if (panelSafety != null) panelSafety.SetActive(step == Step.Safety || (panelIdle == null && step == Step.Idle));

            if (hasSplitProfilePanels)
            {
                if (panelAge != null) panelAge.SetActive(step == Step.ConditionAge);
                if (panelSex != null) panelSex.SetActive(step == Step.ConditionSex);
                if (panelDiscomfort != null) panelDiscomfort.SetActive(step == Step.ConditionDiscomfort);
                if (panelProfile != null) panelProfile.SetActive(false);
            }
            else if (panelProfile != null)
            {
                panelProfile.SetActive(isConditionStep);
            }

            if (panelSensor != null) panelSensor.SetActive(step == Step.Sensor);
            if (panelPractice != null) panelPractice.SetActive(step == Step.Practice || (panelSensor == null && step == Step.Sensor));
            if (panelCountdown != null) panelCountdown.SetActive(step == Step.Countdown);
            if (panelMeasure != null) panelMeasure.SetActive(step == Step.Test || (panelPaused == null && step == Step.Paused));
            if (panelPaused != null) panelPaused.SetActive(step == Step.Paused);
            if (panelResult != null) panelResult.SetActive(step == Step.Result || (panelSaveNick == null && step == Step.SaveNick) || (panelSaved == null && step == Step.Saved));
            if (panelSaveNick != null) panelSaveNick.SetActive(step == Step.SaveNick);
            if (panelSaved != null) panelSaved.SetActive(step == Step.Saved);

            if (panelSensor == null && step == Step.Sensor)
            {
                practiceGuideText.SetText("직원이 허벅지에 밴드를 감아 드려요.\n다 감으면 옆 아이패드에서 [다 감았어요]를 눌러 주세요.");
            }

            StepChanged?.Invoke(step);
        }

        void StopActiveRoutines()
        {
            if (stepRoutine != null) { StopCoroutine(stepRoutine); stepRoutine = null; }
            if (highlightRoutine != null) { StopCoroutine(highlightRoutine); highlightRoutine = null; }
            awaitingTransition = false;
        }

        void AutoBindProfileButtons()
        {
            if (panelProfile == null) return;
            Transform root = panelProfile.transform;
            if (ageButtons == null || ageButtons.Length == 0)
                ageButtons = FindButtonsByName(root, new[] { "Btn_Age_60", "Btn_Age_65", "Btn_Age_70", "Btn_Age_75", "Btn_Age_80" });
            if (sexButtons == null || sexButtons.Length == 0)
                sexButtons = FindButtonsByName(root, new[] { "Btn_Sex_Female", "Btn_Sex_Male" });
            if (discomfortButtons == null || discomfortButtons.Length == 0)
                discomfortButtons = FindButtonsByName(root, new[] { "Btn_Discomfort_None", "Btn_Discomfort_Knee", "Btn_Discomfort_Back" });
        }

        static Button[] FindButtonsByName(Transform root, string[] names)
        {
            var arr = new Button[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                var t = root.Find(names[i]);
                if (t != null) arr[i] = t.GetComponent<Button>();
            }
            return arr;
        }

        void RefreshProfileButtonHighlights()
        {
            int[] ages = { 60, 65, 70, 75, 80 };
            if (ageButtons != null)
            {
                for (int i = 0; i < ageButtons.Length && i < ages.Length; i++)
                    if (ageButtons[i] != null && ageButtons[i].image != null)
                        ageButtons[i].image.color = (selectedStartAge == ages[i]) ? BtnSelectedColor : BtnNormalColor;
            }
            if (sexButtons != null)
            {
                int sIdx = selectedFemale ? 0 : 1;
                for (int i = 0; i < sexButtons.Length; i++)
                    if (sexButtons[i] != null && sexButtons[i].image != null)
                        sexButtons[i].image.color = (i == sIdx) ? BtnSelectedColor : BtnNormalColor;
            }
            if (discomfortButtons != null)
            {
                for (int i = 0; i < discomfortButtons.Length; i++)
                    if (discomfortButtons[i] != null && discomfortButtons[i].image != null)
                        discomfortButtons[i].image.color = (i == selectedDiscomfort) ? BtnSelectedColor : BtnNormalColor;
            }
        }

        void UpdateProfileSummary()
        {
            string ageStr = selectedStartAge >= 80 ? "80세 이상" : $"{selectedStartAge}~{selectedStartAge + 4}세";
            string sexStr = selectedFemale ? "여성" : "남성";
            string disStr = selectedDiscomfort == 1 ? "무릎 불편" : (selectedDiscomfort == 2 ? "허리 불편" : "불편함 없음");
            profileSummaryText.SetText($"선택하신 정보:  {ageStr}  ·  {sexStr}  ·  {disStr}");
            RefreshProfileButtonHighlights();
        }

        static bool HasAnyPointerOrKeyInput()
        {
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)) return true;
            var kb = Keyboard.current;
            if (kb != null && kb.anyKey.wasPressedThisFrame) return true;
            return false;
#else
            return Input.anyKeyDown || Input.GetMouseButtonDown(0);
#endif
        }
    }
}
