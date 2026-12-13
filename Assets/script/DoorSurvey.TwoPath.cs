using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// [추가] 불편 부위 설문의 '두 갈래' 흐름 (DoorSurvey.cs와 같은 클래스를 나눠 쓴 partial 파일)
//
//  불편 부위 고르기 (기존 설문 팝업, 1~4번)
//    └ [선택] 병원 신호 질문 3개 (예/아니요, 한 번에 하나): 저림·힘 빠짐 / 넘어진 뒤 / 쉬어도 밤에도 아픔
//         └ 하나라도 "예" → 병원 상담 먼저 안내 → 구경만 하기(자유 탐색) / 다시 고르기
//    └ [선택] 0~10점 통증 점수 (병원에서 쓰는 숫자 통증 척도, NRS)
//         ├ 7점 이상 → 병원 상담 먼저 안내
//         ├ 4~6점   → 두 갈래. 맨몸은 앉아서 하는 쉬운 동작만, 기구는 '구경만 권해요' 안내
//         └ 0~3점   → 두 갈래 그대로
//              ├ 기구로 해 보기   → 기존 추천 코스(시뮬레이터) + "기구는 시뮬레이터 미리보기예요" 안내
//              └ 맨몸으로 해 보기 → 같은 코스를 집 시범 동작으로 바꿔 한 동작씩:
//                   시범 영상 → [카메라로 따라 하기] / [불편하면 멈추기] / [다 했어요]
//                   → "아까보다 더 아파요?" 점수 다시 묻기
//                       처음보다 2점 이상 오르면 더 쉬운 동작으로, 7점 이상이면 오늘 운동은 여기까지
//  5번(불편한 곳 없음 / 자유 탐색)은 기존 그대로 바로 자유 탐색.
//
// 점수와 질문은 진단이 아니라 안내다. 해당 화면에는 늘 "진단이 아니에요"를 같이 보여 준다.
// 인스펙터에 팝업을 연결하지 않으면 UiKit으로 화면을 코드에서 만든다. 씬 수정 없이 바로 쓸 수 있다.
public partial class DoorSurvey
{
    [Header("두 갈래 흐름 (통증 확인 → 기구 미리보기 / 맨몸 카메라 코칭)")]
    [SerializeField] bool twoPathFlow = true;      // 끄면 예전처럼 분석 결과 카드로 바로 간다
    [SerializeField] bool askRedFlags = true;      // 병원 신호 질문 3개 (끄면 건너뜀)
    [SerializeField] bool askPainScore = true;     // 0~10점 통증 점수 (끄면 바로 두 갈래, 운동 중 다시 묻기도 안 함)
    [SerializeField, Range(0, 10)] int mildMax = 3;   // 이 점수까지는 두 갈래 그대로
    [SerializeField, Range(0, 10)] int seatedMax = 6; // 이 점수까지는 맨몸을 앉은 쉬운 동작만. 넘으면 병원 안내
    [SerializeField, Range(1, 10)] int riseLimit = 2; // 운동 중 처음보다 이만큼 오르면 더 쉬운 동작으로
    [SerializeField] bool checkAfterEachMove = true;  // 맨몸 동작마다 "아까보다 더 아파요?" 묻기
    [SerializeField] bool useHomeDemoVideos = false; // 켜면 '루틴 영상보기'가 유튜브 대신 집 시범 영상을 연다 (영상을 StreamingAssets/HomeDemo에 넣은 뒤 켜기)
    [SerializeField] string equipmentNotice = "기구는 지금 시뮬레이터 미리보기예요. 실제 기구가 아니니 참고로만 봐 주세요.";
    [SerializeField] string notDiagnosisText = "진단이 아니에요. 운동해도 괜찮은지 살펴보는 안내예요.";
    [SerializeField] UnityEvent<string> onCameraCoachRequested; // 카메라 코칭이 아직 없는 동작에서 '카메라로 따라 하기'를 누르면 동작 id를 넘긴다 (나중에 코칭 연결용)

    // 아이패드 리모컨과 큰 화면이 같은 단계를 보도록 공개하는 현재 단계
    // "" (없음) | redflag | score | path | doctor | home | home_check | home_done
    public static string FlowStage { get; private set; } = "";
    public static int FlowVersion { get; private set; }   // 단계나 동작이 바뀔 때마다 1씩 증가 (리모컨 새로고침용)
    public static PainPathPlanner.PainBand ChosenBand { get; private set; }
    public static PainPathPlanner.Path ChosenPath { get; private set; }
    public static int StartScore { get; private set; } = -1; // 운동 전 통증 점수 (안 물었으면 -1)
    public static int LastScore { get; private set; } = -1;  // 가장 최근에 물은 점수
    public static int RedFlagIndex { get; private set; }     // 지금 묻는 병원 신호 질문 번호 (0부터)
    public static string DoctorTitle { get; private set; } = "";
    public static string DoctorSub { get; private set; } = "";
    public static bool DoctorAllowsBack { get; private set; } // 운동 중에 멈춘 경우는 '다시 고르기' 없이 구경만
    public static string HomeMessage { get; private set; } = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetTwoPath()
    {
        FlowStage = "";
        FlowVersion = 0;
        ChosenBand = PainPathPlanner.PainBand.None;
        ChosenPath = PainPathPlanner.Path.None;
        StartScore = LastScore = -1;
        RedFlagIndex = 0;
        DoctorTitle = DoctorSub = HomeMessage = "";
        DoctorAllowsBack = false;
    }

    readonly List<PainPathPlanner.HomeMove> homePlan = new();
    int homeIndex;
    bool homeFrozen;
    bool homePreviewOnly; // 기구 갈래에서 '집에서는 이렇게' 시범만 잠깐 볼 때 true
    bool checkFromStop;   // 점수 다시 묻기가 '불편하면 멈추기'에서 왔는지 ('다 했어요'면 false)

    // 통증 점수가 중간 구간이면 맨몸은 앉아서 하는 쉬운 동작만
    bool SeatedOnly => ChosenBand == PainPathPlanner.PainBand.Moderate;
    bool CanRecheck => askPainScore && StartScore >= 0;

    // 코드로 만든 화면들 (온보딩 캔버스가 꺼져도 남도록 별도 캔버스)
    Canvas flowCanvas;
    GameObject popupRoot;   // 병원 신호·통증 점수·두 갈래·병원 안내 팝업 (하나만 띄움)
    GameObject homeRoot;    // 맨몸 동작 카드
    GameObject noticeRoot;  // 기구 미리보기 안내 띠
    HomeDemoPlayer demo;
    Text homeTitle, homeName, homeBody, homeMsg, homeCoachLabel;
    Button homeCoachBtn, homeStopBtn, homeNextBtn;

    static readonly Color CardColor = new Color(0.10f, 0.13f, 0.20f, 0.97f);
    static readonly Color DimColor = new Color(0f, 0f, 0f, 0.55f);
    static readonly Color MainBtn = new Color(1f, 0.788f, 0.157f, 1f);   // 노랑 (기존 OnColor와 같은 톤)
    static readonly Color SubBtn = new Color(0.25f, 0.30f, 0.40f, 1f);
    static readonly Color AnswerBtn = new Color(0.27f, 0.42f, 0.66f, 1f); // 예/아니요 (어느 쪽도 권하지 않게 같은 색)
    static readonly Color StopBtnColor = new Color(0.80f, 0.33f, 0.28f, 1f);
    static readonly Color ScoreLow = new Color(0.30f, 0.62f, 0.40f, 1f);
    static readonly Color ScoreMid = new Color(0.95f, 0.65f, 0.20f, 1f);
    static readonly Color SoftText = new Color(0.85f, 0.87f, 0.92f);

    void SetStage(string stage)
    {
        FlowStage = stage;
        FlowVersion++;
    }

    string Part => PainPathPlanner.PartLabel(Summary);

    // ───────── 1. 설문 '분석받기' 다음 단계 ─────────

    // OnClickAnalyze에서 불편 부위(1~4번)를 골랐을 때 부른다
    void BeginTwoPath()
    {
        ChosenBand = PainPathPlanner.PainBand.None;
        ChosenPath = PainPathPlanner.Path.None;
        StartScore = LastScore = -1;
        RedFlagIndex = 0;
        if (surveyPopup != null) surveyPopup.SetActive(false);
        if (resultPopup != null) resultPopup.SetActive(false);
        if (askRedFlags) ShowRedFlag();
        else AfterRedFlags();
    }

    // 병원 신호 질문 하나 (예/아니요)
    void ShowRedFlag()
    {
        var qs = PainPathPlanner.RedFlagQuestions;
        SetStage("redflag");
        BuildPopup(qs[RedFlagIndex],
            $"{RedFlagIndex + 1} / {qs.Length} · 운동 전에 꼭 확인하는 질문이에요\n{notDiagnosisText}",
            ("예", OnClickRedFlagYes, AnswerBtn),
            ("아니요", OnClickRedFlagNo, AnswerBtn),
            ("← 다시 고르기", OnClickBackToSurvey, SubBtn));
    }

    public void OnClickRedFlagYes()
    {
        Debug.Log($"[설문] 병원 신호 '예': {PainPathPlanner.RedFlagQuestions[RedFlagIndex].Replace("\n", " ")}");
        ChosenBand = PainPathPlanner.PainBand.Severe;
        ShowDoctor("병원 상담이 먼저예요",
            $"말씀하신 증상은 운동 전에 의사 선생님께 먼저 여쭤 보는 게 안전해요.\n오늘은 운동 추천 없이 기구만 구경하실 수 있어요.\n{notDiagnosisText}",
            true);
    }

    public void OnClickRedFlagNo()
    {
        RedFlagIndex++;
        if (RedFlagIndex < PainPathPlanner.RedFlagQuestions.Length) ShowRedFlag();
        else AfterRedFlags();
    }

    void AfterRedFlags()
    {
        if (askPainScore) ShowPainScore();
        else
        {
            ChosenBand = PainPathPlanner.PainBand.Mild;
            ShowPathChoice();
        }
    }

    // 운동 전 통증 점수 0~10
    void ShowPainScore()
    {
        SetStage("score");
        BuildScorePopup($"{PainPathPlanner.Josa(Part, "이", "가")} 지금 얼마나 아프세요?",
            "0은 안 아파요, 10은 참기 힘들 만큼 아파요. 지금 느낌에 가까운 숫자를 눌러 주세요.",
            OnPickStartScore, "← 다시 고르기", OnClickBackToSurvey);
    }

    void OnPickStartScore(int score)
    {
        StartScore = LastScore = score;
        ChosenBand = PainPathPlanner.BandFor(score, mildMax, seatedMax);
        Debug.Log($"[설문] 통증 점수 {score}점 → {ChosenBand}");
        if (ChosenBand == PainPathPlanner.PainBand.Severe)
        {
            ShowDoctor("많이 아프실 때는 병원 상담이 먼저예요",
                $"지금 {score}점이에요. 아픈 곳을 운동으로 풀기 전에 의사 선생님께 먼저 여쭤 보세요.\n오늘은 운동 추천 없이 기구만 구경하실 수 있어요.\n{notDiagnosisText}",
                true);
            return;
        }
        ShowPathChoice();
    }

    // 병원 안내 팝업. allowBack이 false면(운동 중에 멈춘 경우) '구경하기'만 남긴다
    void ShowDoctor(string title, string sub, bool allowBack)
    {
        DoctorTitle = title;
        DoctorSub = sub;
        DoctorAllowsBack = allowBack;
        SetStage("doctor");
        if (allowBack)
            BuildPopup(title, sub,
                ("기구 구경만 하기", OnClickDoctorBrowse, MainBtn),
                ("← 다시 고르기", OnClickBackToSurvey, SubBtn));
        else
            BuildPopup(title, sub, ("기구 구경하기", OnClickDoctorBrowse, MainBtn));
        if (trainerVoice == null) trainerVoice = FindFirstObjectByType<TrainerVoice>();
        trainerVoice?.Stop();
        trainerVoice?.Say($"{title}. 오늘은 기구만 편하게 구경해 보세요.");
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
        BuildPopup($"{PainPathPlanner.Josa(Part, "을", "를")} 위한 방법이 두 가지 있어요", PathSubText(),
            ("기구로 해 보기", OnClickPathEquipment, MainBtn),
            ("맨몸으로 해 보기", OnClickPathBodyweight, MainBtn),
            ("← 다시 고르기", OnClickBackToSurvey, SubBtn));
    }

    string PathSubText()
    {
        if (SeatedOnly)
            return $"지금 {StartScore}점이라 맨몸은 앉아서 하는 쉬운 동작만 골라 드려요.\n기구는 화면으로 구경만 하시는 걸 권해요.";
        return "기구: 헬스장 기구를 화면으로 미리 봐요 (시뮬레이터)\n맨몸: 집에서 할 동작을 카메라가 같이 봐 드려요";
    }

    string EquipmentNoticeText()
    {
        if (!SeatedOnly) return equipmentNotice;
        return $"{equipmentNotice} 지금 {StartScore}점이라 기구는 구경만 권해요.";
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
        if (resultTipText != null) resultTipText.text = $"※ {EquipmentNoticeText()}\n{tip}";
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
        homePlan.AddRange(PainPathPlanner.BuildBodyweightPlan(routeSteps, Summary, SeatedOnly));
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
        Debug.Log($"[맨몸] 동작 목록 (앉은 동작만: {SeatedOnly}): " + string.Join(", ", homePlan.ConvertAll(m => m.name)));
        homeIndex = 0;
        homePreviewOnly = false;
        if (!homeFrozen) { PlayerFreeze.Push(); homeFrozen = true; }
        ShowHomeMove(SeatedOnly ? "오늘은 앉아서 하는 쉬운 동작만 해요." : "");
    }

    public void OnClickBackToSurvey()
    {
        ClosePopup();
        SetStage("");
        ChosenBand = PainPathPlanner.PainBand.None;
        ChosenPath = PainPathPlanner.Path.None;
        StartScore = LastScore = -1;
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
        if (m == null) { ShowHomeDone(message); return; }
        SetStage("home");

        string scoreNote = StartScore >= 0 ? $" · 처음 통증 {StartScore}점" : "";
        homeTitle.text = $"맨몸 운동 · {homeIndex + 1} / {homePlan.Count}{scoreNote}";
        homeName.text = m.name;
        string caution = PainPathPlanner.Caution(m, Summary);
        homeBody.text = $"{m.howTo}\n\n준비물: {m.props}\n{caution}\n\n원래 기구: {m.machine}";
        SetHomeMessage(message);
        bool hasCamera = !string.IsNullOrEmpty(m.cameraScene);
        homeCoachLabel.text = hasCamera ? "카메라로 따라 하기" : "카메라 코칭 (준비 중)";
        homeCoachBtn.gameObject.SetActive(true);
        homeStopBtn.gameObject.SetActive(true);
        homeNextBtn.gameObject.SetActive(true);
        homeNextBtn.GetComponentInChildren<Text>().text = NextLabel;

        demo.Play(PainPathPlanner.DemoFile(m));
        if (trainerVoice == null) trainerVoice = FindFirstObjectByType<TrainerVoice>();
        trainerVoice?.Stop();
        trainerVoice?.Say(string.IsNullOrEmpty(message) ? $"{m.name}. {m.howTo}" : $"{message} {m.name}. {m.howTo}");
    }

    // '다 했어요'를 누르면 점수를 다시 묻고, 안 물으면 바로 다음 동작
    string NextLabel => CanRecheck && checkAfterEachMove ? "다 했어요 >"
        : homeIndex + 1 < homePlan.Count ? "다음 동작 >" : "마치기";

    void SetHomeMessage(string message)
    {
        HomeMessage = message ?? "";
        if (homeMsg != null) homeMsg.text = HomeMessage;
    }

    void ShowHomeDone(string message = "")
    {
        EnsureHomePanel();
        homeRoot.SetActive(true);
        SetStage("home_done");
        demo.Stop();
        homeTitle.text = "맨몸 운동 완료!";
        homeName.text = "오늘 동작을 모두 따라 하셨어요";
        homeBody.text = "수고 많으셨어요. 집에서도 같은 순서로 천천히 해 보세요.\n아픈 곳이 계속되면 병원 상담을 받아 보세요.";
        SetHomeMessage(message);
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

    // '불편하면 멈추기': 점수를 물을 수 있으면 지금 점수를 묻고, 아니면 바로 더 쉬운 동작으로
    public void OnClickHomeStop()
    {
        if (CurrentHome == null) return;
        demo.Stop();
        trainerVoice?.Stop();
        if (CanRecheck) ShowHomeCheck(true);
        else SwapToEasier("잘 멈추셨어요.");
    }

    // '다 했어요' (또는 점수를 안 물을 때 '다음 동작')
    public void OnClickHomeNext()
    {
        if (CurrentHome != null && CanRecheck && checkAfterEachMove)
        {
            demo.Stop();
            ShowHomeCheck(false);
            return;
        }
        GoNextMove("");
    }

    void GoNextMove(string message)
    {
        homeIndex++;
        if (homeIndex >= homePlan.Count) ShowHomeDone(message);
        else ShowHomeMove(message);
    }

    // "아까보다 더 아파요?" — 동작 카드 위에 점수 팝업
    void ShowHomeCheck(bool fromStop)
    {
        checkFromStop = fromStop;
        SetStage("home_check");
        BuildScorePopup(fromStop ? "멈추셨어요. 지금 얼마나 아프세요?" : "아까보다 더 아파요?",
            $"처음에는 {StartScore}점이었어요. 지금 느낌에 가까운 숫자를 눌러 주세요.",
            OnPickCheckScore, "← 동작으로 돌아가기", OnClickCheckBack);
        trainerVoice?.Say(fromStop ? "잘 멈추셨어요. 지금 얼마나 아프신지 숫자로 알려 주세요." : "아까보다 더 아프세요? 지금 느낌을 숫자로 알려 주세요.");
    }

    public void OnClickCheckBack()
    {
        ClosePopup();
        SetStage("home");
        if (CurrentHome != null) demo.Play(PainPathPlanner.DemoFile(CurrentHome)); // 멈췄던 시범 영상 다시 재생
    }

    void OnPickCheckScore(int score)
    {
        ClosePopup();
        LastScore = score;
        bool rose = PainPathPlanner.Rose(StartScore, score, riseLimit);
        Debug.Log($"[맨몸] 다시 물은 점수 {score}점 (처음 {StartScore}점, 오름 {rose}, 멈추기 {checkFromStop})");

        // 병원 안내 구간까지 오르면 오늘 운동은 여기까지
        if (PainPathPlanner.BandFor(score, mildMax, seatedMax) == PainPathPlanner.PainBand.Severe)
        {
            EndHomeSession();
            ShowDoctor("오늘 운동은 여기까지 할게요",
                $"지금 {score}점이에요. 푹 쉬시고, 계속 아프면 병원 상담을 받아 보세요.\n{notDiagnosisText}",
                false);
            return;
        }
        if (rose) { SwapToEasier($"처음보다 {score - StartScore}점 올랐어요."); return; }
        if (checkFromStop) { SwapToEasier("잘 멈추셨어요."); return; }
        GoNextMove(score < StartScore ? "아까보다 나아졌어요. 다음 동작으로 갈게요." : "좋아요. 다음 동작으로 갈게요.");
    }

    // 지금 동작을 더 쉬운 동작으로 바꾸고, 없으면 이 동작은 쉬고 다음으로
    void SwapToEasier(string prefix)
    {
        var m = CurrentHome;
        if (m == null) { ShowHomeDone(prefix); return; }
        var easier = PainPathPlanner.Easier(m, Summary, SeatedOnly);
        Debug.Log($"[맨몸] 더 쉬운 동작으로: {m.name} → {(easier != null ? easier.name : "쉬기")}");
        if (easier != null && !homePlan.Exists(x => x.id == easier.id))
        {
            homePlan[homeIndex] = easier;
            ShowHomeMove($"{prefix} 더 쉬운 {PainPathPlanner.Josa(easier.name, "으로", "로")} 바꿔서 해 볼게요.");
            return;
        }
        // 쉬운 동작이 이미 목록에 있거나 없으면 지금 동작만 빼고 다음으로
        homePlan.RemoveAt(homeIndex);
        string msg = $"{prefix} 이 동작은 오늘 쉬어 가요.";
        if (homeIndex >= homePlan.Count) ShowHomeDone(msg);
        else ShowHomeMove(msg);
    }

    public void OnClickHomeEnd()
    {
        EndHomeSession();
        StartFreeExplore();
    }

    void EndHomeSession()
    {
        ClosePopup();
        if (demo != null) demo.Stop();
        if (homeRoot != null) homeRoot.SetActive(false);
        trainerVoice?.Stop();
        if (homeFrozen) { PlayerFreeze.Pop(); homeFrozen = false; }
        SetHomeMessage("");
        SetStage("");
    }

    // [연결 안 됨] 미디어파이프 보조 신호용 자리. 통증은 재지 않는다.
    // 카메라 코칭에서 동작 범위가 갑자기 줄면(PainPathPlanner.RangeDropped) 이 함수를 부르면 된다.
    // 맨몸 동작 카드가 떠 있을 때만 "괜찮으세요?"를 보여 주고 음성으로 묻는다.
    public static void AskAreYouOk()
    {
        if (instance == null || FlowStage != "home") return;
        instance.SetHomeMessage("괜찮으세요? 아프시면 '불편하면 멈추기'를 눌러 주세요.");
        instance.trainerVoice?.Say("괜찮으세요? 아프시면 멈추셔도 돼요.");
        FlowVersion++;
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
        var t = UiKit.Label(bg.transform, UiFont(), "※ " + EquipmentNoticeText(), 30, new Vector2(1360, 90), Vector2.zero, TextAnchor.MiddleCenter, MainBtn);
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
        if (PainPathPlanner.IsUnsafe(m, Summary, SeatedOnly)) m = PainPathPlanner.Easier(m, Summary, SeatedOnly) ?? m;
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

    public static bool TwoPathEnabled => instance != null && instance.twoPathFlow;
    static PainPathPlanner.HomeMove InstanceHome => instance != null ? instance.CurrentHome : null;
    public static string CurrentHomeName => InstanceHome != null ? InstanceHome.name : "";
    public static string CurrentHomeCaution => InstanceHome != null ? PainPathPlanner.Caution(InstanceHome, Summary) : "";
    public static bool CurrentHomeHasCamera => InstanceHome != null && !string.IsNullOrEmpty(InstanceHome.cameraScene);
    public static int HomeNumber => instance == null ? 0 : instance.homeIndex + 1;
    public static int HomeTotal => instance == null ? 0 : instance.homePlan.Count;
    public static string HomeNextLabel => instance == null ? "다음 동작 >" : instance.NextLabel;
    public static bool CheckFromStop => instance != null && instance.checkFromStop;
    public static string PartName => PainPathPlanner.PartLabel(Summary);
    public static string PathSub => instance == null ? "" : instance.PathSubText();
    public static string NotDiagnosis => instance == null ? "진단이 아니에요." : instance.notDiagnosisText;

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

    public static void RemoteRedFlag(bool yes)
    {
        if (instance == null || FlowStage != "redflag") return;
        if (yes) instance.OnClickRedFlagYes();
        else instance.OnClickRedFlagNo();
    }

    // 리모컨에서 고른 점수. 지금 단계(운동 전 / 운동 중)에 맞게 넘긴다
    public static void RemoteScore(int score)
    {
        if (instance == null) return;
        score = Mathf.Clamp(score, 0, 10);
        if (FlowStage == "score") instance.OnPickStartScore(score);
        else if (FlowStage == "home_check") instance.OnPickCheckScore(score);
    }

    // 리모컨은 결과 카드를 건너뛰고 바로 코스를 시작한다 (기존 StartRouteFor와 같은 동작)
    public static void RemoteEquipment() { if (instance != null) instance.ChooseEquipment(true); }
    public static void RemoteBodyweight() { if (instance != null) instance.OnClickPathBodyweight(); }
    // 리모컨의 '← 다시 고르기': 큰 화면 온보딩은 다시 열지 않고 팝업만 닫는다 (리모컨이 설문을 다시 보여 줌)
    public static void RemoteBack()
    {
        if (instance == null) return;
        instance.ClosePopup();
        ChosenBand = PainPathPlanner.PainBand.None;
        ChosenPath = PainPathPlanner.Path.None;
        StartScore = LastScore = -1;
        instance.SetStage("");
    }
    public static void RemoteCheckBack() { if (instance != null && FlowStage == "home_check") instance.OnClickCheckBack(); }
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

    // 제목·설명·버튼 1~3개짜리 팝업. 버튼은 위에서 아래로 쌓는다
    void BuildPopup(string title, string sub, params (string label, UnityAction action, Color color)[] buttons)
    {
        EnsureCanvas();
        ClosePopup();
        var f = UiFont();
        var dim = UiKit.Panel(flowCanvas.transform, new Vector2(4000, 3000), Vector2.zero, DimColor);
        popupRoot = dim.gameObject;
        var t = UiKit.Panel(dim.transform, new Vector2(1200, 900), Vector2.zero, CardColor).transform;
        UiKit.Label(t, f, title, 50, new Vector2(1100, 150), new Vector2(0, 330));
        UiKit.Label(t, f, sub, 30, new Vector2(1080, 190), new Vector2(0, 165), TextAnchor.MiddleCenter, SoftText);
        for (int i = 0; i < buttons.Length; i++)
        {
            var (label, action, color) = buttons[i];
            var b = UiKit.Btn(t, f, label, 42, new Vector2(900, 120), new Vector2(0, -10 - i * 145), color);
            var txt = b.GetComponentInChildren<Text>();
            if (color == MainBtn && txt != null) txt.color = new Color(0.1f, 0.1f, 0.12f);
            b.onClick.AddListener(action);
        }
    }

    // 0~10 숫자 버튼 한 줄 + 짝수 점수 아래 쉬운 말 + '진단이 아니에요' + 돌아가기 버튼
    void BuildScorePopup(string title, string sub, UnityAction<int> onPick, string backLabel, UnityAction onBack)
    {
        EnsureCanvas();
        ClosePopup();
        var f = UiFont();
        var dim = UiKit.Panel(flowCanvas.transform, new Vector2(4000, 3000), Vector2.zero, DimColor);
        popupRoot = dim.gameObject;
        var t = UiKit.Panel(dim.transform, new Vector2(1300, 900), Vector2.zero, CardColor).transform;
        UiKit.Label(t, f, title, 50, new Vector2(1200, 130), new Vector2(0, 340));
        UiKit.Label(t, f, sub, 30, new Vector2(1180, 120), new Vector2(0, 210), TextAnchor.MiddleCenter, SoftText);

        const float step = 108f;
        for (int i = 0; i <= 10; i++)
        {
            int score = i; // 클로저용 복사
            float x = (i - 5) * step;
            var band = PainPathPlanner.BandFor(score, mildMax, seatedMax);
            Color c = band == PainPathPlanner.PainBand.Mild ? ScoreLow
                : band == PainPathPlanner.PainBand.Moderate ? ScoreMid : StopBtnColor;
            var b = UiKit.Btn(t, f, score.ToString(), 48, new Vector2(96, 120), new Vector2(x, 50), c);
            var txt = b.GetComponentInChildren<Text>();
            if (band == PainPathPlanner.PainBand.Moderate && txt != null) txt.color = new Color(0.1f, 0.1f, 0.12f);
            b.onClick.AddListener(() => onPick(score));
            string word = PainPathPlanner.ScoreWord(score);
            if (word != "") UiKit.Label(t, f, word, 26, new Vector2(200, 50), new Vector2(x, -40), TextAnchor.MiddleCenter, SoftText);
        }
        UiKit.Label(t, f, notDiagnosisText, 26, new Vector2(1180, 60), new Vector2(0, -150), TextAnchor.MiddleCenter, new Color(0.7f, 0.73f, 0.8f));
        var back = UiKit.Btn(t, f, backLabel, 40, new Vector2(700, 110), new Vector2(0, -310), SubBtn);
        back.onClick.AddListener(onBack);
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
        homeNextBtn = UiKit.Btn(t, f, "다 했어요 >", 36, new Vector2(380, 110), new Vector2(205, -385), SubBtn);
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
