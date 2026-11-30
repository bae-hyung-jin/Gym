using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace MiriSquat
{
    // [추가] T4: 의자 스쿼트 6단계 체험 흐름 컨트롤러 (안전 안내 -> 몸 상태 -> 연습 -> 카운트다운 -> 30초 측정 -> 결과)
    // 모든 버튼은 인스펙터에서 public 메서드로 연결할 수 있고, 패널 GameObject를 켜고 끄는 구조.
    public class ExperienceFlow : MonoBehaviour
    {
        public enum Step
        {
            Safety = 0,
            Profile = 1,
            Practice = 2,
            Countdown = 3,
            Measure = 4,
            Result = 5,
        }

        [Header("▼ [핵심 컴포넌트 연결]")]
        [SerializeField] SquatCounter counter;
        [SerializeField] MuscleActivation muscleActivation;
        [SerializeField] ResultCard resultCard;

        [Header("▼ [6단계 패널 GameObject (인스펙터에서 자유 디자인)]")]
        [SerializeField] GameObject panelSafety;
        [SerializeField] GameObject panelProfile;
        [SerializeField] GameObject panelPractice;
        [SerializeField] GameObject panelCountdown;
        [SerializeField] GameObject panelMeasure;
        [SerializeField] GameObject panelResult;

        [Header("▼ [단계별 텍스트 슬롯 (TMP 또는 UI Text)]")]
        [SerializeField] UiTextSlot profileSummaryText;   // 선택한 연령대·성별·불편 부위 표시
        [SerializeField] UiTextSlot discomfortGuideText;  // "편한 만큼만 앉았다 일어나세요" 안내
        [SerializeField] UiTextSlot practiceGuideText;    // 연습 보정 및 1회 안내
        [SerializeField] UiTextSlot countdownNumberText;  // 3, 2, 1 큰 숫자
        [SerializeField] UiTextSlot measureTimerText;     // 남은 시간 (초)
        [SerializeField] UiTextSlot measureCountText;     // 현재 횟수 (큰 숫자)
        [SerializeField] UiTextSlot measureFeedbackText;  // 실시간 자세 피드백
        [SerializeField] UiTextSlot subtitleText;         // 항상 보이는 음성 자막
        [SerializeField] GameObject pauseOverlay;         // 5초 이상 미감지 시 일시정지 안내 패널

        [Header("▼ [선택 버튼 하이라이트용 (비워도 이름 자동 탐색)]")]
        [SerializeField] Button[] ageButtons;        // 60, 65, 70, 75, 80 순서
        [SerializeField] Button[] sexButtons;        // 여성(0), 남성(1) 순서
        [SerializeField] Button[] discomfortButtons; // 없음(0), 무릎(1), 허리(2) 순서

        [Header("▼ [시간 설정]")]
        [SerializeField] float measureDurationSeconds = 30f;
        [SerializeField] float practiceRestCalibSeconds = 2f;
        [SerializeField] float missingPauseThresholdSeconds = 5f;
        [SerializeField] float resultAutoResetSeconds = 30f;

        public Step CurrentStep { get; private set; } = Step.Safety;

        // 사용자 선택값 (기본값: 70~74세 여성, 불편함 없음)
        int selectedStartAge = 70;
        bool selectedFemale = true;
        int selectedDiscomfort = 0; // 0=없음, 1=무릎, 2=허리

        float remainingTime;
        bool measurePaused;
        float resultIdleTimer;
        Coroutine stepRoutine;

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
        }

        static readonly Color BtnNormalColor   = new Color(0.18f, 0.25f, 0.36f, 1f);
        static readonly Color BtnSelectedColor = new Color(0.12f, 0.65f, 0.49f, 1f);

        void Start()
        {
            AutoBindProfileButtons();
            OnRestart();
        }

        // [추가] 인스펙터에 안 연결돼 있어도 Panel_Profile 안의 버튼들을 이름으로 자동 찾아 선택 색상을 표시
        void AutoBindProfileButtons()
        {
            if (panelProfile == null) return;
            Transform root = panelProfile.transform;
            if (ageButtons == null || ageButtons.Length == 0)
            {
                string[] names = { "Btn_Age_60", "Btn_Age_65", "Btn_Age_70", "Btn_Age_75", "Btn_Age_80" };
                ageButtons = FindButtonsByName(root, names);
            }
            if (sexButtons == null || sexButtons.Length == 0)
            {
                sexButtons = FindButtonsByName(root, new[] { "Btn_Sex_Female", "Btn_Sex_Male" });
            }
            if (discomfortButtons == null || discomfortButtons.Length == 0)
            {
                discomfortButtons = FindButtonsByName(root, new[] { "Btn_Discomfort_None", "Btn_Discomfort_Knee", "Btn_Discomfort_Back" });
            }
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

        void Update()
        {
            if (CurrentStep == Step.Measure)
            {
                UpdateMeasureStep();
            }
            else if (CurrentStep == Step.Result)
            {
                // 결과 화면에서 30초 동안 아무 입력 없으면 자동으로 1번(안전 안내) 화면 복귀
                if (HasAnyPointerOrKeyInput()) resultIdleTimer = 0f;
                resultIdleTimer += Time.deltaTime;
                if (resultIdleTimer >= resultAutoResetSeconds)
                {
                    OnRestart();
                }
            }
        }

        // ---------- 버튼 OnClick() 연결용 public 메서드 ----------

        // 1단계 [시작할게요] 버튼
        public void OnSafetyConfirmed()
        {
            SetStep(Step.Profile);
            UpdateProfileSummary();
            Speech.Say("연령대와 성별, 불편한 곳을 눌러 주세요.");
        }

        // 2단계 연령대 버튼 (60, 65, 70, 75, 80)
        public void OnAgeSelected(int startAge)
        {
            selectedStartAge = startAge;
            UpdateProfileSummary();
        }

        // 2단계 성별 버튼 (true = 여성, false = 남성)
        public void OnSexSelected(bool female)
        {
            selectedFemale = female;
            UpdateProfileSummary();
        }

        // 2단계 불편한 곳 버튼 (0 = 없음, 1 = 무릎이 불편해요, 2 = 허리가 불편해요)
        public void OnDiscomfortSelected(int kind)
        {
            selectedDiscomfort = Mathf.Clamp(kind, 0, 2);
            bool kneeEasy = (selectedDiscomfort == 1);
            if (counter != null) counter.SetEasyMode(kneeEasy);

            if (kneeEasy)
            {
                discomfortGuideText.SetText("편한 만큼만 앉았다 일어나세요");
                Speech.Say("편한 만큼만 앉았다 일어나세요.");
            }
            else if (selectedDiscomfort == 2)
            {
                discomfortGuideText.SetText("허리를 무리하게 숙이지 말고 천천히 움직여 주세요");
            }
            else
            {
                discomfortGuideText.SetText("바른 자세로 편안하게 진행해요");
            }
            UpdateProfileSummary();
        }

        // 2단계 [다음(연습 시작)] 버튼
        public void OnProfileConfirmed()
        {
            StartPractice();
        }

        // 3단계 연습 건너뛰기(보조 버튼)
        public void OnSkipPractice()
        {
            if (CurrentStep != Step.Practice) return;
            if (muscleActivation != null) muscleActivation.EndPracticePeakCapture();
            StartCountdown();
        }

        // [추가] 선택한 나이·성별·불편 부위를 유지한 채 바로 3·2·1 카운트다운 -> 30초 재측정 시작
        public void OnRetryMeasure()
        {
            if (stepRoutine != null) { StopCoroutine(stepRoutine); stepRoutine = null; }
            Speech.Stop();
            measurePaused = false;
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
            StartCountdown();
        }

        // [추가] 메인(intro) 씬으로 돌아가기 버튼 OnClick() 연결용
        public void OnGoMain()
        {
            Speech.Stop();
            SceneManager.LoadScene("intro");
        }

        // 6단계 [처음으로] 버튼
        public void OnRestart()
        {
            if (stepRoutine != null) { StopCoroutine(stepRoutine); stepRoutine = null; }
            Speech.Stop();

            selectedStartAge = 70;
            selectedFemale = true;
            selectedDiscomfort = 0;
            measurePaused = false;
            resultIdleTimer = 0f;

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

            SetStep(Step.Safety);
            Speech.Say("의자에 깊숙이 앉고, 발은 어깨너비로 바닥에 붙여 주세요. 시작할게요 버튼을 눌러 주세요.");
        }

        // ---------- 내부 단계 로직 ----------

        void StartPractice()
        {
            if (stepRoutine != null) StopCoroutine(stepRoutine);
            SetStep(Step.Practice);
            stepRoutine = StartCoroutine(PracticeRoutine());
        }

        IEnumerator PracticeRoutine()
        {
            if (counter != null)
            {
                counter.SetCounting(false);
                counter.ResetCount();
            }

            // 1) 2초간 가만히 앉아 근전도 기준값 보정
            practiceGuideText.SetText("허벅지 센서를 맞추고 있어요.\n2초만 가만히 앉아 계세요.");
            Speech.Say("잠시 가만히 앉아 계세요. 센서를 맞추고 있어요.");
            if (muscleActivation != null) muscleActivation.BeginRestCalibration();

            yield return new WaitForSeconds(practiceRestCalibSeconds);

            if (muscleActivation != null)
            {
                muscleActivation.EndRestCalibration();
                muscleActivation.BeginPracticePeakCapture();
            }

            // 2) 연습 1회 인식 대기
            practiceGuideText.SetText("좋아요! 이제 한 번 앉았다 일어나 보세요.");
            Speech.Say("한 번 앉았다 일어나 보세요.");
            if (counter != null)
            {
                counter.ResetCount();
                counter.SetCounting(true);
            }
            stepRoutine = null;
        }

        void StartCountdown()
        {
            if (stepRoutine != null) StopCoroutine(stepRoutine);
            SetStep(Step.Countdown);
            stepRoutine = StartCoroutine(CountdownRoutine());
        }

        IEnumerator CountdownRoutine()
        {
            if (counter != null) counter.SetCounting(false);

            string[] nums = { "3", "2", "1" };
            string[] words = { "셋", "둘", "하나" };
            for (int i = 0; i < 3; i++)
            {
                countdownNumberText.SetText(nums[i]);
                Speech.Say(words[i]);
                yield return new WaitForSeconds(1f);
            }

            countdownNumberText.SetText("시작!");
            Speech.Say("시작하세요!");
            yield return new WaitForSeconds(0.5f);

            stepRoutine = null;
            StartMeasure();
        }

        void StartMeasure()
        {
            SetStep(Step.Measure);
            remainingTime = measureDurationSeconds;
            measurePaused = false;
            if (pauseOverlay != null) pauseOverlay.SetActive(false);

            if (counter != null)
            {
                counter.ResetCount();
                counter.SetCounting(true);
            }
            if (muscleActivation != null)
            {
                muscleActivation.ResetRecording();
                muscleActivation.SetRecording(true);
            }

            measureCountText.SetText("0회");
            measureTimerText.SetText($"{Mathf.CeilToInt(remainingTime)}초");
            measureFeedbackText.SetText("편안하게 앉았다 일어나세요");
        }

        void UpdateMeasureStep()
        {
            if (counter != null && !counter.IsTracking && counter.NotVisibleDuration >= missingPauseThresholdSeconds)
            {
                if (!measurePaused)
                {
                    measurePaused = true;
                    if (pauseOverlay != null) pauseOverlay.SetActive(true);
                    measureFeedbackText.SetText("잠시 멈췄어요. 몸 전체가 보이게 서 주세요");
                    Speech.Say("잠시 멈췄어요. 몸 전체가 화면에 보이게 서 주세요.");
                }
                return;
            }

            if (measurePaused && (counter == null || counter.IsTracking))
            {
                measurePaused = false;
                if (pauseOverlay != null) pauseOverlay.SetActive(false);
                measureFeedbackText.SetText("다시 이어서 해 볼까요!");
                Speech.Say("다시 이어서 시작할게요.");
            }

            remainingTime -= Time.deltaTime;
            if (remainingTime < 0f) remainingTime = 0f;
            measureTimerText.SetText($"{Mathf.CeilToInt(remainingTime)}초");

            if (remainingTime <= 0f)
            {
                FinishMeasure();
            }
        }

        void FinishMeasure()
        {
            if (counter != null) counter.SetCounting(false);
            if (muscleActivation != null) muscleActivation.SetRecording(false);
            if (pauseOverlay != null) pauseOverlay.SetActive(false);

            SetStep(Step.Result);
            resultIdleTimer = 0f;

            string discomfortCode = selectedDiscomfort == 1 ? "knee" : (selectedDiscomfort == 2 ? "back" : "none");
            int finalCount = counter != null ? counter.Count : 0;
            string[] tags = counter != null ? counter.GetDistinctFeedbackTags().ToArray() : System.Array.Empty<string>();

            float avgL = muscleActivation != null ? muscleActivation.AvgLeft : 0f;
            float avgR = muscleActivation != null ? muscleActivation.AvgRight : 0f;
            float peakL = muscleActivation != null ? muscleActivation.PeakLeft : 0f;
            float peakR = muscleActivation != null ? muscleActivation.PeakRight : 0f;
            bool hadEmg = muscleActivation != null && (muscleActivation.IsConnected || peakL > 0.01f || peakR > 0.01f);

            if (resultCard != null)
            {
                resultCard.ShowResult(finalCount, selectedStartAge, selectedFemale, discomfortCode, avgL, avgR, peakL, peakR, hadEmg, tags);
            }
        }

        void OnRepCompleted(int count)
        {
            if (CurrentStep == Step.Practice)
            {
                if (muscleActivation != null) muscleActivation.EndPracticePeakCapture();
                practiceGuideText.SetText("잘하셨어요! 곧 본 측정을 시작할게요.");
                StartCountdown();
            }
            else if (CurrentStep == Step.Measure)
            {
                measureCountText.SetText($"{count}회");
                Speech.Say(Speech.KoreanCount(count));
            }
        }

        void OnFeedbackChanged(string message)
        {
            if (CurrentStep == Step.Measure)
            {
                measureFeedbackText.SetText(message);
                // 횟수 낭독 직후 기본 칭찬은 겹치지 않게 자세 교정/미감지 안내만 음성 재생
                if (message != "좋아요!")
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
        }

        void SetStep(Step step)
        {
            CurrentStep = step;
            if (panelSafety != null)    panelSafety.SetActive(step == Step.Safety);
            if (panelProfile != null)   panelProfile.SetActive(step == Step.Profile);
            if (panelPractice != null)  panelPractice.SetActive(step == Step.Practice);
            if (panelCountdown != null) panelCountdown.SetActive(step == Step.Countdown);
            if (panelMeasure != null)   panelMeasure.SetActive(step == Step.Measure);
            if (panelResult != null)    panelResult.SetActive(step == Step.Result);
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
