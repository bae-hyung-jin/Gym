using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// [추가] 불편 부위 설문의 '두 갈래' 흐름 (DoorSurvey.cs와 같은 클래스를 나눠 쓴 partial 파일)
//
//  불편 부위 고르기 (기존 설문 팝업, 1~4번)
//    └ [선택] 불편 강도: 조금 불편해요 / 많이 아파요
//         ├ 많이 아파요 → 병원 상담 먼저 안내 → 구경만 하기(자유 탐색) / 다시 고르기
//         └ 조금 불편해요 → "○○를 위한 방법이 두 가지 있어요"
//              ├ 기구로 해 보기   → 기존 추천 코스(시뮬레이터) + "기구는 시뮬레이터 미리보기예요" 안내
//              └ 맨몸으로 해 보기 → 같은 코스를 집 시범 동작으로 바꿔 한 동작씩:
//                                  시범 영상 → [카메라로 따라 하기] / [불편하면 멈추기] / [다음 동작]
//  5번(불편한 곳 없음 / 자유 탐색)은 기존 그대로 바로 자유 탐색.
//
// 인스펙터에 팝업을 연결하지 않으면 UiKit으로 화면을 코드에서 만든다. 씬 수정 없이 바로 쓸 수 있다.
public partial class DoorSurvey
{
    [Header("두 갈래 흐름 (불편 강도 → 기구 미리보기 / 맨몸 카메라 코칭)")]
    [SerializeField] bool twoPathFlow = true;      // 끄면 예전처럼 분석 결과 카드로 바로 간다
    [SerializeField] bool askSeverity = true;      // '조금 불편해요 / 많이 아파요' 질문 (끄면 바로 두 갈래)
    [SerializeField] bool useHomeDemoVideos = false; // 켜면 '루틴 영상보기'가 유튜브 대신 집 시범 영상을 연다 (영상을 StreamingAssets/HomeDemo에 넣은 뒤 켜기)
    [SerializeField] string equipmentNotice = "기구는 지금 시뮬레이터 미리보기예요. 실제 기구가 아니니 참고로만 봐 주세요.";
    [SerializeField] UnityEvent<string> onCameraCoachRequested; // 카메라 코칭이 아직 없는 동작에서 '카메라로 따라 하기'를 누르면 동작 id를 넘긴다 (나중에 코칭 연결용)

    // 아이패드 리모컨과 큰 화면이 같은 단계를 보도록 공개하는 현재 단계
    // "" (없음) | severity | path | doctor | home | home_done
    public static string FlowStage { get; private set; } = "";
    public static int FlowVersion { get; private set; }   // 단계나 동작이 바뀔 때마다 1씩 증가 (리모컨 새로고침용)
    public static PainPathPlanner.Severity ChosenSeverity { get; private set; }
    public static PainPathPlanner.Path ChosenPath { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetTwoPath()
    {
        FlowStage = "";
        FlowVersion = 0;
        ChosenSeverity = PainPathPlanner.Severity.None;
        ChosenPath = PainPathPlanner.Path.None;
    }

    readonly List<PainPathPlanner.HomeMove> homePlan = new();
    int homeIndex;
    bool homeFrozen;
    bool homeResting;     // 쉬운 동작이 없어 '이 동작은 쉬어 가요' 상태
    bool homePreviewOnly; // 기구 갈래에서 '집에서는 이렇게' 시범만 잠깐 볼 때 true

    // 코드로 만든 화면들 (온보딩 캔버스가 꺼져도 남도록 별도 캔버스)
    Canvas flowCanvas;
    GameObject popupRoot;   // 강도·두 갈래·병원 안내 팝업 (하나만 띄움)
    GameObject homeRoot;    // 맨몸 동작 카드
    GameObject noticeRoot;  // 기구 미리보기 안내 띠
    HomeDemoPlayer demo;
    Text homeTitle, homeName, homeBody, homeMsg, homeCoachLabel;
    Button homeCoachBtn, homeStopBtn, homeNextBtn;

    static readonly Color CardColor = new Color(0.10f, 0.13f, 0.20f, 0.97f);
    static readonly Color DimColor = new Color(0f, 0f, 0f, 0.55f);
    static readonly Color MainBtn = new Color(1f, 0.788f, 0.157f, 1f);   // 노랑 (기존 OnColor와 같은 톤)
    static readonly Color SubBtn = new Color(0.25f, 0.30f, 0.40f, 1f);
    static readonly Color StopBtnColor = new Color(0.80f, 0.33f, 0.28f, 1f);

    void SetStage(string stage)
    {
        FlowStage = stage;
        FlowVersion++;
    }

    // ───────── 1. 설문 '분석받기' 다음 단계 ─────────

    // OnClickAnalyze에서 불편 부위(1~4번)를 골랐을 때 부른다
    void BeginTwoPath()
    {
        ChosenSeverity = PainPathPlanner.Severity.None;
        ChosenPath = PainPathPlanner.Path.None;
        if (surveyPopup != null) surveyPopup.SetActive(false);
        if (resultPopup != null) resultPopup.SetActive(false);
        if (askSeverity) ShowSeverity();
        else ShowPathChoice();
    }

    void ShowSeverity()
    {
        SetStage("severity");
        BuildPopup($"{PainPathPlanner.Josa(PainPathPlanner.PartLabel(Summary), "이", "가")} 얼마나 불편하세요?",
            "지금 느낌에 가까운 쪽을 골라 주세요",
            ("조금 불편해요", OnClickSeverityMild, MainBtn),
            ("많이 아파요", OnClickSeveritySevere, StopBtnColor),
            ("← 다시 고르기", OnClickBackToSurvey, SubBtn));
    }

    // 버튼 OnClick용
    public void OnClickSeverityMild()
    {
        ChosenSeverity = PainPathPlanner.Severity.Mild;
        ShowPathChoice();
    }

    public void OnClickSeveritySevere()
    {
        ChosenSeverity = PainPathPlanner.Severity.Severe;
        SetStage("doctor");
        Debug.Log("[설문] 많이 아파요 → 병원 상담 먼저 안내");
        BuildPopup("많이 아프실 때는 병원 상담이 먼저예요",
            "아픈 곳을 운동으로 풀기 전에 의사 선생님께 먼저 여쭤 보세요.\n오늘은 운동 추천 없이 기구만 구경하실 수 있어요.",
            ("기구 구경만 하기", OnClickDoctorBrowse, MainBtn),
            ("← 다시 고르기", OnClickBackToSurvey, SubBtn));
        trainerVoice?.Say("많이 아프실 때는 운동보다 병원 상담이 먼저예요. 오늘은 기구만 편하게 구경해 보세요.");
    }

    public void OnClickDoctorBrowse()
    {
        ClosePopup();
        SetStage("");
        StartFreeExplore();
    }

    void ShowPathChoice()
    {
        SetStage("path");
        BuildPopup($"{PainPathPlanner.Josa(PainPathPlanner.PartLabel(Summary), "을", "를")} 위한 방법이 두 가지 있어요",
            "기구: 헬스장 기구를 화면으로 미리 봐요 (시뮬레이터)\n맨몸: 집에서 할 동작을 카메라가 같이 봐 드려요",
            ("기구로 해 보기", OnClickPathEquipment, MainBtn),
            ("맨몸으로 해 보기", OnClickPathBodyweight, MainBtn),
            ("← 다시 고르기", OnClickBackToSurvey, SubBtn));
    }

    // 기구 갈래: 기존 분석 결과 카드(추천 코스) + 시뮬레이터 안내
    public void OnClickPathEquipment() => ChooseEquipment(false);

    void ChooseEquipment(bool startNow)
    {
        ChosenPath = PainPathPlanner.Path.Equipment;
        ClosePopup();
        SetStage("");
        BuildRoute(out string title, out string route, out string tip);
        lastRouteText = route;

        if (startNow || resultPopup == null)
        {
            StartRecommendedRoute(); // 안내 띠는 StartRecommendedRoute에서 띄운다
            return;
        }
        if (resultTitleText != null) resultTitleText.text = title;
        if (resultRouteText != null) resultRouteText.text = route;
        if (resultTipText != null) resultTipText.text = $"※ {equipmentNotice}\n{tip}";
        resultPopup.SetActive(true);
    }

    // 맨몸 갈래: 같은 추천 코스를 집 시범 동작으로 바꿔 한 동작씩 진행
    public void OnClickPathBodyweight()
    {
        ChosenPath = PainPathPlanner.Path.Bodyweight;
        ClosePopup();
        BuildRoute(out _, out string route, out _);
        lastRouteText = route;
        homePlan.Clear();
        homePlan.AddRange(PainPathPlanner.BuildBodyweightPlan(routeSteps, Summary));
        IsFreeMode = false;
        CloseOnboarding();
        if (routeHud != null) routeHud.SetActive(false);
        if (progressPanel != null) progressPanel.SetActive(false);
        if (reopenSurveyBtn != null) reopenSurveyBtn.SetActive(false);
        CloseCoachBar();

        if (homePlan.Count == 0)
        {
            Debug.LogWarning("[맨몸] 추천 동작이 없어 자유 탐색으로 전환");
            SetStage("");
            StartFreeExplore();
            return;
        }
        Debug.Log("[맨몸] 동작 목록: " + string.Join(", ", homePlan.ConvertAll(m => m.name)));
        homeIndex = 0;
        homePreviewOnly = false;
        if (!homeFrozen) { PlayerFreeze.Push(); homeFrozen = true; }
        ShowHomeMove("");
    }

    public void OnClickBackToSurvey()
    {
        ClosePopup();
        SetStage("");
        ChosenSeverity = PainPathPlanner.Severity.None;
        ChosenPath = PainPathPlanner.Path.None;
        if (resultPopup != null) resultPopup.SetActive(false);
        if (onboardCanvas != null && !onboardCanvas.activeSelf) onboardCanvas.SetActive(true);
        if (surveyPopup != null) surveyPopup.SetActive(true);
    }

    // ───────── 2. 맨몸 동작 카드 ─────────

    PainPathPlanner.HomeMove CurrentHome => homeIndex >= 0 && homeIndex < homePlan.Count ? homePlan[homeIndex] : null;

    void ShowHomeMove(string message)
    {
        EnsureHomePanel();
        homeRoot.SetActive(true);
        var m = CurrentHome;
        if (m == null) { ShowHomeDone(); return; }
        homeResting = false;
        SetStage("home");

        homeTitle.text = $"맨몸 운동 · {homeIndex + 1} / {homePlan.Count}";
        homeName.text = m.name;
        string caution = PainPathPlanner.Caution(m, Summary);
        homeBody.text = $"{m.howTo}\n\n준비물: {m.props}\n{caution}\n\n원래 기구: {m.machine}";
        homeMsg.text = message;
        bool hasCamera = !string.IsNullOrEmpty(m.cameraScene);
        homeCoachLabel.text = hasCamera ? "카메라로 따라 하기" : "카메라 코칭 (준비 중)";
        homeCoachBtn.gameObject.SetActive(true);
        homeStopBtn.gameObject.SetActive(true);
        homeNextBtn.gameObject.SetActive(true);
        homeNextBtn.GetComponentInChildren<Text>().text = homeIndex + 1 < homePlan.Count ? "다음 동작 >" : "마치기";

        demo.Play(PainPathPlanner.DemoFile(m));
        if (trainerVoice == null) trainerVoice = FindFirstObjectByType<TrainerVoice>();
        trainerVoice?.Stop();
        trainerVoice?.Say(string.IsNullOrEmpty(message) ? $"{m.name}. {m.howTo}" : message);
    }

    void ShowHomeDone()
    {
        SetStage("home_done");
        demo.Stop();
        homeTitle.text = "맨몸 운동 완료!";
        homeName.text = "오늘 동작을 모두 따라 하셨어요";
        homeBody.text = "수고 많으셨어요. 집에서도 같은 순서로 천천히 해 보세요.\n아픈 곳이 계속되면 병원 상담을 받아 보세요.";
        homeMsg.text = "";
        homeCoachBtn.gameObject.SetActive(false);
        homeStopBtn.gameObject.SetActive(false);
        homeNextBtn.gameObject.SetActive(false);
        trainerVoice?.Say("오늘 맨몸 운동을 모두 따라 하셨어요. 정말 수고 많으셨습니다.");
    }

    public void OnClickHomeCoach()
    {
        var m = CurrentHome;
        if (m == null) return;
        if (!string.IsNullOrEmpty(m.cameraScene))
        {
            Debug.Log($"[맨몸] 카메라 코칭 씬으로 이동: {m.cameraScene}");
            EndHomeSession();
            SceneManager.LoadScene(m.cameraScene);
            return;
        }
        // 아직 카메라 코칭이 없는 동작: 연결된 곳이 있으면 넘기고, 없으면 안내만
        onCameraCoachRequested?.Invoke(m.id);
        if (onCameraCoachRequested == null || onCameraCoachRequested.GetPersistentEventCount() == 0)
            ShowHomeMove("이 동작은 카메라 코칭을 준비하고 있어요. 영상을 보며 천천히 따라 해 주세요.");
    }

    // '불편하면 멈추기': 더 쉬운 동작으로 바꾸고, 없으면 쉬기 안내
    public void OnClickHomeStop()
    {
        var m = CurrentHome;
        if (m == null) return;
        demo.Stop();
        var easier = PainPathPlanner.Easier(m, Summary);
        Debug.Log($"[맨몸] 불편하면 멈추기: {m.name} → {(easier != null ? easier.name : "쉬기")}");
        if (easier != null && !homePlan.Exists(x => x.id == easier.id))
        {
            homePlan[homeIndex] = easier;
            ShowHomeMove($"잘 멈추셨어요. 더 쉬운 {PainPathPlanner.Josa(easier.name, "으로", "로")} 바꿀게요.");
            return;
        }
        if (easier != null)
        {
            // 쉬운 동작이 이미 목록에 있으면 지금 동작만 빼고 다음으로
            homePlan.RemoveAt(homeIndex);
            ShowHomeMove("잘 멈추셨어요. 이 동작은 빼고 다음 동작으로 넘어갈게요.");
            return;
        }
        homeResting = true;
        homeMsg.text = "잘 멈추셨어요. 이 동작은 오늘 쉬어 가요. 계속 아프면 병원 상담을 받아 보세요.";
        trainerVoice?.Stop();
        trainerVoice?.Say(homeMsg.text);
        homeCoachBtn.gameObject.SetActive(false);
        homeStopBtn.gameObject.SetActive(false);
        FlowVersion++;
    }

    public void OnClickHomeNext()
    {
        homeIndex++;
        if (homeIndex >= homePlan.Count) ShowHomeDone();
        else ShowHomeMove("");
    }

    public void OnClickHomeEnd()
    {
        EndHomeSession();
        StartFreeExplore();
    }

    void EndHomeSession()
    {
        if (demo != null) demo.Stop();
        if (homeRoot != null) homeRoot.SetActive(false);
        trainerVoice?.Stop();
        if (homeFrozen) { PlayerFreeze.Pop(); homeFrozen = false; }
        SetStage("");
    }

    // ───────── 3. 기구 갈래 안내 띠 ─────────

    // StartRecommendedRoute에서 부른다. 몇 초 보이고 사라진다
    void ShowEquipmentNotice()
    {
        if (!twoPathFlow || string.IsNullOrEmpty(equipmentNotice)) return;
        EnsureCanvas();
        if (noticeRoot != null) Destroy(noticeRoot);
        var bg = UiKit.Panel(flowCanvas.transform, new Vector2(1400, 96), new Vector2(0, -60), new Color(0.1f, 0.13f, 0.2f, 0.92f), new Vector2(0.5f, 1f));
        noticeRoot = bg.gameObject;
        var t = UiKit.Label(bg.transform, UiFont(), "※ " + equipmentNotice, 34, new Vector2(1360, 90), Vector2.zero, TextAnchor.MiddleCenter, MainBtn);
        t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        var mine = noticeRoot;
        demo.RunLater(8f, () => { if (mine != null) Destroy(mine); });
    }

    // '루틴 영상보기'를 집 시범 영상으로 바꿀 때: 현재 코스 단계(없으면 1단계)의 집 동작을 보여 준다
    bool TryOpenHomeDemoForRoute()
    {
        if (!useHomeDemoVideos) return false;
        string step = routeSteps.Count > 0 ? routeSteps[Mathf.Clamp(routeStepIndex, 0, routeSteps.Count - 1)] : "";
        var m = PainPathPlanner.FromRouteStep(step);
        if (m == null) return false;
        if (PainPathPlanner.IsUnsafe(m, Summary)) m = PainPathPlanner.Easier(m, Summary) ?? m;
        homePlan.Clear();
        homePlan.Add(m);
        homeIndex = 0;
        homePreviewOnly = true;
        ShowHomeMove("집에서는 이렇게 따라 해요.");
        // 기구 갈래에서는 미리보기만: 카메라·멈추기 버튼은 숨기고 '닫기'만 남긴다
        homeCoachBtn.gameObject.SetActive(false);
        homeStopBtn.gameObject.SetActive(false);
        homeNextBtn.GetComponentInChildren<Text>().text = "닫기";
        SetStage(""); // 리모컨은 코스 화면을 그대로 둔다
        return true;
    }

    // ───────── 4. 아이패드 리모컨용 공개 함수 ─────────

    public static bool AskSeverityEnabled => instance != null && instance.askSeverity;
    public static bool TwoPathEnabled => instance != null && instance.twoPathFlow;
    static PainPathPlanner.HomeMove InstanceHome => instance != null ? instance.CurrentHome : null;
    public static string CurrentHomeName => InstanceHome != null ? InstanceHome.name : "";
    public static string CurrentHomeCaution => InstanceHome != null ? PainPathPlanner.Caution(InstanceHome, Summary) : "";
    public static bool CurrentHomeHasCamera => InstanceHome != null && !string.IsNullOrEmpty(InstanceHome.cameraScene);
    public static int HomeNumber => instance == null ? 0 : instance.homeIndex + 1;
    public static int HomeTotal => instance == null ? 0 : instance.homePlan.Count;
    public static bool HomeResting => instance != null && instance.homeResting;

    // 리모컨에서 불편 부위를 골랐을 때. 두 갈래가 꺼져 있으면 false (리모컨은 예전처럼 바로 코스 시작)
    public static bool BeginTwoPathFor(string pain)
    {
        if (instance == null || !instance.twoPathFlow) return false;
        instance.picked.Clear();
        if (!string.IsNullOrEmpty(pain)) instance.picked.Add(pain);
        Summary = string.IsNullOrEmpty(pain) ? "없음" : pain;
        IsFreeMode = false;
        instance.BeginTwoPath();
        return true;
    }

    public static void RemoteSeverity(bool severe)
    {
        if (instance == null) return;
        if (severe) instance.OnClickSeveritySevere();
        else instance.OnClickSeverityMild();
    }

    // 리모컨은 결과 카드를 건너뛰고 바로 코스를 시작한다 (기존 StartRouteFor와 같은 동작)
    public static void RemoteEquipment() { if (instance != null) instance.ChooseEquipment(true); }
    public static void RemoteBodyweight() { if (instance != null) instance.OnClickPathBodyweight(); }
    // 리모컨의 '← 다시 고르기': 큰 화면 온보딩은 다시 열지 않고 팝업만 닫는다 (리모컨이 설문을 다시 보여 줌)
    public static void RemoteBack()
    {
        if (instance == null) return;
        instance.ClosePopup();
        ChosenSeverity = PainPathPlanner.Severity.None;
        ChosenPath = PainPathPlanner.Path.None;
        instance.SetStage("");
    }
    public static void RemoteDoctorBrowse() { if (instance != null) instance.OnClickDoctorBrowse(); }
    public static void RemoteHomeCoach() { if (instance != null) instance.OnClickHomeCoach(); }
    public static void RemoteHomeStop() { if (instance != null) instance.OnClickHomeStop(); }
    public static void RemoteHomeNext() { if (instance != null) instance.OnClickHomeNext(); }
    public static void RemoteHomeEnd() { if (instance != null) instance.OnClickHomeEnd(); }

    // ───────── 5. 코드로 만드는 화면 ─────────

    Font UiFont()
    {
        if (font != null) return font;
        var any = surveyPopup != null ? surveyPopup.GetComponentInChildren<Text>(true) : null;
        if (any != null && any.font != null) return any.font;
        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    void EnsureCanvas()
    {
        if (flowCanvas != null) return;
        flowCanvas = UiKit.MakeCanvas("TwoPathCanvas", 100);
        demo = flowCanvas.gameObject.AddComponent<HomeDemoPlayer>();
    }

    void ClosePopup()
    {
        if (popupRoot != null) Destroy(popupRoot);
        popupRoot = null;
    }

    // 제목·설명·버튼 2~3개짜리 팝업. 버튼은 위에서 아래로 쌓는다
    void BuildPopup(string title, string sub, params (string label, UnityAction action, Color color)[] buttons)
    {
        EnsureCanvas();
        ClosePopup();
        var f = UiFont();
        var dim = UiKit.Panel(flowCanvas.transform, new Vector2(4000, 3000), Vector2.zero, DimColor);
        popupRoot = dim.gameObject;
        var t = UiKit.Panel(dim.transform, new Vector2(1200, 860), Vector2.zero, CardColor).transform;
        UiKit.Label(t, f, title, 50, new Vector2(1100, 140), new Vector2(0, 320));
        UiKit.Label(t, f, sub, 32, new Vector2(1050, 160), new Vector2(0, 180), TextAnchor.MiddleCenter, new Color(0.85f, 0.87f, 0.92f));
        for (int i = 0; i < buttons.Length; i++)
        {
            var (label, action, color) = buttons[i];
            var b = UiKit.Btn(t, f, label, 42, new Vector2(900, 120), new Vector2(0, 30 - i * 150), color);
            var txt = b.GetComponentInChildren<Text>();
            if (color == MainBtn && txt != null) txt.color = new Color(0.1f, 0.1f, 0.12f);
            b.onClick.AddListener(action);
        }
    }

    void EnsureHomePanel()
    {
        EnsureCanvas();
        if (homeRoot != null) return;
        var f = UiFont();
        var card = UiKit.Panel(flowCanvas.transform, new Vector2(1700, 940), Vector2.zero, CardColor);
        homeRoot = card.gameObject;
        var t = card.transform;

        homeTitle = UiKit.Label(t, f, "", 36, new Vector2(1600, 60), new Vector2(0, 420), TextAnchor.MiddleLeft, MainBtn);

        // 왼쪽: 시범 영상 (16:9)
        UiKit.Panel(t, new Vector2(960, 540), new Vector2(-330, 60), new Color(0, 0, 0, 0.6f));
        var raw = UiKit.Rect("DemoVideo", t, new Vector2(960, 540), new Vector2(-330, 60), new Vector2(0.5f, 0.5f)).gameObject.AddComponent<RawImage>();
        raw.enabled = false;
        var placeholder = UiKit.Label(t, f, "", 34, new Vector2(900, 300), new Vector2(-330, 60));
        demo.Bind(raw, placeholder);

        // 오른쪽: 동작 이름과 설명
        homeName = UiKit.Label(t, f, "", 48, new Vector2(600, 130), new Vector2(520, 270), TextAnchor.UpperLeft);
        homeBody = UiKit.Label(t, f, "", 32, new Vector2(600, 380), new Vector2(520, 20), TextAnchor.UpperLeft, new Color(0.88f, 0.9f, 0.95f));
        homeMsg = UiKit.Label(t, f, "", 32, new Vector2(1600, 70), new Vector2(0, -270), TextAnchor.MiddleCenter, MainBtn);

        // 아래: 버튼 4개
        homeCoachBtn = UiKit.Btn(t, f, "카메라로 따라 하기", 36, new Vector2(380, 110), new Vector2(-615, -385), MainBtn);
        homeCoachLabel = homeCoachBtn.GetComponentInChildren<Text>();
        homeCoachLabel.color = new Color(0.1f, 0.1f, 0.12f);
        homeCoachBtn.onClick.AddListener(OnClickHomeCoach);
        homeStopBtn = UiKit.Btn(t, f, "불편하면 멈추기", 36, new Vector2(380, 110), new Vector2(-205, -385), StopBtnColor);
        homeStopBtn.onClick.AddListener(OnClickHomeStop);
        homeNextBtn = UiKit.Btn(t, f, "다음 동작 >", 36, new Vector2(380, 110), new Vector2(205, -385), SubBtn);
        homeNextBtn.onClick.AddListener(() =>
        {
            if (homePreviewOnly) ClosePreview(); // 기구 갈래 미리보기에서는 '닫기'로 쓰인다
            else OnClickHomeNext();
        });
        var end = UiKit.Btn(t, f, "그만하기", 36, new Vector2(380, 110), new Vector2(615, -385), SubBtn);
        end.onClick.AddListener(() =>
        {
            if (homePreviewOnly) ClosePreview();
            else OnClickHomeEnd();
        });
    }

    void ClosePreview()
    {
        homePreviewOnly = false;
        if (demo != null) demo.Stop();
        trainerVoice?.Stop();
        if (homeRoot != null) homeRoot.SetActive(false);
    }
}
