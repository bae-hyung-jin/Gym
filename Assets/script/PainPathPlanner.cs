using System.Collections.Generic;

// [추가] 불편 부위 → 두 갈래(기구 미리보기 / 맨몸 카메라 코칭) 흐름에 쓰는 순수 데이터와 규칙.
// Unity 화면 코드와 분리해 두어서, 규칙만 바꿀 때는 이 파일만 보면 된다.
// 근거: '기구 11종 시범 애니메이션 설계표'(기구별 집 시범 동작, 불편 부위별 주의)와 기존 DoorSurvey.BuildRoute 제외 규칙.
public static class PainPathPlanner
{
    // 0~10점 통증 점수(NRS) 구간. 경계값은 DoorSurvey 인스펙터에서 바꾼다 (기본 0~3 / 4~6 / 7~10)
    //   Mild: 두 갈래 그대로 · Moderate: 맨몸은 앉아서 하는 쉬운 동작만 · Severe: 운동 대신 병원 안내
    public enum PainBand { None, Mild, Moderate, Severe }
    public enum Path { None, Equipment, Bodyweight } // 기구(시뮬레이터 미리보기) / 맨몸(카메라 코칭)

    // 집에서 따라 할 맨몸 동작 하나
    public class HomeMove
    {
        public string id;           // 시범 영상 파일 이름에도 쓴다: StreamingAssets/HomeDemo/{id}.mp4
        public string machine;      // 원래 기구 이름 (헬스장 쉬운 이름)
        public string[] keywords;   // DoorSurvey 추천 단계 문자열에서 찾을 단어 (앞에 있는 것부터 검사)
        public string name;         // 어르신께 보이는 동작 이름
        public bool standing;       // 서서 하는 동작인지 (오래 서 있기 힘든 분은 앉은 동작으로 바꿈)
        public string props;        // 준비물
        public string howTo;        // 한 줄 따라 하기 안내
        public string cameraScene;  // 카메라 코칭이 이미 있는 동작이면 그 씬 이름. 비어 있으면 아직 코칭 없음
        public string easierId;     // 더 아파졌거나 '불편하면 멈추기'를 눌렀을 때 바꿀 더 쉬운 동작. 비어 있으면 쉬기
    }

    // 설계표 1~11번 순서. keywords는 겹치는 단어가 있어 순서가 중요하다 ("레그프레스"를 "스쿼트"보다 먼저 검사).
    public static readonly HomeMove[] Moves =
    {
        new HomeMove { id = "leg_ext",  machine = "레그 익스텐션", keywords = new[] { "익스텐션" },
            name = "의자에 앉아 다리 펴기", standing = false, props = "의자",
            howTo = "등받이에 기대고 한쪽 다리씩 천천히 펴세요", easierId = "" },
        new HomeMove { id = "arm_curl", machine = "암컬 머신", keywords = new[] { "암컬" },
            name = "앉아서 팔꿈치 굽히기", standing = false, props = "의자, 물병 2개",
            howTo = "팔꿈치를 몸 옆에 붙이고 물병을 어깨 앞까지 올리세요", easierId = "" },
        new HomeMove { id = "chest",    machine = "체스트프레스", keywords = new[] { "체스트" },
            name = "앉아서 양손 앞으로 밀기", standing = false, props = "의자",
            howTo = "가슴 앞에서 양손을 앞으로 밀고, 팔꿈치는 끝까지 펴지 마세요", easierId = "arm_curl" },
        new HomeMove { id = "adduct",   machine = "힙 어덕션", keywords = new[] { "어덕션" },
            name = "무릎 사이 쿠션 조이기", standing = false, props = "의자, 쿠션",
            howTo = "무릎 사이 쿠션을 천천히 조였다 풀어 주세요", easierId = "" },
        new HomeMove { id = "lat",      machine = "랫풀다운", keywords = new[] { "랫풀" },
            name = "수건 위에서 아래로 당기기", standing = false, props = "의자, 수건",
            howTo = "수건을 넓게 잡고 가슴 위쪽까지 내리세요. 허리는 젖히지 마세요", easierId = "pullup" },
        new HomeMove { id = "leg_curl", machine = "라잉 레그컬", keywords = new[] { "레그컬" },
            name = "의자 잡고 뒤꿈치 접기", standing = true, props = "의자",
            howTo = "의자 등받이를 잡고 한쪽 뒤꿈치를 엉덩이 쪽으로 접으세요", easierId = "leg_ext" },
        new HomeMove { id = "chair_stand", machine = "파워 레그프레스", keywords = new[] { "레그프레스" },
            name = "의자 앉았다 일어나기", standing = false, props = "의자",
            howTo = "의자에 앉았다가 천천히 일어서세요", cameraScene = "SquatStation", easierId = "leg_ext" },
        new HomeMove { id = "half_squat", machine = "V-스쿼트", keywords = new[] { "스쿼트" },
            name = "의자 잡고 반만 앉기", standing = true, props = "의자",
            howTo = "의자를 잡고 엉덩이를 뒤로 빼며 반만 앉으세요", easierId = "leg_ext" },
        new HomeMove { id = "wall_push", machine = "벤치프레스", keywords = new[] { "벤치프레스" },
            name = "벽 밀기", standing = true, props = "벽",
            howTo = "벽에서 한 걸음 떨어져 손을 짚고 팔꿈치를 천천히 굽히세요", easierId = "chest" },
        new HomeMove { id = "knee_raise", machine = "천국의 계단", keywords = new[] { "계단", "스텝밀" },
            name = "의자 잡고 제자리 무릎 들기", standing = true, props = "의자",
            howTo = "의자를 잡고 좌우 번갈아 무릎을 들어요. 숨이 차면 쉬세요", easierId = "leg_ext" },
        new HomeMove { id = "pullup",   machine = "풀업바", keywords = new[] { "풀업" },
            name = "수건 몸쪽으로 당기기", standing = false, props = "의자, 수건",
            howTo = "앞으로 뻗은 수건을 배 쪽으로 당기며 가슴을 펴세요", easierId = "arm_curl" },
        // GX룸 단계는 기구가 아니라 스트레칭이라 따로 둔다
        new HomeMove { id = "stretch",  machine = "GX룸", keywords = new[] { "GX" },
            name = "의자 스트레칭", standing = false, props = "의자",
            howTo = "의자에 앉아 목, 어깨, 허리를 천천히 풀어 주세요", easierId = "" },
    };

    // 운동 전에 묻는 '바로 병원으로' 신호. 하나라도 "예"면 점수와 상관없이 운동을 추천하지 않는다.
    // 진단이 아니라 안내용 질문이다. 화면에는 늘 "진단이 아니에요"를 같이 보여 준다.
    public static readonly string[] RedFlagQuestions =
    {
        "팔이나 다리가 저리거나\n힘이 빠지나요?",
        "넘어지거나 부딪친 뒤에\n아프기 시작했나요?",
        "쉬고 있어도, 밤에도\n계속 아픈가요?",
    };

    public static PainBand BandFor(int score, int mildMax, int seatedMax)
    {
        if (score < 0) return PainBand.None;
        if (score <= mildMax) return PainBand.Mild;
        if (score <= seatedMax) return PainBand.Moderate;
        return PainBand.Severe;
    }

    // 점수 아래에 붙이는 쉬운 말 (짝수 점수에만 붙인다. 홀수는 빈 문자열)
    public static string ScoreWord(int score) => score switch
    {
        0 => "안 아파요",
        2 => "조금",
        4 => "좀 아파요",
        6 => "꽤 아파요",
        8 => "많이 아파요",
        10 => "참기 힘들어요",
        _ => "",
    };

    // 운동 중 다시 물은 점수가 처음보다 limit점 이상 올랐는지
    public static bool Rose(int startScore, int nowScore, int limit) =>
        startScore >= 0 && nowScore >= 0 && nowScore - startScore >= limit;

    // [연결 안 됨] 미디어파이프 보조 신호: 반복마다 잰 동작 범위(예: 무릎 각도 변화량)가
    // 처음 몇 회 평균보다 크게 줄면 true. 통증을 재는 게 아니라 "괜찮으세요?"를 띄울지 정하는 데만 쓴다.
    // 사용 예: if (PainPathPlanner.RangeDropped(firstAvgDeg, thisRepDeg)) DoorSurvey.AskAreYouOk();
    public static bool RangeDropped(float baselineRange, float currentRange, float keepRatio = 0.6f) =>
        baselineRange > 1f && currentRange < baselineRange * keepRatio;

    public static HomeMove FindById(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (var m in Moves) if (m.id == id) return m;
        return null;
    }

    // DoorSurvey 추천 단계 문자열(예: "체스트프레스 (등받이 밀착)")에서 맨몸 동작을 찾는다
    public static HomeMove FromRouteStep(string step)
    {
        if (string.IsNullOrEmpty(step)) return null;
        foreach (var m in Moves)
            foreach (var k in m.keywords)
                if (step.Contains(k)) return m;
        return null;
    }

    // 설문 문구(여러 개면 쉼표로 이어짐)에서 불편 부위 판별 — DoorSurvey.BuildRoute와 같은 기준
    public static bool Back(string s) => s != null && s.Contains("허리");
    public static bool Knee(string s) => s != null && s.Contains("무릎");
    public static bool Arm(string s) => s != null && (s.Contains("어깨") || s.Contains("팔"));
    public static bool Stand(string s) => s != null && (s.Contains("하체") || s.Contains("서 있기"));

    // 화면 제목에 쓸 짧은 부위 이름. 예: "허리", "허리와 무릎"
    public static string PartLabel(string summary)
    {
        var parts = new List<string>();
        if (Back(summary)) parts.Add("허리");
        if (Knee(summary)) parts.Add("무릎");
        if (Arm(summary)) parts.Add("어깨·팔");
        if (Stand(summary)) parts.Add("다리 힘");
        if (parts.Count == 0) return "불편한 곳";
        if (parts.Count == 1) return parts[0];
        return string.Join(", ", parts.GetRange(0, parts.Count - 1)) + "와 " + parts[parts.Count - 1];
    }

    // 받침 유무에 맞춘 조사. 예: Josa("허리", "이", "가") → "허리가", Josa("무릎", "을", "를") → "무릎을"
    public static string Josa(string word, string withBatchim, string withoutBatchim)
    {
        if (string.IsNullOrEmpty(word)) return word;
        char last = word[word.Length - 1];
        bool batchim = last >= '가' && last <= '힣' && (last - '가') % 28 != 0;
        return word + (batchim ? withBatchim : withoutBatchim);
    }

    // 앉아서 하는 쉬운 동작인지 (통증 점수가 중간 구간일 때 이것만 남긴다). 앉았다 일어나기는 일어서야 해서 뺀다
    public static bool IsEasySeated(HomeMove m) => m != null && !m.standing && m.id != "chair_stand";

    // 이 불편에서 빼야 하는 동작이면 true (설계표 '불편 부위별 주의' + DoorSurvey 제외 규칙)
    // seatedOnly: 통증 점수가 중간 구간이라 앉아서 하는 쉬운 동작만 남길 때
    public static bool IsUnsafe(HomeMove m, string summary, bool seatedOnly = false)
    {
        if (m == null) return true;
        if (seatedOnly && !IsEasySeated(m)) return true;
        // 허리: 상체를 숙이는 앉았다 일어나기·반만 앉기는 뺀다
        if (Back(summary) && (m.id == "chair_stand" || m.id == "half_squat")) return true;
        // 무릎: 무릎을 깊게 굽히는 반만 앉기는 뺀다 (앉았다 일어나기는 SquatCounter 완화 모드가 있어 남김)
        if (Knee(summary) && m.id == "half_squat") return true;
        // 어깨·팔: 팔을 머리 위로 드는 수건 당기기(위에서 아래)는 뺀다 — 낮은 시작 버전은 설계표 후속 작업
        if (Arm(summary) && m.id == "lat") return true;
        // 오래 서 있기 힘듦: 서서 하는 동작은 전부 앉은 동작으로 바꾼다
        if (Stand(summary) && m.standing) return true;
        return false;
    }

    // 동작별 주의 한 줄 (해당 없으면 빈 문자열)
    public static string Caution(HomeMove m, string summary)
    {
        if (m == null) return "";
        if (Knee(summary) && (m.id == "chair_stand" || m.id == "leg_curl" || m.id == "knee_raise"))
            return "무릎은 편한 만큼만 굽히세요";
        if (Back(summary) && !m.standing)
            return "등받이에 허리를 붙이고 하세요";
        if (Arm(summary) && (m.id == "chest" || m.id == "wall_push" || m.id == "pullup"))
            return "팔은 가슴 높이까지만 쓰세요";
        if (m.standing)
            return "꼭 의자를 잡고 하세요";
        return "아프면 바로 멈추세요";
    }

    // 불편하지 않은 더 쉬운 동작을 찾는다. 없으면 null (그때는 쉬기 안내)
    public static HomeMove Easier(HomeMove m, string summary, bool seatedOnly = false)
    {
        var seen = new HashSet<string>();
        var cur = m;
        while (cur != null && !string.IsNullOrEmpty(cur.easierId) && seen.Add(cur.id))
        {
            var next = FindById(cur.easierId);
            if (next != null && !IsUnsafe(next, summary, seatedOnly)) return next;
            cur = next;
        }
        return null;
    }

    // 기구 코스(DoorSurvey.BuildRoute 결과)를 같은 순서의 맨몸 동작 목록으로 바꾼다.
    // 위험한 동작은 더 쉬운 동작으로 바꾸고, 같은 동작이 두 번 나오면 한 번만 남긴다.
    public static List<HomeMove> BuildBodyweightPlan(IEnumerable<string> routeSteps, string summary, bool seatedOnly = false)
    {
        var plan = new List<HomeMove>();
        var used = new HashSet<string>();
        if (routeSteps == null) return plan;
        foreach (var step in routeSteps)
        {
            var m = FromRouteStep(step);
            if (m == null) continue;
            if (IsUnsafe(m, summary, seatedOnly)) m = Easier(m, summary, seatedOnly);
            if (m == null || !used.Add(m.id)) continue;
            plan.Add(m);
        }
        return plan;
    }

    // 시범 영상 파일 경로 (StreamingAssets 기준 상대 경로). 영상이 아직 없으면 재생 실패 → 화면에 '준비 중' 표시
    public static string DemoFile(HomeMove m) => m == null ? "" : $"HomeDemo/{m.id}.mp4";
}
