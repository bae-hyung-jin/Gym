using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement; // [추가] 추천 코스 GX룸 단계 이동용
using UnityEngine.UI;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices; // [추가] WebGL 브라우저 팝업(YouTubeModal.jslib) 호출용
#endif

// 문 앞 트리거 또는 에디터 UI 팝업에서 불편한 자세를 선택받아 AI 트레이너(DoorSurvey.Summary)에 전달한다.
public class DoorSurvey : MonoBehaviour
{
    [SerializeField] Font font;
    [SerializeField] DoorTrigger door;
    [SerializeField] string playerTag = "Player";
    [SerializeField] string[] options = { "허리를 숙이기 불편해요", "무릎을 굽히기 불편해요", "팔을 들어올리기 불편해요", "오래 서 있기 힘들어요" };

    [Header("결과 카드 & 패널 연결")]
    [SerializeField] GameObject onboardCanvas;  // [추가] 전체 온보딩 캔버스 (탐험 시작 시 닫기)
    [SerializeField] GameObject surveyPopup;    // [추가] 2/2 몸 상태 선택 팝업
    [SerializeField] Text surveyHintText;       // [추가] 설문 제목 아래 안내 줄 (아무것도 안 고르고 '분석받기'를 누르면 선택 안내로 바뀜)
    [SerializeField] GameObject resultPopup;    // [추가] 분석 결과 추천 코스 팝업
    [SerializeField] Text resultTitleText;      // [추가] 결과 제목 텍스트
    [SerializeField] Text resultRouteText;      // [추가] 추천 기구 코스 텍스트
    [SerializeField] Text resultTipText;        // [추가] 안전 안내 한 줄 텍스트
    [SerializeField] Vector2 routeBoxMinSize = new Vector2(760, 250); // [추가] 단계 상자(RouteBox) 최소 크기 (0,0이면 씬에서 정한 크기 그대로)
    [SerializeField] int routeTextMinFontSize = 26; // [추가] 단계 글자가 넘칠 때 줄어드는 최소 크기 (어르신 가독성 하한)
    int routeBaseFontSize = -1;     // [추가] 씬에서 정한 단계 글자 크기 (처음 한 번 기억)
    float routeBaseLineSpacing = 1f; // [추가] 씬에서 정한 줄 간격 (처음 한 번 기억)

    [Header("추천 코스 안내 HUD & 이동 포인트 (Unity에서 위치·디자인 수정 가능)")]
    [SerializeField] GameObject routeHud;       // [추가] 왼쪽 위 추천 코스 미니 카드 (RouteCard)
    [SerializeField] GameObject reopenSurveyBtn; // [추가] 자유 운동 중 왼쪽 위 '맞춤 코스 선택' 버튼 (Btn_ReopenSurvey)
    [SerializeField] Text routeStepText;        // [추가] 예: "추천 코스 · 1 / 3"
    [SerializeField] Text routeMachineText;     // [추가] 예: "체스트프레스"
    [SerializeField] Text routeMoveBtnText;     // [추가] "기구 앞으로 이동 →" / "GX룸으로 이동 →"
    [SerializeField] Transform playerTransform; // [추가] PlayerArmature (비우면 Player 태그로 자동 탐색)
    [SerializeField] Transform pointChestPress; // [추가] 체스트프레스 앞 이동 포인트
    [SerializeField] Transform pointLegExtension; // [추가] 레그 익스텐션 앞 이동 포인트
    [SerializeField] Transform pointLatPulldown;  // [추가] 랫풀다운 앞 이동 포인트
    [SerializeField] Transform pointLegPress;     // [추가] 파워 레그프레스 배치 후 연결할 이동 포인트

    [Header("2D AI 아바타 코칭 & TTS 연결 (Unity 캔버스에서 디자인 수정 가능)")]
    [SerializeField] GameObject coachBar;         // [추가] 하단 2D 아바타 + 말풍선 묶음 (CoachBar)
    [SerializeField] GameObject openCoachBtn;     // [추가] 말풍선을 닫았을 때 나오는 '대화창 보기' 버튼 (Btn_OpenCoach)
    [SerializeField] Text coachText;              // [추가] 아바타 말풍선 코칭 텍스트 (Txt_CoachSpeech)
    [SerializeField] TrainerVoice trainerVoice;   // [추가] Gemini TTS 음성 재생기 (GymUI의 TrainerVoice)

    [Header("상단 진행도 바 연결 (Unity Slider)")]
    [SerializeField] GameObject progressPanel;    // [추가] 상단 가운데 진행도 바 패널 (ProgressPanel)
    [SerializeField] Slider progressSlider;       // [추가] 게이지 + 미니 트레이너 아이콘 슬라이더
    [SerializeField] Text progressText;           // [추가] 예: "1 / 3 단계 (33%) · 2개 남았어요"

    [Header("루틴 시범 영상 링크 (방식 2: 검수된 안전 영상 풀 + 부위별 기본 링크)")]
    [SerializeField] GeminiClient geminiClient; // [추가] 비워두면 씬에서 자동으로 찾음
    [SerializeField] bool useLiveGoogleSearch = false; // [수정] 무료 API 키에서는 Google Search 도구가 429 제한이라 기본 false (유료 키일 때만 켜기)
    [SerializeField] VideoItem[] curatedVideos; // [추가] 인스펙터에 직접 영상 추가 가능 (비어 있으면 아래 기본 검수 영상 5종 사용)
    [SerializeField] string defaultVideoUrl = "https://www.youtube.com/watch?v=Vm8-ix8r09U"; // [수정] 시니어 의자 스트레칭
    [SerializeField] string backVideoUrl = "https://www.youtube.com/watch?v=H-QUykaDdXI"; // [수정] 의자 5분 무릎·허리 시니어 루틴
    [SerializeField] string shoulderVideoUrl = "https://www.youtube.com/watch?v=bxZBz63MYI8"; // [수정] 레그프레스·레그익스텐션 안전 가이드
    [SerializeField] string kneeVideoUrl = "https://www.youtube.com/watch?v=6Qn-prZpl-Q"; // [수정] 무릎 지키면서 허벅지 키우는 레그 익스텐션
    [SerializeField] string legsVideoUrl = "https://youtube.com/shorts/eb1ggJDALjs?si=PV_0c0ufs_XHnePh"; // [수정] 하체 근력 안전 가이드

    // [추가] 인스펙터가 비어 있어도 바로 동작하는 검증 완료 한국어 시니어 운동 영상 풀 (oEmbed 퍼가기 확인 완료)
    static readonly VideoItem[] DefaultCuratedVideos =
    {
        new VideoItem { title = "의자에서 끝내는 5분 허리·무릎 시니어 관절 루틴", tags = "허리, 무릎, 의자, 좌식, 관절보호", url = "https://www.youtube.com/watch?v=H-QUykaDdXI" },
        new VideoItem { title = "레그프레스·레그익스텐션 무릎 통증 없이 근력 운동하는 법", tags = "하체, 체력, 어깨, 팔, 레그프레스, 레그익스텐션", url = "https://www.youtube.com/watch?v=bxZBz63MYI8" },
        new VideoItem { title = "무릎을 지키면서 허벅지 키우는 레그 익스텐션 기초", tags = "무릎, 하체, 허벅지, 레그익스텐션", url = "https://www.youtube.com/watch?v=6Qn-prZpl-Q" },
        new VideoItem { title = "랫풀다운 머신 제대로 쓰는 법 (헬스기구 기초편)", tags = "등, 상체, 무릎보호, 랫풀다운", url = "https://www.youtube.com/watch?v=VCbhdTq3ha8" },
        new VideoItem { title = "시니어 의자 스트레칭 (허리·전신 마무리)", tags = "허리, 전신, 스트레칭, GX룸, 시니어", url = "https://www.youtube.com/watch?v=Vm8-ix8r09U" }
    };

    // [추가] 기구별 시범 영상 (Assets/StreamingAssets/RoutineVideos/{동작 id}.mp4). 키는 ExerciseStation.MachineLabel과 같다. 기구당 1개.
    // 2026-12-17 파일 이름을 동작 id로 바꿨다. chair_stand.mp4(의자 앉았다 일어나기)는 맞춤 코스 단계가 아니라 여기 없다.
    static readonly Dictionary<string, string> MachineClips = new()
    {
        { "레그 익스텐션", "leg_ext" },
        { "암컬 머신", "arm_curl" },
        { "체스트프레스", "chest" },
        { "힙 어덕션", "adduct" },
        { "랫풀다운", "lat" },
        { "라잉 레그컬", "leg_curl" },
        { "파워 레그프레스", "leg_press" },
        { "V-스쿼트", "v_squat" },
        { "벤치프레스", "bench_press" },
        { "천국의 계단", "stair_climber" },
        { "풀업바", "pullup" },
    };

    // 코스 단계 이름 → 시범 영상 id (없으면 null, GX룸 등)
    public static string ClipFor(string step) => MachineClips.TryGetValue(ExerciseStation.MachineLabel(step), out var clip) ? clip : null;

    // 리모컨 '루틴 영상보기' = 큰 화면 결과 창 '루틴 영상보기'와 같은 웹 팝업
    public static void OpenRoutineVideoFromRemote() { if (instance != null) instance.OpenRoutineVideo(); }

    // 리모컨이 웹 팝업 버튼을 대신 누른다: prev, replay, next, close
    public static void VideoModalCommand(string cmd)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        YouTubeModalCommand(cmd);
#else
        Debug.Log($"[온보딩] 영상 팝업 명령(에디터에는 팝업 없음): {cmd}");
#endif
    }

    // 결과 창 루틴 글자와 같은 줄들 (리모컨 gym_result 부제)
    public static string RouteLines()
    {
        var lines = new List<string>();
        for (int i = 0; i < lastBuiltSteps.Count; i++)
            lines.Add($"{i + 1}단계 · {ExerciseStation.StepLabelWithMachine(lastBuiltSteps[i])}");
        return string.Join("\n", lines);
    }

    // [추가] 인스펙터에서 검수된 유튜브 영상 여러 개를 관리하기 위한 구조체
    [System.Serializable]
    public class VideoItem
    {
        public string title; // 영상 제목 (예: 허리 부담 없는 체스트프레스 시니어 가이드)
        public string tags;  // 관련 부위 키워드 (예: 허리, 체스트프레스)
        public string url;   // 유튜브 주소 (watch?v=... 또는 youtu.be/...)
    }

    bool searchingVideo; // [추가] 영상 검색 중 중복 클릭 방지
    string lastRouteText = ""; // [추가] 추천 코스 문자열 기억 (영상 검색 참고용)
    readonly List<string> routeSteps = new(); // [추가] 확정된 추천 코스 단계 목록
    int routeStepIndex; // [추가] 현재 진행 중인 추천 코스 단계 번호 (0부터)
    int coachTicket;    // [추가] 빠르게 단계를 넘길 때 이전 기구 AI 답변 무시용 티켓
    bool coachPending;  // 코칭 답변을 기다리는 중인지 (기다리다 닫으면 다시 열 때 새로 요청)
    string lastCoachSpeech = ""; // [추가] '다시 듣기' 버튼용 마지막 코칭 대사

#if UNITY_WEBGL && !UNITY_EDITOR
    // [추가] Assets/Plugins/WebGL/YouTubeModal.jslib 안의 인앱 유튜브 팝업 함수 연결
    [DllImport("__Internal")] static extern void OpenYouTubeModal(string url, string title);
    [DllImport("__Internal")] static extern void YouTubeModalCommand(string cmd);
#endif

    // 트레이너에게 질문할 때 같이 보낸다.
    public static string Summary { get; private set; } = "없음";
    public static bool IsFreeMode { get; private set; } = true; // [추가] 자유 탐색 여부

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSummary()
    {
        Summary = "없음";
        IsFreeMode = true;
    }

    readonly List<string> picked = new();
    readonly List<Button> activeButtons = new();
    bool done;
    bool frozeOnEnable; // [추가] OnEnable에서 플레이어를 잠갔는지 기억 (중복 Pop 방지)
    GameObject root;

    [SerializeField] Color OffColor = new Color(0.922f, 0.902f, 0.851f, 1f); // 미선택 베이직
    [SerializeField] Color OnColor = new Color(1f, 0.788f, 0.157f, 1f); // 선택 노랑

    // [추가] 팝업(OnBoardCanvas)이 켜질 때 Start()보다 먼저 실행되어 마우스 커서를 풀어줌
    void OnEnable()
    {
        if (door != null) return; // 예전 문 앞 트리거 모드에서는 실행하지 않음
        VoiceGuide.StopAll(); // [추가] 설문 화면이 다시 열리면 앞 화면에서 읽던 음성을 끊는다
        frozeOnEnable = true;
        PlayerFreeze.Push();                    // 플레이어 이동·카메라 회전 정지
        Cursor.lockState = CursorLockMode.None; // 마우스 잠금 해제 (버튼 클릭 가능)
        Cursor.visible = true;                  // 마우스 커서 보이기
    }

    // [추가] 팝업(OnBoardCanvas)이 꺼질 때 자동으로 1인칭 조작 모드로 복귀
    void OnDisable()
    {
        if (!frozeOnEnable) return;
        frozeOnEnable = false;
        PlayerFreeze.Pop(); // [수정] 플레이어 이동만 복구 (마우스는 잠그지 않고 계속 보이게 유지)
    }

    void Start()
    {
        instance = this;
        if (door != null) door.SetLocked(true); // 문 트리거 모드일 때만 문을 잠근다
    }

    // 에디터에서 만든 선택 버튼의 OnClick에 연결해서 토글한다.
    public void ToggleOptionButton(Button btn)
    {
        if (btn == null) return;
        var label = btn.GetComponentInChildren<Text>();
        if (label == null) return;

        string raw = label.text.StartsWith("✓ ") ? label.text.Substring(2) : label.text;
        // [추가] 지금 누른 버튼이 5번('불편한 곳 없음 / 자유 탐색')인지 판별
        bool isFreeBtn = raw.Contains("없음") || raw.Contains("자유");
        bool isOn;

        if (picked.Remove(raw))
        {
            // [추가] 이미 켜진 버튼을 다시 눌러 끌 때 activeButtons 목록에서도 제거
            activeButtons.Remove(btn);
            isOn = false;
        }
        else
        {
            // [추가] 5번(자유 탐색)과 1~4번(불편 부위)이 동시에 켜지지 않도록 서로 자동 해제
            if (isFreeBtn)
            {
                // 5번을 눌렀으면 기존에 켜져 있던 1~4번 버튼을 전부 끄고 목록 비우기
                foreach (var b in activeButtons) TurnOffButton(b);
                activeButtons.Clear();
                picked.Clear();
            }
            else
            {
                // 1~4번을 눌렀으면 켜져 있던 5번(없음/자유) 버튼만 찾아서 끄기 (삭제 시 뒤에서부터 순회)
                for (int i = activeButtons.Count - 1; i >= 0; i--)
                {
                    var b = activeButtons[i];
                    var l = b.GetComponentInChildren<Text>();
                    string t = l != null ? (l.text.StartsWith("✓ ") ? l.text.Substring(2) : l.text) : "";
                    if (t.Contains("없음") || t.Contains("자유"))
                    {
                        TurnOffButton(b);
                        activeButtons.RemoveAt(i);
                        picked.Remove(t);
                    }
                }
            }

            picked.Add(raw);
            ShowPickWarning(false);
            // [추가] 새로 켠 버튼을 activeButtons에 기억해 두기 (나중에 끌 때 사용)
            activeButtons.Add(btn);
            isOn = true;
        }

        if (btn.targetGraphic != null)
            btn.targetGraphic.color = isOn ? OnColor : OffColor;
        label.text = isOn ? ("✓ " + raw) : raw;

        // [수정] 아무것도 안 골랐거나 5번(자유 탐색)만 골랐을 때는 Summary를 "없음"으로 통일
        bool onlyFree = picked.Count == 0 || (picked.Count == 1 && isFreeBtn);
        IsFreeMode = onlyFree;
        Summary = onlyFree ? "없음" : string.Join(", ", picked);
        Debug.Log("[설문] 불편한 자세: " + Summary);
        SurveyChanged?.Invoke();
    }

    // [추가] '분석받기' 버튼 OnClick에 연결 — 5번(자유)이면 바로 시작, 1~4번이면 0초 맞춤 코스 카드 표시
    public void OnClickAnalyze()
    {
        if (activeButtons.Count == 0) { ShowPickWarning(true); SurveyChanged?.Invoke(); return; } // 하나는 꼭 골라야 넘어간다 ('불편한 곳 없음'도 선택)

        bool onlyFree = picked.Count == 1 && (picked[0].Contains("없음") || picked[0].Contains("자유"));
        IsFreeMode = onlyFree;
        Summary = onlyFree ? "없음" : string.Join(", ", picked);

        if (onlyFree || resultPopup == null)
        {
            StartFreeExplore();
            SurveyChanged?.Invoke();
            return;
        }

        // AI 호출 없이(대기 0초) 직접 설계한 안전 기구 루트 생성
        BuildRoute(out string title, out string route, out string tip);
        lastRouteText = route; // [추가] 나중에 영상 검색할 때 추천 기구 참고용으로 저장
        if (resultTitleText != null) resultTitleText.text = title;
        if (resultRouteText != null) resultRouteText.text = route;
        if (resultTipText != null) resultTipText.text = tip;

        if (surveyPopup != null) surveyPopup.SetActive(false);
        resultPopup.SetActive(true);
        SurveyChanged?.Invoke();
    }

    string hintDefault; Color hintColor; int hintSize; // 씬에서 정한 안내 줄 모양 (되돌리기용)

    void ShowPickWarning(bool on)
    {
        PickWarningOn = on;
        if (surveyHintText == null) return;
        if (hintDefault == null) { hintDefault = surveyHintText.text; hintColor = surveyHintText.color; hintSize = surveyHintText.fontSize; }
        surveyHintText.text = on ? "불편한 곳을 하나 골라 주세요" : hintDefault;
        surveyHintText.color = on ? new Color(0.725f, 0.11f, 0.11f) : hintColor;
        surveyHintText.fontSize = on ? 34 : hintSize;
    }

    // [추가] '추천 코스로 시작하기' 버튼 OnClick
    public void StartRecommendedRoute()
    {
        IsFreeMode = false;
        Debug.Log("[온보딩] 추천 코스 모드로 시작! 불편 부위: " + Summary);
        CloseOnboarding();

        // [추가] 추천 코스 HUD 켜기 + 1단계 기구 앞으로 바로 안내!
        if (routeSteps.Count == 0) BuildRoute(out _, out _, out _);
        routeStepIndex = 0;
        if (reopenSurveyBtn != null) reopenSurveyBtn.SetActive(false); // [추가] 추천 코스 시작 시 '맞춤 코스 선택' 버튼 숨김
        if (routeHud != null) routeHud.SetActive(true);
        if (progressPanel != null) progressPanel.SetActive(true); // [추가] 상단 진행도 바 표시
        RefreshRouteHud();

        // 1단계가 씬 이동(GX룸)이 아닌 헬스장 내 기구라면 바로 기구 앞으로 이동해 드림
        if (routeSteps.Count > 0 && !routeSteps[0].Contains("GX"))
            GoCurrentStep();

        CoachCurrentStep(); // [추가] 2D AI 아바타 등장 + Gemini 실시간 맞춤 코칭 + TTS 음성 재생!
    }

    // [추가] 아이패드 '맞춤 운동' 버튼용: 불편 부위(설문 문구)를 바로 받아 추천 코스를 시작한다. null이면 불편 없음.
    public static bool StartRouteFor(string pain)
    {
        if (instance == null) return false;
        instance.picked.Clear();
        if (!string.IsNullOrEmpty(pain)) instance.picked.Add(pain);
        Summary = string.IsNullOrEmpty(pain) ? "없음" : pain;
        instance.routeSteps.Clear();
        instance.StartRecommendedRoute();
        return true;
    }

    // 리모컨 '맞춤 코스 선택': 큰 화면 '맞춤 코스 선택' 버튼(Btn_ReopenSurvey)과 같이 2/2 설문 창을 연다.
    public static bool OpenSurveyFromRemote()
    {
        if (instance == null) return false;
        var s = instance;
        s.EndExerciseQuietly();
        if (s.reopenSurveyBtn != null) s.reopenSurveyBtn.SetActive(false);
        if (s.onboardCanvas != null) s.onboardCanvas.SetActive(true);
        s.ShowOnly(s.surveyPopup);
        return true;
    }

    // ── 리모컨 설문: 큰 화면 설문 창의 버튼을 그대로 눌러 같은 규칙(여러 개 선택, '불편한 곳 없음' 단독)을 쓴다 ──
    public static event System.Action SurveyChanged; // 부위 토글·분석받기 뒤 (큰 화면 마우스, 리모컨 둘 다)
    readonly List<Button> surveyButtons = new();

    // 설문 창에서 OnClick이 ToggleOptionButton인 버튼들 (씬 순서)
    List<Button> SurveyButtons()
    {
        if (surveyButtons.Count == 0 && surveyPopup != null)
            foreach (var b in surveyPopup.GetComponentsInChildren<Button>(true))
                if (b.onClick.GetPersistentEventCount() > 0 && b.onClick.GetPersistentMethodName(0) == nameof(ToggleOptionButton))
                    surveyButtons.Add(b);
        return surveyButtons;
    }

    static string RawLabel(Button b)
    {
        var l = b.GetComponentInChildren<Text>();
        string t = l != null ? l.text : "";
        return t.StartsWith("✓ ") ? t.Substring(2) : t;
    }

    // (버튼 문구, 켜짐) 목록
    public static List<(string label, bool on)> SurveyOptions()
    {
        var list = new List<(string, bool)>();
        if (instance == null) return list;
        foreach (var b in instance.SurveyButtons()) { string raw = RawLabel(b); list.Add((raw, instance.picked.Contains(raw))); }
        return list;
    }

    public static void ToggleSurveyFromRemote(int index)
    {
        if (instance == null) return;
        var btns = instance.SurveyButtons();
        if (index >= 0 && index < btns.Count) instance.ToggleOptionButton(btns[index]);
    }

    public static void AnalyzeFromRemote() { if (instance != null) instance.OnClickAnalyze(); }

    public static bool SurveyShown => instance != null && instance.surveyPopup != null && instance.surveyPopup.activeInHierarchy;
    public static bool ResultShown => instance != null && instance.resultPopup != null && instance.resultPopup.activeInHierarchy;
    public static bool PickWarningOn { get; private set; }
    public static string ResultTitle => instance != null && instance.resultTitleText != null ? instance.resultTitleText.text : "";

    // 결과 창의 '추천 코스로 시작하기'를 리모컨에서 누른 것과 같다
    public static bool StartRouteFromRemote()
    {
        if (instance == null || instance.routeSteps.Count == 0) return false;
        instance.StartRecommendedRoute();
        return true;
    }

    // 온보딩 창 안에서 Welcome·설문·결과 중 하나만 켠다 (Btn_ReopenSurvey의 OnClick과 같은 순서)
    void ShowOnly(GameObject popup)
    {
        var welcome = onboardCanvas != null ? onboardCanvas.transform.Find("WelcomePopup") : null;
        if (welcome != null) welcome.gameObject.SetActive(false);
        if (surveyPopup != null) surveyPopup.SetActive(popup == surveyPopup);
        if (resultPopup != null) resultPopup.SetActive(popup == resultPopup);
    }

    // [추가] 아이패드가 현재 코스 단계를 보여주기 위한 읽기 전용 값
    public static bool HasRoute => instance != null && instance.routeSteps.Count > 0;
    public static int StepNumber => instance == null ? 0 : instance.routeStepIndex + 1;
    public static int StepTotal => instance == null ? 0 : instance.routeSteps.Count;
    public static string StepName => HasRoute && instance.routeStepIndex < instance.routeSteps.Count ? instance.routeSteps[instance.routeStepIndex] : "";
    public static void RouteNext() { if (instance != null) instance.NextStep(); }
    public static void RoutePrev() { if (instance != null) instance.PrevStep(); }
    public static void RouteGo() { if (instance != null) instance.GoCurrentStep(); }
    public static void RouteEnd() { if (instance != null) instance.CloseRouteHud(); }

    // [추가] '자유 탐색' 버튼 OnClick
    public void StartFreeExplore()
    {
        IsFreeMode = true;
        if (routeHud != null) routeHud.SetActive(false); // [추가] 자유 탐색 시 추천 코스 카드 숨김
        if (progressPanel != null) progressPanel.SetActive(false); // [추가] 자유 탐색 시 진행도 바 숨김
        if (coachBar != null) coachBar.SetActive(false); // [추가] 자유 탐색 시 코칭 바 숨김
        if (openCoachBtn != null) openCoachBtn.SetActive(false);
        if (reopenSurveyBtn != null) reopenSurveyBtn.SetActive(true); // [추가] 5번(자유 운동)으로 바로 진입해도 왼쪽 위 '맞춤 코스 선택' 버튼 표시
        trainerVoice?.Stop();
        Debug.Log("[온보딩] 자유 탐색 모드로 시작!");
        CloseOnboarding();
    }

    // [추가] 추천 코스 HUD '기구 앞으로 이동 →' 버튼 On Click()
    // 씬에 배치된 모든 ExerciseStation(11종)을 이름으로 자동 탐색해 기구 앞 안전 위치로 이동
    public void GoCurrentStep()
    {
        if (routeSteps.Count == 0 || routeStepIndex >= routeSteps.Count) return;
        string step = routeSteps[routeStepIndex];

        if (ExerciseStation.InUse) ExerciseStation.ActiveStation.StopFromRemote(); // 운동 중에 '이동'을 누르면 운동을 끝내고 옮긴다

        if (step.Contains("GX"))
        {
            VoiceGuide.StopAll(); // [추가] 씬을 옮겨도 브라우저 음성은 계속 나오므로 먼저 끊는다
            SceneManager.LoadScene("GXStudio");
            return;
        }

        if (playerTransform == null)
        {
            var p = GameObject.FindGameObjectWithTag(playerTag);
            if (p != null) playerTransform = p.transform;
        }
        if (playerTransform == null) return;

        Transform target = null;
        if (step.Contains("체스트")) target = pointChestPress;
        else if (step.Contains("익스텐션")) target = pointLegExtension;
        else if (step.Contains("랫풀")) target = pointLatPulldown;
        else if (step.Contains("레그프레스")) target = pointLegPress;

        // [추가] 신규 5종 포함 모든 기구는 씬의 ExerciseStation을 자동 탐색해 앞쪽 2.2m 위치로 안내
        Vector3 destPos;
        float destYaw;
        if (target != null)
        {
            destPos = target.position;
            destYaw = target.eulerAngles.y;
        }
        else if (TryFindMachineFront(step, out destPos, out destYaw))
        {
            // 자동 탐색 성공
        }
        else return;

        // CharacterController 충돌 방지를 위해 잠시 끄고 이동 후 다시 켠다
        var cc = playerTransform.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        playerTransform.position = new Vector3(destPos.x, playerTransform.position.y, destPos.z);
        playerTransform.rotation = Quaternion.Euler(0f, destYaw, 0f);
        if (cc != null) cc.enabled = true;
    }

    // [추가] 추천 단계 이름으로 씬 안의 해당 ExerciseStation을 찾아 기구가 잘 보이는 좌표와 바라볼 각도를 계산
    bool TryFindMachineFront(string step, out Vector3 pos, out float yaw)
    {
        pos = Vector3.zero;
        yaw = 0f;
        var stations = FindObjectsByType<ExerciseStation>();
        string[] keywords = { "어덕션", "레그컬", "벤치프레스", "계단", "스텝밀", "스쿼트", "암컬", "풀업", "레그프레스", "체스트", "익스텐션", "랫풀" };
        string matchedKey = null;
        foreach (var k in keywords)
            if (step.Contains(k)) { matchedKey = k; break; }
        if (string.IsNullOrEmpty(matchedKey)) return false;

        foreach (var st in stations)
        {
            if (st == null || !st.enabled) continue;
            string goName = st.gameObject.name;
            // ExerciseStation의 machineName 또는 GameObject 이름으로 매칭
            bool hit = st.MachineDisplayName.Contains(matchedKey)
                || (matchedKey == "어덕션" && goName.Contains("HipAdduction"))
                || (matchedKey == "레그컬" && goName.Contains("LyingLegCurl"))
                || (matchedKey == "벤치프레스" && goName.Contains("BenchPress"))
                || ((matchedKey == "계단" || matchedKey == "스텝밀") && goName.Contains("StairClimber"))
                || (matchedKey == "스쿼트" && goName.Contains("VSquat"))
                || (matchedKey == "암컬" && goName.Contains("ArmCurl"))
                || (matchedKey == "풀업" && goName.Contains("PullUp"))
                || (matchedKey == "레그프레스" && goName.Contains("PowerLegPress"));
            if (!hit) continue;

            st.GetViewpoint(out pos, out yaw);
            return true;
        }
        return false;
    }

    // [추가] 추천 코스 HUD '다음 단계 >' 버튼 On Click()
    public void NextStep()
    {
        if (routeSteps.Count == 0) return;
        if (routeStepIndex + 1 < routeSteps.Count)
        {
            routeStepIndex++;
            RefreshRouteHud();
            if (!routeSteps[routeStepIndex].Contains("GX") && !ExerciseStation.InUse) // 운동 중에는 자리를 옮기지 않고 안내만 바꾼다
                GoCurrentStep();
            CoachCurrentStep(); // [추가] 다음 기구 맞춤 AI 코칭 + TTS 재생
        }
        else
        {
            if (routeStepText != null) routeStepText.text = "추천 코스 완료!";
            if (routeMachineText != null) routeMachineText.text = "오늘 코스를 모두 둘러보셨어요";
            if (routeMoveBtnText != null) routeMoveBtnText.text = "다시 이동";
            if (progressSlider != null) progressSlider.value = 1f; // [추가] 진행도 100%
            if (progressText != null) progressText.text = $"추천 코스 완료! ({routeSteps.Count} / {routeSteps.Count} · 100%)";
            PlayCoachMessage("추천 코스를 모두 둘러보셨어요! 정말 수고 많으셨습니다. 오른쪽 위 요약 버튼으로 오늘의 리포트도 확인해 보세요.");
        }
    }

    // [추가] 추천 코스 HUD '< 이전 단계' 버튼 On Click()
    public void PrevStep()
    {
        if (routeSteps.Count == 0 || routeStepIndex <= 0) return; // 1단계일 땐 더 뒤로 안 감
        routeStepIndex--;
        RefreshRouteHud();
        if (!routeSteps[routeStepIndex].Contains("GX") && !ExerciseStation.InUse)
            GoCurrentStep();
        CoachCurrentStep(); // [추가] 이전 기구 맞춤 AI 코칭 + TTS 재생
    }

    // [추가] 추천 코스 HUD '✕' 닫기 버튼 On Click()
    public void CloseRouteHud()
    {
        if (routeHud != null) routeHud.SetActive(false);
        if (progressPanel != null) progressPanel.SetActive(false); // [추가] 상단 진행도 바도 함께 닫기
        if (reopenSurveyBtn != null) reopenSurveyBtn.SetActive(true); // [추가] 코칭 종료 시 '맞춤 코스 선택' 버튼 복구
        CloseCoachBar();
        if (openCoachBtn != null) openCoachBtn.SetActive(false);
    }

    // [추가] 2D 아바타 말풍선 '🔊 다시 듣기' 버튼 On Click()
    public void ReplayCoachVoice()
    {
        if (trainerVoice == null) trainerVoice = FindAnyObjectByType<TrainerVoice>();
        if (!string.IsNullOrEmpty(lastCoachSpeech))
            trainerVoice?.Say(lastCoachSpeech);
    }

    // [추가] 2D 아바타 말풍선 '✕' 닫기 버튼 On Click()
    public void CloseCoachBar()
    {
        coachTicket++;
        trainerVoice?.Stop();
        if (coachBar != null) coachBar.SetActive(false);
        if (openCoachBtn != null) openCoachBtn.SetActive(true);
    }

    // '맞춤 코스 선택' 버튼 On Click(): 하던 운동을 조용히 끝내고 설문을 연다 (운동이 뒤에서 계속 돌며 말하지 않게)
    public void EndExerciseQuietly() { if (ExerciseStation.InUse) ExerciseStation.ActiveStation.StopQuietly(); }

    // [추가] '대화창 보기' 버튼 On Click() — 닫았던 말풍선을 마지막 코칭 그대로 다시 연다
    public void OpenCoachBar()
    {
        if (coachPending) { CoachCurrentStep(); return; }
        if (coachBar != null) coachBar.SetActive(true);
        if (openCoachBtn != null) openCoachBtn.SetActive(false);
        ReplayCoachVoice(); // 닫을 때 멈춘 코칭 음성을 다시 읽어 준다
    }

    // [추가] 현재 기구 + 어르신 불편 부위에 맞춰 Gemini AI가 실시간 코칭 문장을 만들고 TTS로 읽어줌
    void CoachCurrentStep()
    {
        if (routeSteps.Count == 0 || routeStepIndex >= routeSteps.Count) return;
        string step = routeSteps[routeStepIndex];

        if (geminiClient == null) geminiClient = FindAnyObjectByType<GeminiClient>();
        if (trainerVoice == null) trainerVoice = FindAnyObjectByType<TrainerVoice>();

        trainerVoice?.Stop();
        if (coachBar != null)
        {
            // 껐다가 켜면 Fade-In 애니메이션이 매 단계마다 부드럽게 다시 재생됨
            coachBar.SetActive(false);
            coachBar.SetActive(true);
        }

        if (openCoachBtn != null) openCoachBtn.SetActive(false);

        int myTicket = ++coachTicket;
        coachPending = true;
        if (coachText != null)
            coachText.text = $"{ExerciseStation.FriendlyMachineName(step)} 코칭을 준비하고 있어요...";

        if (geminiClient == null)
        {
            PlayCoachMessage(GetFallbackCoaching(step));
            return;
        }

        string prompt =
            $"[어르신 불편 부위: {Summary}]\n" +
            $"어르신이 추천 코스 중 '{step}' 앞으로 이동했다. " +
            "이 운동이 어디에 좋은지, 불편한 부위에 무리가 가지 않도록 어떤 자세로 천천히 하면 좋은지 " +
            "따뜻하고 쉬운 한국어 두 문장으로 코칭해 줘. 한국어로만 쓰고, 영어나 다른 언어 단어·괄호·특수기호는 절대 쓰지 마.";

        int stopMark = MiriSquat.Speech.StopCount; // 답이 오기 전에 화면을 나가면(VoiceGuide.StopAll) 읽지 않는다
        geminiClient.AskKorean(prompt, reply =>
        {
            if (myTicket != coachTicket || stopMark != MiriSquat.Speech.StopCount) return; // 이미 다른 단계·화면으로 넘어갔으면 무시
            string speech = (string.IsNullOrEmpty(reply) || reply.StartsWith("[오류]"))
                ? GetFallbackCoaching(step)
                : TrainerVoice.Clean(reply);
            if (speech.Length == 0) speech = GetFallbackCoaching(step);
            PlayCoachMessage(speech);
        });
    }

    void PlayCoachMessage(string speech)
    {
        lastCoachSpeech = speech;
        coachPending = false;
        if (openCoachBtn != null) openCoachBtn.SetActive(false);
        if (coachBar != null && !coachBar.activeSelf) coachBar.SetActive(true);
        if (coachText != null) coachText.text = speech;
        if (trainerVoice == null) trainerVoice = FindAnyObjectByType<TrainerVoice>();
        trainerVoice?.Say(speech);
    }

    string GetFallbackCoaching(string step)
    {
        string caution = Summary == "없음" ? "무리하지 마시고" : $"{Summary}에 무리가 가지 않도록";
        if (step.Contains("체스트"))
            return $"여기는 가슴과 팔 힘을 기르는 앉아서 가슴 밀기 운동이에요. {caution} 등받이에 등을 편하게 붙이고 천천히 밀어 보세요.";
        if (step.Contains("벤치프레스"))
            return $"여기는 가슴과 상체 힘을 탄탄하게 키우는 누워서 가슴 밀기 운동이에요. {caution} 등을 벤치에 안정적으로 붙이고 천천히 밀어 올려 보세요.";
        if (step.Contains("익스텐션"))
            return $"여기는 허벅지 앞쪽을 튼튼하게 하는 앉아서 무릎 펴기 운동이에요. {caution} 가벼운 무게로 다리를 천천히 펴 보세요.";
        if (step.Contains("레그컬"))
            return $"여기는 허벅지 뒤쪽을 길러 무릎을 보호해 주는 엎드려 무릎 굽히기 운동이에요. {caution} 엎드린 자세에서 발목을 천천히 접어 올려 보세요.";
        if (step.Contains("어덕션"))
            return $"여기는 허벅지 안쪽과 걸음 균형을 잡아 주는 허벅지 안쪽 모으기 운동이에요. {caution} 의자에 편히 앉아 양 무릎을 부드럽게 모아 보세요.";
        if (step.Contains("레그프레스"))
            return $"여기는 허벅지와 엉덩이 힘을 함께 기르는 앉아서 다리 밀기 운동이에요. {caution} 등받이에 허리를 꼭 붙이고 발판을 천천히 밀어 보세요.";
        if (step.Contains("스쿼트"))
            return $"여기는 등받이가 허리를 받쳐 주면서 하체를 튼튼하게 하는 앉았다 일어나기 기구예요. {caution} 어깨 패드에 기대어 천천히 앉았다 일어나 보세요.";
        if (step.Contains("계단") || step.Contains("스텝밀"))
            return $"여기는 걷기 체력과 다리 힘을 함께 키우는 계단 오르기 운동이에요. {caution} 손잡이를 가볍게 잡고 일정한 속도로 한 걸음씩 올라가 보세요.";
        if (step.Contains("랫풀"))
            return $"여기는 굽은 등을 펴고 등 힘을 길러 주는 위에서 당기기 운동이에요. {caution} 가슴을 펴고 바를 천천히 내려 보세요.";
        if (step.Contains("암컬"))
            return $"여기는 장바구니나 물건 들기를 편하게 해 주는 팔 굽히기 운동이에요. {caution} 팔꿈치를 패드에 붙이고 천천히 올려 보세요.";
        if (step.Contains("풀업"))
            return $"여기는 등과 팔 전체 힘을 기르는 매달려 당기기 운동이에요. {caution} 손잡이를 단단히 잡고 무리 없는 범위로 천천히 당겨 보세요.";
        if (step.Contains("GX"))
            return $"여기는 가볍게 몸을 푸는 스트레칭 방이에요. {caution} 위 이동 버튼을 눌러 편하게 따라 해 보세요.";
        return $"{ExerciseStation.FriendlyMachineName(step)} 기구 앞이에요. {caution} 가볍게 천천히 움직여 보시고 아프면 바로 멈추세요.";
    }

    void RefreshRouteHud()
    {
        if (routeSteps.Count == 0 || routeStepIndex >= routeSteps.Count) return;
        string step = routeSteps[routeStepIndex];
        int current = routeStepIndex + 1;
        int total = routeSteps.Count;
        int remaining = total - current;
        float ratio = (float)current / total;
        int pct = Mathf.RoundToInt(ratio * 100f);

        if (routeStepText != null) routeStepText.text = $"추천 운동 · {current} / {total}";
        if (routeMachineText != null) routeMachineText.text = ExerciseStation.FriendlyMachineName(step);
        if (routeMoveBtnText != null)
            routeMoveBtnText.text = step.Contains("GX") ? "스트레칭 방으로 이동 →" : "기구 앞으로 이동 →";

        // [추가] 상단 진행도 슬라이더 & 남은 개수 문구 자동 갱신
        if (progressSlider != null) progressSlider.value = ratio;
        if (progressText != null)
            progressText.text = remaining > 0
                ? $"{current} / {total} 단계 ({pct}%) · {remaining}개 남았어요"
                : $"{current} / {total} 단계 (100%) · 마지막 단계예요!";
    }

    // [추가] 추천 코스 순서대로 기구 시범 영상을 "단계 문구<탭>주소" 줄로 만든다. GX룸처럼 영상이 없는 단계는 건너뛴다.
    string BuildCoursePlaylist()
    {
        var lines = new List<string>();
        for (int i = 0; i < routeSteps.Count; i++)
            if (MachineClips.TryGetValue(ExerciseStation.MachineLabel(routeSteps[i]), out var clip))
                lines.Add($"{i + 1}단계 · {ExerciseStation.StepLabelWithMachine(routeSteps[i])}\t{Application.streamingAssetsPath}/RoutineVideos/{clip}.mp4");
        return string.Join("\n", lines);
    }

    // [수정] '루틴 영상보기' 버튼 OnClick — 추천 코스의 기구 시범 영상을 이어서 재생, 없으면 유튜브 하이브리드 (방식 2 검수 풀 + 방식 1 Gemini 실시간 검색)
    public void OpenRoutineVideo()
    {
        if (searchingVideo) return; // 검색 중 중복 클릭 방지

        string playlist = BuildCoursePlaylist();
        if (playlist.Length > 0)
        {
            LaunchVideoPopup(playlist, "맞춤 코스 시범 영상");
            return;
        }

        // 씬에 있는 GeminiClient 자동 연결 (인스펙터에 안 넣었어도 작동!)
        if (geminiClient == null)
            geminiClient = FindAnyObjectByType<GeminiClient>();

        // 1) 실시간 구글 검색 옵션이 켜져 있으면 먼저 시도 (유료 API 키용), 실패 시 자동으로 2번 검수 풀로 폴백
        if (useLiveGoogleSearch && geminiClient != null)
        {
            searchingVideo = true;
            if (resultTipText != null)
                resultTipText.text = "AI가 몸 상태에 딱 맞는 시범 영상을 찾고 있어요... 잠시만 기다려 주세요!";

            geminiClient.SearchYouTubeVideo(Summary, lastRouteText, (foundUrl, reason) =>
            {
                searchingVideo = false;
                if (!string.IsNullOrEmpty(foundUrl))
                {
                    if (resultTipText != null && !string.IsNullOrEmpty(reason))
                        resultTipText.text = reason;
                    LaunchVideoPopup(foundUrl, GetFallbackVideoTitle());
                }
                else
                {
                    // 무료 키 429 또는 검색 실패 시 -> 즉시 방식 2(검수 풀 + Gemini 선별)로 매끄럽게 전환!
                    PickFromCuratedPoolWithGemini();
                }
            });
            return;
        }

        // 2) 방식 2 (무료 API 키 100% 작동!): 검수된 안전 영상 목록 중 Gemini 4가 몸 상태에 가장 맞는 영상 1개 선별 + 추천 이유 생성
        if (geminiClient != null)
        {
            PickFromCuratedPoolWithGemini();
            return;
        }

        // 3) GeminiClient가 없거나 오프라인일 때는 바로 부위별 기본 영상 열기
        LaunchVideoPopup(GetFallbackVideoUrl(), GetFallbackVideoTitle());
    }

    // [추가] 방식 2: 검수된 안전 영상 목록 중에서 Gemini가 어르신 몸 상태 조합에 가장 맞는 1개를 골라줌 (재생 실패 0%!)
    void PickFromCuratedPoolWithGemini()
    {
        // 인스펙터에 직접 넣은 영상이 있으면 우선 사용, 비어 있으면 내장된 검수 영상 5종 사용!
        VideoItem[] pool = (curatedVideos != null && curatedVideos.Length > 0) ? curatedVideos : DefaultCuratedVideos;

        searchingVideo = true;
        if (resultTipText != null)
            resultTipText.text = "AI가 검수된 안전 영상 중 가장 알맞은 영상을 고르고 있어요...";

        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"어르신이 고른 불편 부위: {Summary}");
        sb.AppendLine($"추천 코스: {lastRouteText.Replace("\n", ", ")}");
        sb.AppendLine("아래 검수된 시니어 운동 영상 목록 중 가장 안전한 1개를 골라 첫 줄에는 번호만(예: 1), 둘째 줄에는 어르신께 추천하는 이유를 공백 포함 35자 이내의 짧은 한 문장으로만 답해줘.");
        for (int i = 0; i < pool.Length; i++)
            sb.AppendLine($"{i + 1}. {pool[i].title} (태그: {pool[i].tags})");

        geminiClient.Ask(sb.ToString(), reply =>
        {
            searchingVideo = false;
            int idx = 0;
            string reason = "";

            if (!string.IsNullOrEmpty(reply) && !reply.StartsWith("[오류]"))
            {
                var lines = reply.Trim().Split(new[] { '\r', '\n' }, System.StringSplitOptions.RemoveEmptyEntries);
                var digits = System.Text.RegularExpressions.Regex.Match(lines[0], @"\d+");
                if (digits.Success && int.TryParse(digits.Value, out int pickedNum))
                    idx = Mathf.Clamp(pickedNum - 1, 0, pool.Length - 1);
                if (lines.Length > 1) reason = lines[1].Trim();
            }

            var chosen = pool[idx];
            if (resultTipText != null && !string.IsNullOrEmpty(reason))
                resultTipText.text = reason;

            string url = !string.IsNullOrEmpty(chosen.url) ? chosen.url : GetFallbackVideoUrl();
            string title = !string.IsNullOrEmpty(chosen.title) ? chosen.title : GetFallbackVideoTitle();
            LaunchVideoPopup(url, title);
        });
    }

    // [추가] 부위별 기본 안전 폴백 URL 선택
    string GetFallbackVideoUrl()
    {
        if (Summary.Contains("허리") && !string.IsNullOrEmpty(backVideoUrl)) return backVideoUrl;
        if ((Summary.Contains("어깨") || Summary.Contains("팔")) && !string.IsNullOrEmpty(shoulderVideoUrl)) return shoulderVideoUrl;
        if (Summary.Contains("무릎") && !string.IsNullOrEmpty(kneeVideoUrl)) return kneeVideoUrl;
        if ((Summary.Contains("하체") || Summary.Contains("서 있기")) && !string.IsNullOrEmpty(legsVideoUrl)) return legsVideoUrl;
        return defaultVideoUrl;
    }

    // [추가] 팝업 상단 제목 선택
    string GetFallbackVideoTitle()
    {
        if (Summary.Contains("허리")) return "허리 맞춤 안전 루틴 영상";
        if (Summary.Contains("어깨") || Summary.Contains("팔")) return "어깨·팔 맞춤 안전 루틴 영상";
        if (Summary.Contains("무릎")) return "무릎 맞춤 안전 루틴 영상";
        if (Summary.Contains("하체") || Summary.Contains("서 있기")) return "하체·체력 맞춤 안전 루틴 영상";
        return "맞춤 루틴 시범 영상";
    }

    // [추가] 실제 영상 팝업 실행 (WebGL = 인앱 YouTubeModal 팝업, 에디터 = 브라우저 열기)
    void LaunchVideoPopup(string url, string modalTitle)
    {
        if (string.IsNullOrEmpty(url)) return;
        Debug.Log($"[온보딩] 루틴 영상 열기: {modalTitle} ({url})");
#if UNITY_WEBGL && !UNITY_EDITOR
        OpenYouTubeModal(url, modalTitle);
#else
        // 에디터에는 팝업이 없어서 이어 재생 목록이면 첫 영상만 기본 플레이어로 연다
        int tab = url.IndexOf('\t');
        Application.OpenURL(tab < 0 ? url : new System.Uri(url.Substring(tab + 1).Split('\n')[0]).AbsoluteUri);
#endif
    }

    void CloseOnboarding()
    {
        if (onboardCanvas != null) onboardCanvas.SetActive(false);
        else gameObject.SetActive(false);
    }

    // [추가] SummaryCard 등에서 현재 추천된 맞춤 코스를 그대로 참조할 수 있도록 공개
    public static IReadOnlyList<string> CurrentRouteSteps => lastBuiltSteps;
    // [추가] 맞춤 코칭(추천 코스 HUD 또는 AI 트레이너 말풍선)이 켜져 있는지 여부 -> ExerciseStation 기구 설명 카드 자동 숨김용
    public static bool IsCoachingActive => instance != null &&
        ((instance.routeHud != null && instance.routeHud.activeSelf) ||
         (instance.coachBar != null && instance.coachBar.activeSelf));
    public static bool IsRouteHudOn => instance != null && instance.routeHud != null && instance.routeHud.activeInHierarchy;
    static DoorSurvey instance;
    static readonly List<string> lastBuiltSteps = new();
    static int healthyThemeIndex = 0; // [추가] 불편 부위 없을 때 매번 다른 테마 코스를 순환 추천

    // [수정] 신규 5종 포함 헬스장 전체 11종 기구 + GX룸을 활용한 다양한 부위별 맞춤 코스 생성
    void BuildRoute(out string title, out string route, out string tip)
    {
        bool avoidBack     = Summary.Contains("허리");
        bool avoidShoulder = Summary.Contains("어깨") || Summary.Contains("팔");
        bool avoidKnee     = Summary.Contains("무릎");
        bool weakLegs      = Summary.Contains("하체") || Summary.Contains("서 있기");

        int count = (avoidBack ? 1 : 0) + (avoidShoulder ? 1 : 0) + (avoidKnee ? 1 : 0) + (weakLegs ? 1 : 0);

        routeSteps.Clear();
        lastBuiltSteps.Clear();

        var steps = new List<string>();

        // 1) 3~4개 부위 동시 불편 -> 전신 부담 최소화, 가벼운 좌식·스트레칭 우선
        if (count >= 3)
        {
            steps.Add("GX룸 의자 스트레칭");
            steps.Add("힙 어덕션 (가벼운 빈 동작)");
            steps.Add("체스트프레스 (가벼운 빈 동작)");
            title = "오늘은 무리 없이 가볍게 시작해요!";
            tip   = "여러 부위가 동시에 불편하시니 무리한 기구 대신 앉아서 하는 가벼운 동작과 스트레칭 위주로 시작해요.";
        }
        // 2) 허리 + 무릎 동시 불편 -> 등받이 밀착 상체 전용 코스
        else if (avoidBack && avoidKnee)
        {
            steps.Add("체스트프레스 (등받이 밀착)");
            steps.Add("암컬 머신 (좌식)");
            steps.Add("랫풀다운 (가볍게)");
            steps.Add("GX룸 의자 스트레칭");
            title = "허리·무릎 부담 없는 좌식 상체 코스예요!";
            tip   = "허리와 무릎을 보호하기 위해 의자에 편히 기대어 할 수 있는 상체 기구로만 구성했어요.";
        }
        // 3) 허리 + 어깨 동시 불편 -> 좌식/와식 하체 중심 코스
        else if (avoidBack && avoidShoulder)
        {
            steps.Add("힙 어덕션 (좌식)");
            steps.Add("레그 익스텐션 (가볍게)");
            steps.Add("라잉 레그컬 (가볍게)");
            steps.Add("GX룸 스트레칭");
            title = "허리·어깨를 지키는 하체 집중 코스예요!";
            tip   = "팔을 들거나 허리를 숙이지 않고도 다리 힘을 기를 수 있는 안전한 기구만 모았어요.";
        }
        // 4) 어깨 + 무릎 동시 불편 -> 골반 안정 + 가벼운 팔/스트레칭
        else if (avoidShoulder && (avoidKnee || weakLegs))
        {
            steps.Add("힙 어덕션 (가볍게)");
            steps.Add("암컬 머신 (가벼운 무게)");
            steps.Add("GX룸 의자 스트레칭");
            title = "관절 부담을 줄인 부드러운 회복 코스예요!";
            tip   = "어깨와 무릎에 무리가 가지 않는 좁은 가동 범위의 안전한 기구와 스트레칭으로 구성했어요.";
        }
        // 5) 허리만 불편 -> 등받이 지지 좌식 전신 균형 코스 (서서 하는 스쿼트·스텝밀 제외)
        else if (avoidBack)
        {
            steps.Add("체스트프레스 (등받이 밀착)");
            steps.Add("힙 어덕션");
            steps.Add("레그 익스텐션 (가볍게)");
            steps.Add("암컬 머신");
            title = "허리를 편안하게 지키는 좌식 균형 코스예요!";
            tip   = "등받이에 허리를 안정적으로 기댄 채 상·하체를 골고루 단련하는 허리 안전 코스예요.";
        }
        // 6) 어깨·팔만 불편 -> 하체·유산소 집중 코스 (벤치프레스·랫풀다운·풀업바 제외)
        else if (avoidShoulder)
        {
            steps.Add("힙 어덕션");
            steps.Add("라잉 레그컬");
            steps.Add("파워 레그프레스");
            steps.Add("천국의 계단 (스텝밀)");
            title = "어깨 부담 없는 탄탄한 하체·활력 코스예요!";
            tip   = "팔을 높이 들지 않고 하체 근력과 심폐 체력을 집중적으로 기를 수 있게 구성했어요.";
        }
        // 7) 무릎만 불편 -> 상체 근력 + 골반 내전근 안정화 코스 (스쿼트·레그프레스·스텝밀 제외)
        else if (avoidKnee)
        {
            steps.Add("플레이트 로디드 벤치프레스");
            steps.Add("랫풀다운");
            steps.Add("암컬 머신");
            steps.Add("힙 어덕션 (가볍게)");
            title = "무릎을 지키는 상체·골반 안정 코스예요!";
            tip   = "무릎을 깊게 굽히는 동작은 빼고 상체 근력과 허벅지 안쪽 안정화 운동으로 채웠어요.";
        }
        // 8) 하체 힘 부족 / 오래 서 있기 힘듦 -> 좌식·와식 하체 집중 강화 코스
        else if (weakLegs)
        {
            steps.Add("파워 레그프레스");
            steps.Add("라잉 레그컬");
            steps.Add("힙 어덕션");
            steps.Add("레그 익스텐션 (가볍게)");
            title = "앉아서·누워서 다리 힘을 키우는 하체 코스예요!";
            tip   = "오래 서 있지 않아도 허벅지 앞·뒤·안쪽과 엉덩이 근육을 골고루 키울 수 있어요.";
        }
        // 9) 불편 부위 없음 -> 3가지 테마 코스를 번갈아 추천해 매번 새로운 전신 루틴 제공!
        else
        {
            int theme = (healthyThemeIndex++) % 3;
            if (theme == 0)
            {
                steps.Add("천국의 계단 (스텝밀)");
                steps.Add("플레이트 로디드 벤치프레스");
                steps.Add("V-스쿼트");
                steps.Add("랫풀다운");
                title = "활력 전신 근력 · 유산소 코스예요!";
                tip   = "유산소로 몸을 데운 뒤 가슴·하체·등 대근육을 골고루 단련하는 올라운드 추천 코스예요.";
            }
            else if (theme == 1)
            {
                steps.Add("파워 레그프레스");
                steps.Add("라잉 레그컬");
                steps.Add("체스트프레스");
                steps.Add("암컬 머신");
                title = "상·하체 탄탄 집중 근력 코스예요!";
                tip   = "허벅지 앞뒤를 균형 있게 키우고 가슴과 팔 근육까지 깔끔하게 마무리하는 코스예요.";
            }
            else
            {
                steps.Add("V-스쿼트");
                steps.Add("힙 어덕션");
                steps.Add("풀업바");
                steps.Add("GX룸 스트레칭");
                title = "코어·하체·등 밸런스 강화 코스예요!";
                tip   = "하체와 골반 안정, 등 상부 근력을 키운 뒤 GX룸 스트레칭으로 시원하게 마무리해요.";
            }
        }

        routeSteps.AddRange(steps);
        lastBuiltSteps.AddRange(steps);

        var lines = new List<string>();
        for (int i = 0; i < steps.Count; i++)
            lines.Add($"{i + 1}단계 · {ExerciseStation.StepLabelWithMachine(steps[i])}"); // [수정] 쉬운 이름 + (실제 기구 이름)
        route = string.Join("\n", lines);
        FitRouteText(steps.Count); // [추가] 4단계 코스도 잘리지 않게 상자·글자 크기 맞춤
    }

    // [추가] 결과 카드의 단계 상자(RouteBox)와 글자(ResultRouteText)를 단계 수에 맞춘다.
    // 기존 상자(500x180)는 3줄까지만 보여서 4단계 코스의 마지막 줄이 잘렸고, 기구 이름까지 붙이면 폭도 모자란다.
    // 상자는 routeBoxMinSize보다 작을 때만 키우고(0,0이면 건드리지 않음), 글자는 상자 안에 들어가도록 자동으로 줄인다.
    void FitRouteText(int lineCount)
    {
        if (resultRouteText == null) return;
        var t = resultRouteText;
        if (routeBaseFontSize < 0) { routeBaseFontSize = t.fontSize; routeBaseLineSpacing = t.lineSpacing; }

        var box = t.rectTransform.parent as RectTransform;
        if (box != null && routeBoxMinSize != Vector2.zero && box.anchorMin == box.anchorMax)
        {
            var s = box.sizeDelta;
            box.sizeDelta = new Vector2(Mathf.Max(s.x, routeBoxMinSize.x), Mathf.Max(s.y, routeBoxMinSize.y));
            // 글자 영역을 상자 안쪽(좌우 20, 위아래 10 여백)에 맞춘다 — 글자가 베이지 상자 밖으로 나가지 않게
            var rt = t.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(-40f, -20f);
        }

        t.lineSpacing = lineCount > 3 ? Mathf.Min(routeBaseLineSpacing, 1.15f) : routeBaseLineSpacing;
        t.resizeTextForBestFit = true; // 넘칠 때만 줄어들고, 넉넉하면 원래 크기 그대로
        t.resizeTextMaxSize = routeBaseFontSize;
        t.resizeTextMinSize = Mathf.Min(routeTextMinFontSize, routeBaseFontSize);
    }

    void TurnOffButton(Button b)
    {
        var l = b.GetComponentInChildren<Text>();
        if (b.targetGraphic != null) b.targetGraphic.color = OffColor;
        if (l != null && l.text.StartsWith("✓ ")) l.text = l.text.Substring(2);
    }

    void OnTriggerEnter(Collider other)
    {
        if (door == null || done || root != null || !other.CompareTag(playerTag)) return;
        Build();
    }

    void Build()
    {
        var canvas = UiKit.MakeCanvas("SurveyCanvas", 90);
        root = canvas.gameObject;
        var t = canvas.transform;
        UiKit.Panel(t, new Vector2(2000, 1200), Vector2.zero, new Color(0, 0, 0, 0.55f));
        UiKit.Panel(t, new Vector2(1200, 860), Vector2.zero, new Color(0.1f, 0.13f, 0.2f, 0.97f));
        UiKit.Label(t, font, "어느 자세가 불편하신가요?\n(여러 개 골라도 됩니다)", 46, new Vector2(1100, 160), new Vector2(0, 320));

        var off = new Color(0.25f, 0.3f, 0.4f);
        var on = new Color(0.15f, 0.55f, 0.45f);
        for (var i = 0; i < options.Length; i++)
        {
            var text = options[i];
            var b = UiKit.Btn(t, font, text, 40, new Vector2(900, 100), new Vector2(0, 170 - i * 120), off);
            b.onClick.AddListener(() =>
            {
                if (!picked.Remove(text)) picked.Add(text);
                b.targetGraphic.color = picked.Contains(text) ? on : off;
            });
        }
        var go = UiKit.Btn(t, font, "선택 완료", 42, new Vector2(700, 110), new Vector2(0, -330), new Color(0.2f, 0.45f, 0.75f));
        go.onClick.AddListener(Finish);
        PlayerFreeze.Push();
    }

    void Finish()
    {
        Summary = picked.Count == 0 ? "없음" : string.Join(", ", picked);
        done = true;
        PlayerFreeze.Pop();
        Destroy(root);
        if (door != null) door.SetLocked(false);
        Debug.Log("[설문] 불편한 자세: " + Summary);
    }
}
