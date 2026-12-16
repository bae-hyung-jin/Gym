using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using MiriSquat;

// [추가] intro / AIGym / GXStudio 씬에서도 아이패드 리모컨(Firebase)을 자동 연동해
// 어르신이 키보드·마우스 없이 큰 버튼 터치만으로 기구 구경·체험·유머 팝업 닫기까지 할 수 있게 제어한다.
// (SquatStation·GripStation은 자체 MiriBridge + ExperienceFlow를 사용하므로 절대 간섭하지 않음)
public class GymRemoteController : MonoBehaviour
{
    struct MachineChoice
    {
        public string id;
        public string label;
        public string keyword;
        public string sub;
    }

    static readonly MachineChoice[] UpperMachines =
    {
        new MachineChoice { id = "m_arm",   label = "팔 운동",          keyword = "암컬",      sub = "팔 앞쪽 · 고스톱·물건 드는 힘" },
        new MachineChoice { id = "m_chest", label = "앉아서 가슴 운동", keyword = "체스트",    sub = "가슴·팔 · 김치통·문 밀기 힘" },
        new MachineChoice { id = "m_bench", label = "누워서 가슴 운동", keyword = "벤치프레스", sub = "가슴 전체 · 이불·손주 안기" },
    };

    static readonly MachineChoice[] BackMachines =
    {
        new MachineChoice { id = "m_lat",    label = "등 당기기 운동", keyword = "랫풀", sub = "굽은 등·어깨 쫙 펴기" },
        new MachineChoice { id = "m_pullup", label = "매달리기 운동",  keyword = "풀업", sub = "등 위쪽 · 버스 손잡이 버티기" },
    };

    static readonly MachineChoice[] LegMachines =
    {
        new MachineChoice { id = "m_legpress", label = "다리 밀기",       keyword = "레그프레스", sub = "허리 편한 허벅지·엉덩이 힘" },
        new MachineChoice { id = "m_legext",   label = "허벅지 앞",       keyword = "익스텐션",   sub = "계단 오를 때 무릎 받쳐 주기" },
        new MachineChoice { id = "m_legcurl",  label = "허벅지 뒤",       keyword = "레그컬",     sub = "걸을 때 무릎 관절 보호" },
        new MachineChoice { id = "m_adduct",   label = "허벅지 안쪽",     keyword = "어덕션",     sub = "지하철 흔들림 없는 중심 힘" },
        new MachineChoice { id = "m_vsquat",   label = "앉았다 일어서기", keyword = "스쿼트",     sub = "등받이 안전 하체 근력" },
    };

    static readonly MachineChoice CardioMachine = new MachineChoice
    {
        id = "m_cardio",
        label = "계단 오르기 운동",
        keyword = "계단",
        sub = "숨 차는 체력 · 동네 뒷산 약수터 1등"
    };

    enum RemoteView
    {
        None,
        Intro,
        GxStudio,
        GymParts,
        GymSurvey,
        GymRoute,
        GymMachines,
        GymAtMachine,
        GymExercising,
        GymBenefit,
        GymRedFlag,  // [추가] 두 갈래 흐름: 병원 신호 질문 (예/아니요)
        GymScore,    // [추가] 0~10점 통증 점수 (운동 전, 운동 중 다시 묻기)
        GymPath,     // [추가] 기구 / 맨몸 선택
        GymDoctor,   // [추가] 병원 상담 먼저
        GymHome,     // [추가] 맨몸 동작 진행
        HowTo,
    }

    RemoteBridge bridge;
    RemoteView view = RemoteView.None;
    string currentPart = "part_upper";
    MachineChoice selectedMachine;
    ExerciseStation selectedStation;
    int lastPublishedReps = -1;
    bool wasBenefitOpen;
    bool wasInUse;
    bool wasGuideOpen;
    bool routeActive; // 맞춤 운동 코스를 따라가는 중이면 true
    int lastFlowVersion = -1; // [추가] 큰 화면에서 두 갈래 단계를 바꾸면 리모컨도 따라가기 위한 기억값
    int scoreGroup = -1;      // [추가] 아이패드는 버튼이 6개까지라 점수를 '묶음 → 숫자' 두 번에 고른다. 고른 묶음의 첫 점수 (-1: 묶음 고르는 중)
    static readonly int[][] ScoreGroups = { new[] { 1, 2, 3 }, new[] { 4, 5, 6 }, new[] { 7, 8, 9, 10 } };
    static readonly string[] ScoreGroupLabels = { "1~3 · 조금 아파요", "4~6 · 꽤 아파요", "7~10 · 많이 아파요" };
    static readonly string[] RouteKeywords = { "어덕션", "레그컬", "벤치프레스", "계단", "스텝밀", "스쿼트", "암컬", "풀업", "레그프레스", "체스트", "익스텐션", "랫풀" };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        AttachIfNeeded(SceneManager.GetActiveScene());
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        AttachIfNeeded(scene);
    }

    static void AttachIfNeeded(Scene scene)
    {
        string s = scene.name ?? "";
        // SquatStation·GripStation은 자체 MiriBridge + ExperienceFlow가 담당하므로 건드리지 않는다.
        if (string.Equals(s, "SquatStation", System.StringComparison.OrdinalIgnoreCase)) return;
        if (FindFirstObjectByType<ExperienceFlow>() != null) return;
        if (GameObject.Find("MiriBridge") != null) return;

        bool supported = string.Equals(s, "intro", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(s, "AIGym", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(s, "GXStudio", System.StringComparison.OrdinalIgnoreCase);
        if (!supported) return;

        // firebase_link.js가 SendMessage("MiriBridge", "OnRemote", ...)로 호출하므로 이름을 정확히 MiriBridge로 생성
        var go = new GameObject("MiriBridge");
        go.AddComponent<RemoteBridge>();
        go.AddComponent<GymRemoteController>();
    }

    IEnumerator Start()
    {
        bridge = GetComponent<RemoteBridge>();
        if (bridge == null) yield break;

        bridge.OptionChosen += StopVoiceOnScreenChange; // [추가] 화면을 바꾸기 전에 앞 화면 음성부터 끊는다 (먼저 등록해야 먼저 실행됨)
        bridge.OptionChosen += OnRemoteOption;

        // 씬 내 다른 컴포넌트(DoorSurvey, ExerciseStation 등) Start 완료 후 1프레임 뒤에 첫 UI 발행
        yield return null;

        string s = SceneManager.GetActiveScene().name ?? "";
        if (string.Equals(s, "intro", System.StringComparison.OrdinalIgnoreCase))
            ShowIntro();
        else if (string.Equals(s, "GXStudio", System.StringComparison.OrdinalIgnoreCase))
            ShowGxStudio();
        else
            ShowGymParts();
    }

    void OnDestroy()
    {
        if (bridge == null) return;
        bridge.OptionChosen -= StopVoiceOnScreenChange;
        bridge.OptionChosen -= OnRemoteOption;
    }

    void Update()
    {
        if (bridge == null) return;

        if (view == RemoteView.Intro)
        {
            var popup = GameObject.Find("HowToPopup");
            if (popup != null && popup.activeInHierarchy)
            {
                howToPopup = popup;
                view = RemoteView.HowTo;
                bridge.PublishUi("how_to", "사용 방법 안내", "큰 화면의 안내를 읽어 보세요",
                    new List<RemoteOption> { new RemoteOption("how_to_close", "확인했어요") });
                return;
            }
        }

        // 큰 화면에서 '사용 방법' 창을 마우스로 닫으면 리모컨도 첫 화면으로 돌아간다
        if (view == RemoteView.HowTo && (howToPopup == null || !howToPopup.activeInHierarchy)) { ShowIntro(); return; }
        if (view == RemoteView.Intro || view == RemoteView.GxStudio || view == RemoteView.HowTo || view == RemoteView.None) return;

        // [추가] 큰 화면에서 질문·점수·방법·맨몸 동작을 눌러도 아이패드가 같은 단계를 보이게 맞춘다
        if (DoorSurvey.FlowVersion != lastFlowVersion)
        {
            lastFlowVersion = DoorSurvey.FlowVersion;
            if (DoorSurvey.FlowStage != "" || IsTwoPathView(view) || (DoorSurvey.IsRouteHudOn && !routeActive)) SyncTwoPathView();
            return;
        }

        // 1) 운동 종료 후 유머 생활 도움 팝업이 뜨면 아이패드도 즉시 확인 버튼 화면으로 전환
        bool benefitOpen = WorkoutBenefitPopup.AnyOpen;
        if (benefitOpen && !wasBenefitOpen)
        {
            wasBenefitOpen = true;
            ShowGymBenefit();
            return;
        }
        if (!benefitOpen && wasBenefitOpen)
        {
            wasBenefitOpen = false;
            if (view == RemoteView.GymBenefit) ShowGymHome();
            return;
        }

        // 2) 운동 중 상태 변화 및 실시간 횟수 동기화
        bool inUse = ExerciseStation.InUse;
        if (inUse && !wasInUse)
        {
            wasInUse = true;
            var activeSt = ExerciseStation.ActiveStation;
            if (activeSt != null)
            {
                selectedStation = activeSt;
                selectedMachine = new MachineChoice
                {
                    id = "active",
                    label = ExerciseStation.FriendlyMachineName(activeSt.MachineDisplayName),
                    keyword = activeSt.MachineDisplayName,
                    sub = "빨간 부분이 지금 힘쓰는 근육이에요!"
                };
            }
            ShowGymExercising();
            return;
        }
        if (!inUse && wasInUse)
        {
            wasInUse = false;
            if (!benefitOpen && view == RemoteView.GymExercising)
                ShowGymAtMachine();
            return;
        }

        if (inUse && view == RemoteView.GymExercising)
        {
            var st = ExerciseStation.ActiveStation;
            if (st != null && st.CurrentReps != lastPublishedReps)
            {
                lastPublishedReps = st.CurrentReps;
                bridge.UpdateSub($"빨간 부분이 힘쓰는 근육이에요! ({st.CurrentReps} / {st.TargetReps}회)");
            }
        }

        // 3) 기구 설명 팝업 열림/닫힘을 PC에서 조작한 경우 버튼 문구 동기화
        if (view == RemoteView.GymAtMachine)
        {
            var guide = FindFirstObjectByType<GymTabletGuide>();
            bool guideOpen = guide != null && guide.IsOpen;
            if (guideOpen != wasGuideOpen)
            {
                wasGuideOpen = guideOpen;
                ShowGymAtMachine();
            }
        }
    }

    // [추가] 아이패드 버튼으로 화면이 바뀌면 앞 화면에서 읽던 음성을 바로 끊는다.
    // 새 화면의 안내 음성은 이 다음에 OnRemoteOption에서 다시 나온다.
    // 운동 중 자동 시범 켜기/끄기와 카메라 돌리기는 같은 화면 안의 조작이라 음성을 끊지 않는다.
    void StopVoiceOnScreenChange(string id)
    {
        if (id == "toggle_auto" || id == "rotate_cam") return;
        VoiceGuide.StopAll();
    }

    // ───────── 아이패드 화면 발행 ─────────

    void ShowIntro()
    {
        view = RemoteView.Intro;
        bridge.PublishUi(
            "intro",
            "미리와봄",
            "어르신들의 건강생활을 보다 쉽게",
            IntroOptions());
    }

    // 큰 화면 첫 화면(intro Card)의 버튼과 같은 이름·순서. 의자 버튼(Btn_SquatStation)의 Interactable이 꺼져 있으면 리모컨에도 내지 않는다
    static List<RemoteOption> IntroOptions()
    {
        var options = new List<RemoteOption>
        {
            new RemoteOption("go_gym", "체험 시작하기"),
            new RemoteOption("how_to", "사용 방법 보기"),
        };
        if (!SquatLockedOnIntro()) options.Add(new RemoteOption("go_squat", "의자 앉았다 일어나기"));
        options.Add(new RemoteOption("go_grip", "주먹 꽉 쥐기"));
        return options;
    }

    GameObject howToPopup;

    // 큰 화면의 '사용 방법 보기' 버튼을 그대로 눌러 같은 창(HowToPopup)을 연다
    void ShowHowTo()
    {
        var open = GameObject.Find("사용방법보기");
        var button = open != null ? open.GetComponent<UnityEngine.UI.Button>() : null;
        if (button == null) { ShowIntro(); return; }
        button.onClick.Invoke();
        howToPopup = GameObject.Find("HowToPopup");
        view = RemoteView.HowTo;
        bridge.PublishUi("how_to", "사용 방법 안내", "큰 화면의 안내를 읽어 보세요", // 큰 화면 HowToPopup 제목·버튼과 같은 문구
            new List<RemoteOption> { new RemoteOption("how_to_close", "확인했어요") });
    }

    // HowToPopup의 닫기 버튼(btn)을 눌러 큰 화면과 같은 방식으로 닫는다
    void CloseHowTo()
    {
        if (howToPopup != null && howToPopup.activeInHierarchy)
        {
            UnityEngine.UI.Button close = null;
            foreach (var b in howToPopup.GetComponentsInChildren<UnityEngine.UI.Button>())
                if (b.name == "btn") close = b;
            if (close != null) close.onClick.Invoke();
            else howToPopup.SetActive(false);
        }
        ShowIntro();
    }

    static bool SquatLockedOnIntro()
    {
        var go = GameObject.Find("Btn_SquatStation");
        var button = go != null ? go.GetComponent<UnityEngine.UI.Button>() : null;
        return button != null && !button.interactable;
    }

    void ShowGxStudio()
    {
        view = RemoteView.GxStudio;
        bridge.PublishUi(
            "gx_studio",
            "함께하는 스트레칭 방이에요",
            "큰 화면을 보며 편하게 따라 해 보세요",
            new List<RemoteOption>
            {
                new RemoteOption("go_gym",   "← 헬스장으로 돌아가기"),
                new RemoteOption("go_squat", "의자 앉았다 일어나기"),
                new RemoteOption("go_intro", "메인으로 나가기"),
            });
    }

    // 부위 선택 화면의 의자 버튼. false면 리모컨에 회색 "준비 중"으로 막는다(2026-12-16 시연을 위해 다시 켬).
    // 첫 화면은 intro 씬 Btn_SquatStation의 Interactable을 따른다.
    // (이 컴포넌트는 씬에 없고 코드가 만들어서 인스펙터 대신 여기서 바꾼다)
    static readonly bool SquatReadyOnParts = true;

    void ShowGymParts()
    {
        view = RemoteView.GymParts;
        bridge.PublishUi(
            "gym_parts",
            "어디 운동 기구를 보실래요?",
            "원하는 부위를 눌러 주세요",
            new List<RemoteOption>
            {
                new RemoteOption("part_survey", "맞춤 코스 선택"),
                new RemoteOption("part_upper",  "가슴 · 팔 운동"),
                new RemoteOption("part_back",   "등 · 바른 자세"),
                new RemoteOption("part_legs",   "허벅지 · 무릎"),
                new RemoteOption("part_cardio", "계단 · 숨 차는 체력"),
                SquatReadyOnParts
                    ? new RemoteOption("go_squat",   "의자 앉았다 일어나기")
                    : new RemoteOption("squat_soon", "의자 앉았다 일어나기 (준비 중)"), // 리모컨이 회색으로 막는다
                new RemoteOption("go_grip",     "주먹 꽉 쥐기"),
            });
    }

    // 맞춤 코스 중이면 코스 화면, 아니면 부위 선택 화면으로 돌아간다.
    void ShowGymHome()
    {
        if (routeActive && DoorSurvey.HasRoute) ShowGymRoute();
        else ShowGymParts();
    }

    void ShowGymSurvey()
    {
        view = RemoteView.GymSurvey;
        bridge.PublishUi(
            "gym_survey",
            "오늘 불편한 부위가 있으신가요?",
            "2 / 2 · 몸 상태 체크",
            new List<RemoteOption>
            {
                new RemoteOption("pain_back",  "허리 (숙이기 불편해요)"),
                new RemoteOption("pain_knee",  "무릎 (굽히기 불편해요)"),
                new RemoteOption("pain_arm",   "어깨·팔 (팔을 들기 불편해요)"),
                new RemoteOption("pain_stand", "하체·체력 (오래 서 있기 힘들어요)"),
                new RemoteOption("pain_none",  "불편한 곳 없음 (자유 탐색)"),
                new RemoteOption("back_parts", "← 뒤로"),
            });
    }

    void ShowGymRoute()
    {
        view = RemoteView.GymRoute;
        string step = DoorSurvey.StepName;
        bool isGx = step.Contains("GX");
        selectedMachine = default;
        selectedStation = null;
        foreach (var k in RouteKeywords)
        {
            if (!step.Contains(k)) continue;
            string kw = k == "스텝밀" ? "계단" : k;
            selectedMachine = new MachineChoice { id = "route", label = ExerciseStation.FriendlyMachineName(step), keyword = kw, sub = "" };
            selectedStation = FindStationByKeyword(kw);
            break;
        }

        // 버튼 문구·순서는 큰 화면 왼쪽 위 추천 코스 카드(RouteCard)와 같게 맞춘다
        var opts = new List<RemoteOption>();
        if (!isGx && selectedStation != null) opts.Add(new RemoteOption("start_ex", "이 기구 체험하기"));
        opts.Add(new RemoteOption("route_go", isGx ? "GX룸으로 이동 →" : "기구 앞으로 이동 →"));
        if (DoorSurvey.StepNumber > 1) opts.Add(new RemoteOption("route_prev", "< 이전 단계"));
        if (DoorSurvey.StepNumber < DoorSurvey.StepTotal) opts.Add(new RemoteOption("route_next", "다음 단계 >"));
        opts.Add(new RemoteOption("route_end", "코칭 종료"));

        bridge.PublishUi(
            "gym_route",
            string.IsNullOrEmpty(step) ? "추천 코스" : ExerciseStation.FriendlyMachineName(step),
            $"추천 운동 · {DoorSurvey.StepNumber} / {DoorSurvey.StepTotal}",
            opts);
    }

    void ShowGymMachines(string partId)
    {
        currentPart = partId;
        view = RemoteView.GymMachines;

        MachineChoice[] list;
        string title;
        if (partId == "part_back")
        {
            list = BackMachines;
            title = "등 · 바른 자세 기구";
        }
        else if (partId == "part_legs")
        {
            list = LegMachines;
            title = "허벅지 · 무릎 기구";
        }
        else
        {
            list = UpperMachines;
            title = "가슴 · 팔 기구";
        }

        var opts = new List<RemoteOption>();
        for (int i = 0; i < list.Length; i++)
            opts.Add(new RemoteOption(list[i].id, list[i].label));
        opts.Add(new RemoteOption("back_parts", "← 다른 부위"));

        bridge.PublishUi("gym_machines", title, "구경할 기구를 눌러 주세요", opts);
    }

    void ShowGymAtMachine()
    {
        view = RemoteView.GymAtMachine;
        var guide = FindFirstObjectByType<GymTabletGuide>();
        wasGuideOpen = guide != null && guide.IsOpen;

        var opts = new List<RemoteOption>
        {
            new RemoteOption("start_ex",      "이 기구 체험하기"),
            new RemoteOption("toggle_guide",  wasGuideOpen ? "기구 안내 닫기" : "기구 안내 (G)"),
            new RemoteOption("back_machines", "← 다른 기구 고르기"),
            new RemoteOption("back_parts",    "← 부위 다시 고르기"),
        };
        if (routeActive)
        {
            opts.RemoveRange(2, 2);
            opts.Add(new RemoteOption("route_show", "← 추천 코스로 돌아가기"));
        }

        bridge.PublishUi(
            "gym_at_machine",
            selectedMachine.label ?? "운동 기구",
            string.IsNullOrEmpty(selectedMachine.sub) ? "큰 화면에서 기구를 확인해 보세요" : selectedMachine.sub,
            opts);
    }

    void ShowGymExercising()
    {
        view = RemoteView.GymExercising;
        var st = ExerciseStation.ActiveStation;
        bool autoOn = st != null && st.AutoDemoMode;
        int cur = st != null ? st.CurrentReps : 0;
        int tgt = st != null ? st.TargetReps : 10;
        lastPublishedReps = cur;

        bridge.PublishUi(
            "gym_exercising",
            $"{(selectedMachine.label ?? "기구")} 체험 중",
            $"빨간 부분이 힘쓰는 근육이에요! ({cur} / {tgt}회)",
            new List<RemoteOption>
            {
                new RemoteOption("toggle_auto", autoOn ? "잠시 멈추기" : "계속 움직이기"),
                new RemoteOption("rotate_cam",  "다른 각도 보기"),
                new RemoteOption("stop_ex",     "운동 그만하기 (ESC)"),
            });
    }

    void ShowGymBenefit()
    {
        view = RemoteView.GymBenefit;
        bridge.PublishUi(
            "gym_benefit",
            "운동 완료! 수고하셨어요 🎉",
            "큰 화면의 재미있는 효과를 확인해 보세요",
            new List<RemoteOption>
            {
                new RemoteOption("close_benefit", "계속 둘러보기"),
                new RemoteOption("go_squat",      "의자 앉았다 일어나기"),
            });
    }

    // ───────── 아이패드 버튼 입력 처리 ─────────

    void OnRemoteOption(string id)
    {
        // [추가] 통증 점수: score_N (0~10) / sgroup_N (묶음 고르기) / sgroup_back (묶음으로 돌아가기)
        if (id.StartsWith("score_") && int.TryParse(id.Substring(6), out int score))
        {
            DoorSurvey.RemoteScore(score);
            SyncTwoPathView();
            return;
        }
        if (id.StartsWith("sgroup_") && int.TryParse(id.Substring(7), out int group))
        {
            scoreGroup = Mathf.Clamp(group, 0, ScoreGroups.Length - 1);
            PublishScoreView();
            return;
        }
        if (id == "sgroup_back") { scoreGroup = -1; PublishScoreView(); return; }

        switch (id)
        {
            case "go_gym":
                WorkoutBenefitPopup.CloseIfOpen();
                SceneManager.LoadScene("AIGym");
                return;
            case "go_squat":
                if (SquatLockedOnIntro()) return;
                WorkoutBenefitPopup.CloseIfOpen();
                if (ExerciseStation.ActiveStation != null) ExerciseStation.ActiveStation.StopFromRemote();
                SceneManager.LoadScene("SquatStation");
                return;
            case "squat_soon":
                ShowGymParts(); // 준비 중 버튼: 옛 리모컨이 눌러도 화면을 다시 보내 잠금만 푼다
                return;
            case "go_grip":
                WorkoutBenefitPopup.CloseIfOpen();
                if (ExerciseStation.ActiveStation != null) ExerciseStation.ActiveStation.StopFromRemote();
                SceneManager.LoadScene("GripStation");
                return;
            case "how_to":
                ShowHowTo();
                return;
            case "how_to_close":
                CloseHowTo();
                return;
            case "go_intro":
                WorkoutBenefitPopup.CloseIfOpen();
                SceneManager.LoadScene("intro");
                return;
            case "part_upper":
            case "part_back":
            case "part_legs":
                DismissOnboardingIfNeeded();
                ShowGymMachines(id);
                return;
            case "part_cardio":
                DismissOnboardingIfNeeded();
                currentPart = "part_cardio";
                MoveToMachineChoice(CardioMachine);
                return;
            case "back_parts":
                CloseTabletIfOpen();
                routeActive = false;
                ShowGymParts();
                return;
            case "back_machines":
                CloseTabletIfOpen();
                if (currentPart == "part_cardio") ShowGymParts();
                else ShowGymMachines(currentPart);
                return;
            case "start_ex":
                CloseTabletIfOpen();
                DismissOnboardingIfNeeded();
                if (selectedStation == null) selectedStation = FindStationByKeyword(selectedMachine.keyword);
                if (selectedStation != null)
                {
                    selectedStation.StartFromRemote();
                    wasInUse = true;
                    ShowGymExercising();
                }
                else
                {
                    ShowGymAtMachine();
                }
                return;
            case "toggle_guide":
                ToggleGuideForSelected();
                ShowGymAtMachine();
                return;
            case "toggle_auto":
                if (ExerciseStation.ActiveStation != null)
                {
                    ExerciseStation.ActiveStation.AutoDemoMode = !ExerciseStation.ActiveStation.AutoDemoMode;
                    ShowGymExercising();
                }
                else
                {
                    ShowGymAtMachine();
                }
                return;
            case "rotate_cam":
                if (ExerciseStation.ActiveStation != null)
                {
                    ExerciseStation.ActiveStation.RotateCameraFromRemote(55f);
                    ShowGymExercising();
                }
                return;
            case "stop_ex":
                if (ExerciseStation.ActiveStation != null)
                {
                    ExerciseStation.ActiveStation.StopFromRemote();
                    wasInUse = false;
                    if (WorkoutBenefitPopup.AnyOpen)
                    {
                        wasBenefitOpen = true;
                        ShowGymBenefit();
                    }
                    else
                    {
                        ShowGymAtMachine();
                    }
                }
                else
                {
                    ShowGymHome();
                }
                return;
            case "close_benefit":
                WorkoutBenefitPopup.CloseIfOpen();
                wasBenefitOpen = false;
                ShowGymHome();
                return;
            case "part_survey":
                DismissOnboardingIfNeeded();
                ShowGymSurvey();
                return;
            // [수정] 불편 부위 → (병원 신호 → 통증 점수) → 기구/맨몸 두 갈래. 두 갈래가 꺼져 있으면 예전처럼 바로 코스 시작
            case "pain_back": BeginPain("허리를 숙이기 불편해요"); return;
            case "pain_knee": BeginPain("무릎을 굽히기 불편해요"); return;
            case "pain_arm": BeginPain("팔을 들어올리기 불편해요"); return;
            case "pain_stand": BeginPain("오래 서 있기 힘들어요"); return;
            case "rf_yes": DoorSurvey.RemoteRedFlag(true); SyncTwoPathView(); return;
            case "rf_no": DoorSurvey.RemoteRedFlag(false); SyncTwoPathView(); return;
            case "check_back": DoorSurvey.RemoteCheckBack(); SyncTwoPathView(); return;
            case "path_machine":
                DoorSurvey.RemoteEquipment();
                routeActive = DoorSurvey.HasRoute;
                if (routeActive) ShowGymRoute(); else ShowGymParts();
                lastFlowVersion = DoorSurvey.FlowVersion;
                return;
            case "path_body": DoorSurvey.RemoteBodyweight(); SyncTwoPathView(); return;
            case "flow_back": DoorSurvey.RemoteBack(); lastFlowVersion = DoorSurvey.FlowVersion; ShowGymSurvey(); return;
            case "doc_browse": DoorSurvey.RemoteDoctorBrowse(); lastFlowVersion = DoorSurvey.FlowVersion; ShowGymParts(); return;
            case "home_coach": DoorSurvey.RemoteHomeCoach(); SyncTwoPathView(); return;
            case "home_stop": DoorSurvey.RemoteHomeStop(); SyncTwoPathView(); return;
            case "home_next": DoorSurvey.RemoteHomeNext(); SyncTwoPathView(); return;
            case "home_end": DoorSurvey.RemoteHomeEnd(); lastFlowVersion = DoorSurvey.FlowVersion; ShowGymParts(); return;
            case "pain_none": ShowGymParts(); return; // 큰 화면과 같이 코스 없이 자유 탐색
            case "route_show":
                CloseTabletIfOpen();
                ShowGymRoute();
                return;
            case "route_next":
                DoorSurvey.RouteNext();
                ShowGymRoute();
                return;
            case "route_prev":
                DoorSurvey.RoutePrev();
                ShowGymRoute();
                return;
            case "route_go":
                DoorSurvey.RouteGo();
                ShowGymRoute();
                return;
            case "route_end":
                routeActive = false;
                DoorSurvey.RouteEnd();
                ShowGymParts();
                return;
        }

        // 개별 기구 선택 ID 처리
        if (TryFindChoice(id, out var choice))
        {
            MoveToMachineChoice(choice);
        }
    }

    static bool TryFindChoice(string id, out MachineChoice result)
    {
        foreach (var c in UpperMachines) if (c.id == id) { result = c; return true; }
        foreach (var c in BackMachines) if (c.id == id) { result = c; return true; }
        foreach (var c in LegMachines) if (c.id == id) { result = c; return true; }
        if (CardioMachine.id == id) { result = CardioMachine; return true; }
        result = default;
        return false;
    }

    void MoveToMachineChoice(MachineChoice choice)
    {
        DismissOnboardingIfNeeded();
        CloseTabletIfOpen();
        WorkoutBenefitPopup.CloseIfOpen();

        selectedMachine = choice;
        selectedStation = FindStationByKeyword(choice.keyword);

        if (selectedStation != null)
        {
            TeleportPlayerToStation(selectedStation);
        }

        ShowGymAtMachine();
    }

    // [추가] 두 갈래 흐름 시작 (DoorSurvey.TwoPath.cs). DoorSurvey가 없거나 두 갈래가 꺼져 있으면 예전 동작
    void BeginPain(string pain)
    {
        if (!DoorSurvey.BeginTwoPathFor(pain)) { StartRoute(pain); return; }
        SyncTwoPathView();
    }

    static bool IsTwoPathView(RemoteView v) =>
        v == RemoteView.GymRedFlag || v == RemoteView.GymScore || v == RemoteView.GymPath || v == RemoteView.GymDoctor || v == RemoteView.GymHome;

    // [추가] 통증 점수 화면 (운동 전 / 운동 중 다시 묻기). 버튼이 6개까지라 '묶음 → 숫자' 두 번에 고른다
    void PublishScoreView()
    {
        bool check = DoorSurvey.FlowStage == "home_check";
        string title = check
            ? (DoorSurvey.CheckFromStop ? "멈추셨어요. 지금 얼마나 아프세요?" : "아까보다 더 아파요?")
            : $"{PainPathPlanner.Josa(DoorSurvey.PartName, "이", "가")} 지금 얼마나 아프세요?";
        string sub = (check ? $"처음에는 {DoorSurvey.StartScore}점이었어요 · " : "0은 안 아파요, 10은 참기 힘들어요 · ") + DoorSurvey.NotDiagnosis;
        string backId = check ? "check_back" : "flow_back";
        string backLabel = check ? "← 동작으로 돌아가기" : "← 다시 고르기";
        var opts = new List<RemoteOption>();
        if (scoreGroup < 0)
        {
            opts.Add(new RemoteOption("score_0", "0 · 안 아파요"));
            for (int g = 0; g < ScoreGroups.Length; g++) opts.Add(new RemoteOption($"sgroup_{g}", ScoreGroupLabels[g]));
            opts.Add(new RemoteOption(backId, backLabel));
        }
        else
        {
            foreach (int n in ScoreGroups[scoreGroup]) opts.Add(new RemoteOption($"score_{n}", $"{n}점"));
            opts.Add(new RemoteOption("sgroup_back", "← 묶음 다시 고르기"));
        }
        bridge.PublishUi(check ? "gym_check" : "gym_score", title, sub, opts);
    }

    // DoorSurvey.FlowStage에 맞는 화면을 아이패드에 띄운다
    void SyncTwoPathView()
    {
        lastFlowVersion = DoorSurvey.FlowVersion;
        scoreGroup = -1;
        switch (DoorSurvey.FlowStage)
        {
            case "redflag":
                {
                    view = RemoteView.GymRedFlag;
                    var qs = PainPathPlanner.RedFlagQuestions;
                    int i = Mathf.Clamp(DoorSurvey.RedFlagIndex, 0, qs.Length - 1);
                    bridge.PublishUi("gym_redflag", qs[i].Replace("\n", " "),
                        $"{i + 1} / {qs.Length} · 운동 전에 꼭 확인하는 질문이에요 · {DoorSurvey.NotDiagnosis}",
                        new List<RemoteOption>
                        {
                        new RemoteOption("rf_yes",    "예"),
                        new RemoteOption("rf_no",     "아니요"),
                        new RemoteOption("flow_back", "← 다시 고르기"),
                        });
                    return;
                }
            case "score":
            case "home_check":
                view = RemoteView.GymScore;
                PublishScoreView();
                return;
            case "path":
                view = RemoteView.GymPath;
                bridge.PublishUi("gym_path", "방법이 두 가지 있어요", DoorSurvey.PathSub.Replace("\n", " "),
                    new List<RemoteOption>
                    {
                        new RemoteOption("path_machine", "기구로 해 보기 (미리보기)"),
                        new RemoteOption("path_body",    "맨몸으로 해 보기 (카메라)"),
                        new RemoteOption("flow_back",    "← 다시 고르기"),
                    });
                return;
            case "doctor":
                {
                    view = RemoteView.GymDoctor;
                    var opts = new List<RemoteOption>
                {
                    new RemoteOption("doc_browse", DoorSurvey.DoctorAllowsBack ? "기구 구경만 하기" : "기구 구경하기"),
                };
                    if (DoorSurvey.DoctorAllowsBack) opts.Add(new RemoteOption("flow_back", "← 다시 고르기"));
                    bridge.PublishUi("gym_doctor", DoorSurvey.DoctorTitle, DoorSurvey.DoctorSub.Replace("\n", " "), opts);
                    return;
                }
            case "home":
                {
                    view = RemoteView.GymHome;
                    var opts = new List<RemoteOption>
                {
                    new RemoteOption("home_coach", DoorSurvey.CurrentHomeHasCamera ? "카메라로 따라 하기" : "카메라 코칭 (준비 중)"),
                    new RemoteOption("home_stop", "불편하면 멈추기"),
                    new RemoteOption("home_next", DoorSurvey.HomeNextLabel),
                    new RemoteOption("home_end", "그만하기"),
                };
                    string sub = $"맨몸 운동 · {DoorSurvey.HomeNumber} / {DoorSurvey.HomeTotal} · {DoorSurvey.CurrentHomeCaution}";
                    if (!string.IsNullOrEmpty(DoorSurvey.HomeMessage)) sub = DoorSurvey.HomeMessage + " · " + sub;
                    bridge.PublishUi("gym_home", DoorSurvey.CurrentHomeName, sub, opts);
                    return;
                }
            case "home_done":
                view = RemoteView.GymHome;
                bridge.PublishUi("gym_home", "맨몸 운동 완료!",
                    string.IsNullOrEmpty(DoorSurvey.HomeMessage) ? "오늘 동작을 모두 따라 하셨어요" : DoorSurvey.HomeMessage,
                    new List<RemoteOption> { new RemoteOption("home_end", "처음으로") });
                return;
            default:
                // 두 갈래가 끝났다: 기구 코스를 시작했으면 코스 화면, 아니면 부위 선택
                if (DoorSurvey.HasRoute && DoorSurvey.ChosenPath == PainPathPlanner.Path.Equipment && DoorSurvey.IsRouteHudOn)
                {
                    routeActive = true;
                    ShowGymRoute();
                }
                else if (IsTwoPathView(view)) ShowGymParts();
                return;
        }
    }

    void StartRoute(string pain)
    {
        if (!DoorSurvey.StartRouteFor(pain)) { ShowGymParts(); return; }
        routeActive = true;
        ShowGymRoute();
    }

    void DismissOnboardingIfNeeded()
    {
        if (routeActive) return; // 맞춤 코스 안내를 자유 탐색으로 덮어쓰지 않는다
        var survey = FindFirstObjectByType<DoorSurvey>();
        if (survey != null && survey.gameObject.activeInHierarchy)
        {
            survey.StartFreeExplore();
        }
    }

    void CloseTabletIfOpen()
    {
        var guide = FindFirstObjectByType<GymTabletGuide>();
        if (guide != null && guide.IsOpen) guide.CloseTablet();
    }

    void ToggleGuideForSelected()
    {
        var guide = FindFirstObjectByType<GymTabletGuide>();
        if (guide == null) return;
        if (guide.IsOpen)
            guide.CloseTablet();
        else if (!guide.OpenMachineByKeyword(selectedMachine.keyword))
            guide.OpenTablet();
    }

    static ExerciseStation FindStationByKeyword(string kw)
    {
        if (string.IsNullOrEmpty(kw)) return null;
        var stations = FindObjectsByType<ExerciseStation>(FindObjectsSortMode.None);
        foreach (var st in stations)
        {
            if (st == null || !st.enabled) continue;
            string goName = st.gameObject.name;
            bool hit = st.MachineDisplayName.Contains(kw)
                || (kw == "어덕션" && goName.Contains("HipAdduction"))
                || (kw == "레그컬" && goName.Contains("LyingLegCurl"))
                || (kw == "벤치프레스" && goName.Contains("BenchPress"))
                || (kw == "계단" && goName.Contains("StairClimber"))
                || (kw == "스쿼트" && goName.Contains("VSquat"))
                || (kw == "암컬" && goName.Contains("ArmCurl"))
                || (kw == "풀업" && goName.Contains("PullUp"))
                || (kw == "레그프레스" && goName.Contains("PowerLegPress"))
                || (kw == "체스트" && goName.Contains("ChestPress"))
                || (kw == "랫풀" && goName.Contains("LatPulldown"))
                || (kw == "익스텐션" && goName.Contains("LegExtension"));
            if (hit) return st;
        }
        return null;
    }

    static void TeleportPlayerToStation(ExerciseStation st)
    {
        var playerGo = GameObject.FindGameObjectWithTag("Player");
        if (playerGo == null || st == null) return;

        st.GetViewpoint(out var pos, out var yaw);

        var cc = playerGo.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        playerGo.transform.position = new Vector3(pos.x, playerGo.transform.position.y, pos.z);
        playerGo.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        if (cc != null) cc.enabled = true;
    }
}
