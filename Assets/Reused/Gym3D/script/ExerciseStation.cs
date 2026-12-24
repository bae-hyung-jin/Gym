using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 기구 가까이에서 E를 누르면 플레이어가 의자에 앉아 직접 운동한다.
// 씬에 배치된 ExerciseCanvas(힘 강도 게이지·우측 하단 버튼·상단 슬림 HUD)를 제어한다.
public class ExerciseStation : MonoBehaviour
{
    [SerializeField] Font font;
    [SerializeField] FPSController player;
    [SerializeField] Animator machine;       // "Scene" 상태가 있는 기구 애니메이션
    [SerializeField] Transform seatPoint;    // 기구 기준 위치
    [SerializeField] Transform facing;       // 이 오브젝트의 앞쪽(+Z)을 보고 앉는다
    [SerializeField] TrainerAppear trainer;
    [SerializeField] string machineName = "랫풀다운";
    [SerializeField] float useRange = 2.6f;
    [SerializeField] float exitDistance = 2.2f;          // [추가] 운동 종료 시 기구 콜라이더 바깥으로 안전하게 내리는 거리
    [SerializeField] float pullSpeed = 1.4f; // 1초에 바가 움직이는 비율
    [SerializeField] PlayerSeatPose pose;                // 앉은 자세와 손 IK (클립 미사용 시에만)
    [SerializeField] string machineAnimState = "Scene";  // 기구 Animator 상태 이름 (기본 Scene)
    [SerializeField] string playerAnimState = "";        // 보미오 Animator 상태 이름
    [SerializeField] Vector3 hipsOffsetLocal;            // 기구 로컬 기준 보미오 골반 미세 오프셋
    [SerializeField] float camDistance = 4.4f;
    [SerializeField] float camYawOffset = 0f;          // [추가] 카메라 수평 회전 보정(풀업바처럼 반대 방향 기구용)
    [SerializeField] float fullPullTime = 0.5f;          // 클립에서 최대 수축 시점(0~1)
    [SerializeField] int targetReps = 10;                // 목표 횟수

    [Header("▼ [씬 캔버스 UI 연결] 05_UI/ExerciseCanvas 안의 오브젝트")]
    [SerializeField] GameObject promptBanner;       // [추가] 기구 앞 "E : 운동하기" 둥근 배너
    [SerializeField] Text promptLabel;              // [추가] 배너 문구 텍스트
    [SerializeField] GameObject exerciseHudRoot;    // [추가] 운동 중 전체 HUD 루트
    [SerializeField] Text hudTitleText;             // [추가] 상단 카드 제목 ("체스트프레스 · 1 / 10회")
    [SerializeField] Text hudSubText;               // [추가] 상단 카드 보조 안내 문구
    [SerializeField] Image strengthFill;            // [추가] 왼쪽 세로 힘 강도 게이지 채움 바
    [SerializeField] Text strengthValueText;        // [추가] 왼쪽 게이지 하단 퍼센트("78%" / "최대!")
    [SerializeField] Button pullButton;             // [추가] 오른쪽 하단 '꾹 누르기' 버튼
    [SerializeField] Text pullButtonLabel;          // [추가] 버튼 안 동작 문구("밀기"/"당기기"/"펴기")
    [SerializeField] Button stopButton;             // [추가] 오른쪽 하단 '운동 그만하기' 버튼

    [Header("▼ [기구 설명 카드 UI 연결] 05_UI/ExerciseCanvas/MachineInfoCard")]
    [SerializeField] GameObject infoCardRoot;       // [추가] 기구 접근 시 표시할 씬 UI 설명 카드 루트 (에디터에서 자유 편집)
    [SerializeField] Text infoTitleText;            // [추가] 카드 제목 텍스트
    [SerializeField] Text infoPartText;             // [추가] 운동 부위 텍스트
    [SerializeField] Text infoHowToText;            // [추가] 사용법 텍스트
    [SerializeField] Text infoCautionText;          // [추가] 안전 팁 텍스트

    [Header("▼ [기구 설명 (인스펙터에서 자유 수정 — 비우면 기본 설명 자동 사용)]")]
    [SerializeField] string customTargetPart;       // [추가] 인스펙터에서 직접 적을 운동 부위
    [TextArea(2, 3), SerializeField] string customHowToUse;  // [추가] 인스펙터에서 직접 적을 사용법
    [TextArea(2, 3), SerializeField] string customSafetyTip; // [추가] 인스펙터에서 직접 적을 안전 팁
    [SerializeField] string customHudTip;           // [추가] 운동 중 상단 HUD 한 줄 가이드
    [SerializeField] string customActionVerb;       // [추가] 인스펙터에서 직접 정할 버튼 문구 (예: 밀기, 모으기, 오르기)
    [SerializeField] bool isContinuousCardio;       // [추가] 천국의 계단처럼 앞으로만 계속 오르는 유산소 기구 체크박스
    [SerializeField] bool forceDemoHandIK = false;  // [수정] 체크 시(또는 벤치프레스 자동) 시범자 손잡이 위치에 2-Bone IK 밀착 (다른 기구는 원래 애니메이션 유지)
    [SerializeField] bool alignLimbsToDemo = true;   // [추가] 체형이 다른 시범자 기준으로 만든 동작이라도 손·발을 시범자 손·발 자리(손잡이·발판)에 매 프레임 맞춘다
    [Header("▼ [손잡이 옮기기] 시범자 몸통이 보미오보다 짧아 손이 안 닿는 기구만 (레그프레스·레그익스텐션)")]
    [SerializeField] Transform[] gripParts;          // [추가] 운동하는 동안만 옮길 손잡이 부품 (손잡이·끝캡·받침)
    [SerializeField] Vector3 gripShiftLocal;         // [추가] 기구(machine) 로컬 기준 이동량. 손 IK 목표도 같이 옮긴다
    [Header("▼ [앉은 자세·손잡이] 시범자 자세가 기구와 안 맞는 기구만 (암컬)")]
    [SerializeField] Transform gripFollow;           // [추가] 손이 따라갈 움직이는 손잡이 부품. 비우면 시범자 손을 따른다
    [SerializeField] Vector3 gripTargetLeftLocal;    // [추가] gripFollow 로컬 기준 왼손목 목표 (손바닥이 손잡이를 감싸는 자리)
    [SerializeField] Vector3 gripTargetRightLocal;   // [추가] gripFollow 로컬 기준 오른손목 목표
    [SerializeField] Quaternion gripRotLeftLocal = Quaternion.identity;  // [추가] gripFollow 기준 왼손 회전 (손잡이를 감싼 손 모양 유지)
    [SerializeField] Quaternion gripRotRightLocal = Quaternion.identity; // [추가] gripFollow 기준 오른손 회전
    [SerializeField] Vector3 footShiftLocal;         // [추가] 기구 로컬 기준 발 목표 이동량 (발을 의자 쪽으로 당겨 무릎을 굽힌다)
    [SerializeField, Range(0f, 1f)] float gripWristRelax = 0.25f; // [추가] 손을 손잡이에 붙이는 정도 (0=손잡이와 같이 돎, 1=손목 각도 고정)
    [SerializeField] float spineLeanDeg;             // [추가] 허리·가슴 마디마다 앞으로 더 굽히는 각도 (등을 말아 어깨를 패드 윗모서리로 내린다)
    [SerializeField] MuscleHighlighter.ExerciseMuscleGroup muscleGroupOverride = MuscleHighlighter.ExerciseMuscleGroup.Auto; // [추가] 3D 몸통 색칠 부위 (Auto면 기구 이름으로 자동 판별)

    // 운동 중에는 질문 버튼·T키·시점 고정 버튼을 막아 화면 버튼과 겹치지 않게 한다
    public static bool InUse { get; private set; }
    public static ExerciseStation ActiveStation => activeStation; // [추가] 아이패드 리모컨에서 현재 체험 중인 기구 조회
    public int CurrentReps => reps;                               // [추가] 현재 완료 횟수 조회
    public int TargetReps => targetReps;                          // [추가] 목표 횟수 조회
    public bool AutoDemoMode { get; set; }                        // [추가] 아이패드 체험 모드: 자동으로 부드럽게 1회씩 왕복 운동
    static ExerciseStation promptOwner;  // [추가] 6대 기구가 하나의 PromptBanner를 공유할 때 충돌 방지
    static ExerciseStation activeStation; // [추가] 6대 기구가 하나의 버튼 세트를 공유할 때 현재 활성 기구 추적

    // [추가] 힘 강도 게이지 색상 단계 (민트 -> 앰버 -> 골드)
    static readonly Color ColorLow  = new Color(0.13f, 0.65f, 0.52f, 1f);
    static readonly Color ColorMid  = new Color(0.98f, 0.78f, 0.18f, 1f);
    static readonly Color ColorHigh = new Color(1.00f, 0.58f, 0.12f, 1f);
    static readonly Color BtnNormal = new Color(0.13f, 0.65f, 0.52f, 1f);
    static readonly Color BtnHeld   = new Color(0.98f, 0.74f, 0.16f, 1f);

    bool holdBtn; // 화면의 누르기 버튼을 누르고 있는지
    bool autoPulling; // [추가] 아이패드 자동 시범 중 현재 수축(올리기/밀기) 구간인지 여부
    float autoHoldTimer; // [추가] 최대 수축·이완 지점에서 잠시 멈추는 리듬 타이머
    CharacterController cc;
    Animator playerAnim;
    MuscleHighlighter muscleHighlighter; // [추가] 운동 중 자극되는 근육 부위를 3D 보미오 몸에 색칠하는 컴포넌트
    Renderer[] demoRenderers; // 기존 시범 캐릭터 렌더러 (E키 운동 중 완벽 숨김, 끝나면 복구)
    Transform demoHips;       // 기존 시범 캐릭터 Hips 본 (보미오 앉는 위치 1:1 기준)
    Transform demoLeftForeArm, demoLeftHand, demoRightForeArm, demoRightHand; // [추가] 시범 캐릭터 양손·팔꿈치 본 (손잡이 IK 정렬 기준)
    Transform demoLeftLeg, demoLeftFoot, demoRightLeg, demoRightFoot;         // [추가] 시범 캐릭터 무릎·발 본 (발판·바닥 IK 정렬 기준)
    Vector3[] gripOrigPos;    // [추가] 옮기기 전 손잡이 부품 위치 (운동이 끝나면 되돌린다)
    // [추가] gripFollow 기구: 시작 자세(pull 0)에서 한 번 잰 손 잡는 모양. 이후 손목 각도와 팔꿈치 방향을 고정해 팔이 튀지 않게 한다
    bool gripCalibrated;
    readonly Quaternion[] gripHandRel = new Quaternion[2];   // 아래팔 기준 손 회전 (손목 각도)
    readonly Vector3[] gripPalmLocal = new Vector3[2];       // 손 뼈 기준 손바닥 점
    readonly Vector3[] gripAnchorLocal = new Vector3[2];     // 손잡이(gripFollow) 기준 손바닥이 닿는 점
    readonly Vector3[] gripPoleLocal = new Vector3[2];       // 기구 기준 팔꿈치 방향 점
    readonly Quaternion[] gripHandOnBar = new Quaternion[2]; // 손잡이 기준 손 회전 (주먹으로 바를 쥔 모양)
    Vector3 gripShiftWorld;   // [추가] 이번 운동에서 손잡이와 손 목표를 옮긴 월드 이동량
    bool demoIsMixamoRig;     // [추가] 동일 Mixamo 보미오 리그 여부 (손목 회전 1:1 복사 가능 판별)
    bool active, wentDown;
    float pull;
    float cardioTime;      // [추가] 천국의 계단(스텝밀) 전용: 역재생 없이 앞으로만 계속 오르는 연속 재생 시간(0~1 루프)
    float cardioStepAccum; // [추가] 한 걸음(1/6 사이클) 누적 카운터
    int reps;
    Vector3 exitPos;
    Vector3 origPlayerScale;
    AnimatorCullingMode origPlayerCulling = AnimatorCullingMode.CullUpdateTransforms;
    float yaw, pitch;
    Quaternion baseRot;
    Camera cam, fpCam;
    Renderer[] headParts;

    static readonly System.Collections.Generic.List<ExerciseStation> all = new(); // 씬에서 켜져 있는 기구들 (가장 가까운 기구 고르기용)
    static int endedFrame = -1; // 운동을 끝낸 E 입력이 같은 프레임에 옆 기구를 바로 시작하지 않게 한다

    void OnEnable() => all.Add(this);
    void OnDisable() => all.Remove(this);

    static bool uiEventsWired; // [추가] 공유 Canvas 버튼 이벤트 중복 등록 방지

    struct MachineGuide
    {
        public string part;      // 운동 부위
        public string howTo;     // 쉬운 사용 방법
        public string caution;   // 호흡 · 관절 안전 포인트
        public string hudTip;    // 운동 중 상단 HUD 보조 가이드
    }

    void Start()
    {
        InUse = false;
        promptOwner = null;
        activeStation = null;
        uiEventsWired = false;
        if (infoCardRoot != null) infoCardRoot.SetActive(false);
        cc = player.GetComponent<CharacterController>();
        fpCam = player.cameraTransform.GetComponent<Camera>();
        var cg = new GameObject("ExerciseCamera");
        cam = cg.AddComponent<Camera>();
        cam.depth = 100f;
        cam.fieldOfView = 50f;
        cg.SetActive(false);

        // [수정] 씬에 배치된 ExerciseCanvas UI 초기화 및 공용 버튼 이벤트 1회 연결
        if (promptBanner != null) promptBanner.SetActive(false);
        if (exerciseHudRoot != null) exerciseHudRoot.SetActive(false);
        WireSharedCanvasEvents();

        // 평소에는 기존 시범 캐릭터와 기구가 계속 시범 동작을 재생하도록 두고, 시범자 렌더러·Hips만 캐시
        if (machine != null)
        {
            var demos = new System.Collections.Generic.List<Renderer>();
            Transform armRoot = null;
            foreach (var t in machine.GetComponentsInChildren<Transform>(true))
            {
                string tn = t.name;
                if (armRoot == null && (tn == "Armature" || tn == "Bomio_Armature")) armRoot = t;
                if (demoHips == null && tn.EndsWith("Hips")) demoHips = t;
                if (demoLeftForeArm == null && (tn.EndsWith("LeftForeArm") || tn.EndsWith("LeftLowerArm"))) demoLeftForeArm = t;
                if (demoLeftHand == null && tn.EndsWith("LeftHand")) { demoLeftHand = t; if (tn.Contains("mixamorig:")) demoIsMixamoRig = true; }
                if (demoRightForeArm == null && (tn.EndsWith("RightForeArm") || tn.EndsWith("RightLowerArm"))) demoRightForeArm = t;
                if (demoRightHand == null && tn.EndsWith("RightHand")) demoRightHand = t;
                if (demoLeftLeg == null && (tn.EndsWith("LeftLeg") || tn.EndsWith("LeftLowerLeg"))) demoLeftLeg = t;
                if (demoLeftFoot == null && tn.EndsWith("LeftFoot")) demoLeftFoot = t;
                if (demoRightLeg == null && (tn.EndsWith("RightLeg") || tn.EndsWith("RightLowerLeg"))) demoRightLeg = t;
                if (demoRightFoot == null && tn.EndsWith("RightFoot")) demoRightFoot = t;
            }
            foreach (var r in machine.GetComponentsInChildren<Renderer>(true))
            {
                // [수정] SkinnedMeshRenderer + Armature 하위 + 시범자 이름 접두어까지 빠짐없이 수집
                string rn = r.name;
                bool isDemoName = rn.StartsWith("Ch06") || rn.StartsWith("Ch38") || rn.StartsWith("Trainer_");
                if (r is SkinnedMeshRenderer || (armRoot != null && r.transform.IsChildOf(armRoot)) || isDemoName)
                    demos.Add(r);
            }
            demoRenderers = demos.ToArray();
        }
    }

    // [추가] 씬 캔버스의 공용 '꾹 누르기' / '그만하기' 버튼 이벤트를 한 번만 연결
    void WireSharedCanvasEvents()
    {
        if (uiEventsWired) return;
        if (pullButton == null || stopButton == null) return;
        uiEventsWired = true;

        var trig = pullButton.GetComponent<EventTrigger>() ?? pullButton.gameObject.AddComponent<EventTrigger>();
        trig.triggers.Clear();
        void AddTrig(EventTriggerType type, bool value)
        {
            var e = new EventTrigger.Entry { eventID = type };
            e.callback.AddListener(_ => { if (activeStation != null) activeStation.holdBtn = value; });
            trig.triggers.Add(e);
        }
        AddTrig(EventTriggerType.PointerDown, true);
        AddTrig(EventTriggerType.PointerUp, false);
        AddTrig(EventTriggerType.PointerExit, false);

        stopButton.onClick.RemoveAllListeners();
        stopButton.onClick.AddListener(() => { if (activeStation != null && activeStation.active) activeStation.End(); });
    }

    // [추가] 시범 캐릭터 숨김/표시 헬퍼 (Animator의 가시성 키에도 절대 겹치지 않도록 3중 차단)
    void SetDemoVisible(bool visible)
    {
        if (demoRenderers == null) return;
        foreach (var r in demoRenderers)
        {
            if (r == null) continue;
            r.forceRenderingOff = !visible;
            r.enabled = visible;
            if (machine != null && r.gameObject != machine.gameObject)
                r.gameObject.SetActive(visible);
        }
    }

    // [추가] 외부(DoorSurvey 자동 이동)에서 기구 표시 이름을 읽을 수 있도록 프로퍼티 공개
    public string MachineDisplayName => FriendlyMachineName(machineName);

    // [수정] 영어 기구명(힙 어덕션·암컬 등)을 완전히 빼고 어르신이 바로 이해하는 짧은 순우리말로 순화
    public static string FriendlyMachineName(string raw)
    {
        string n = raw ?? "";
        if (n.Contains("어덕션")) return "허벅지 안쪽 운동";
        if (n.Contains("레그컬")) return "허벅지 뒤 운동";
        if (n.Contains("벤치프레스")) return "누워서 가슴 운동";
        if (n.Contains("계단") || n.Contains("스텝밀")) return "계단 오르기 운동";
        if (n.Contains("스쿼트")) return "앉았다 일어서기 운동";
        if (n.Contains("체스트")) return "앉아서 가슴 운동";
        if (n.Contains("랫풀")) return "등 당기기 운동";
        if (n.Contains("익스텐션")) return "허벅지 앞 운동";
        if (n.Contains("레그프레스")) return "다리 밀기 운동";
        if (n.Contains("암컬")) return "팔 운동";
        if (n.Contains("풀업") || n.Contains("턱걸이")) return "매달리기 운동";
        if (n.Contains("GX")) return "몸 풀기 스트레칭";
        return n;
    }

    // [추가] 맞춤 코스 안내에서 쉬운 이름 옆에 함께 보여 줄 실제 기구 이름 (헬스장 기구 이름표와 같은 이름)
    // 쉬운 이름만으로는 어떤 기구인지 몰라서, 기구 앞에서 이름표를 보고 찾을 수 있게 한다.
    public static string MachineLabel(string raw)
    {
        string n = raw ?? "";
        if (n.Contains("어덕션")) return "힙 어덕션";
        if (n.Contains("레그컬")) return "라잉 레그컬";
        if (n.Contains("벤치프레스")) return "벤치프레스";
        if (n.Contains("계단") || n.Contains("스텝밀")) return "천국의 계단";
        if (n.Contains("스쿼트")) return "V-스쿼트";
        if (n.Contains("체스트")) return "체스트프레스";
        if (n.Contains("랫풀")) return "랫풀다운";
        if (n.Contains("익스텐션")) return "레그 익스텐션";
        if (n.Contains("레그프레스")) return "파워 레그프레스";
        if (n.Contains("암컬")) return "암컬 머신";
        if (n.Contains("풀업") || n.Contains("턱걸이")) return "풀업바";
        if (n.Contains("GX")) return "GX룸";
        return "";
    }

    // [추가] 예: "허벅지 안쪽 운동 (힙 어덕션)" — 쉬운 이름 + 괄호 안 실제 기구 이름
    public static string StepLabelWithMachine(string raw)
    {
        string easy = FriendlyMachineName(raw);
        string machine = MachineLabel(raw);
        return string.IsNullOrEmpty(machine) || machine == easy ? easy : $"{easy} ({machine})";
    }

    // [수정] 인스펙터에 직접 적은 버튼 문구가 있으면 우선 사용, 비어 있으면 기구 이름으로 자동 선택
    string GetActionVerb()
    {
        if (!string.IsNullOrWhiteSpace(customActionVerb)) return customActionVerb.Trim();
        if (machineName.Contains("체스트") || machineName.Contains("프레스")) return "밀기";
        if (machineName.Contains("익스텐션")) return "펴기";
        if (machineName.Contains("어덕션")) return "모으기";
        if (machineName.Contains("레그컬")) return "굽히기";
        if (machineName.Contains("계단") || machineName.Contains("스텝밀")) return "오르기";
        if (machineName.Contains("스쿼트")) return "앉았다 일어서기";
        if (machineName.Contains("암컬")) return "올리기";
        if (machineName.Contains("풀업") || machineName.Contains("턱걸이")) return "올라가기";
        return "당기기";
    }

    // [수정] 신규 5종 포함 헬스장 전체 11종 기구의 어르신 눈높이 쉬운 설명 데이터베이스
    MachineGuide GetMachineGuide()
    {
        string n = machineName ?? "";
        if (n.Contains("어덕션"))
            return new MachineGuide
            {
                part = "허벅지 안쪽 · 걸을 때 중심 잡기",
                howTo = "의자에 등을 편히 붙이고 손잡이를 잡은 뒤, 양 무릎을 안쪽으로 천천히 모았다가 풀어 주세요.",
                caution = "허리가 등받이에서 뜨지 않게 유지하고, 모을 때 숨을 내쉬세요.",
                hudTip = "등받이 밀착 · 양 무릎을 부드럽게 모으기 · 아프면 즉시 멈춤"
            };
        if (n.Contains("레그컬"))
            return new MachineGuide
            {
                part = "허벅지 뒤쪽 · 걸을 때 무릎 보호",
                howTo = "배와 허벅지를 패드에 대고 엎드린 뒤, 발목 패드를 엉덩이 쪽으로 천천히 접어 올리세요.",
                caution = "허리가 과하게 꺾이지 않도록 상체를 패드에 붙이고 천천히 내리세요.",
                hudTip = "무릎은 패드 고정 · 뒤꿈치를 엉덩이 쪽으로 천천히 접기"
            };
        if (n.Contains("벤치프레스"))
            return new MachineGuide
            {
                part = "가슴 전체 · 어깨 앞쪽 · 팔 뒤쪽",
                howTo = "벤치에 등을 대고 발을 바닥에 단단히 디딘 뒤, 양 손잡이를 천장 방향으로 부드럽게 밀어 올리세요.",
                caution = "어깨가 귀 쪽으로 올라가지 않게 가슴을 펴고, 팔꿈치를 끝까지 펴서 잠그지 마세요.",
                hudTip = "양발 바닥 고정 · 가슴을 펴고 천장 방향으로 부드럽게 밀기"
            };
        if (n.Contains("계단") || n.Contains("스텝밀"))
            return new MachineGuide
            {
                part = "숨 차는 체력 · 다리 전체 힘",
                howTo = "양쪽 손잡이를 가볍게 잡고 발바닥 전체로 계단을 밟으며 일정한 리듬으로 올라가세요.",
                caution = "상체가 너무 숙여지지 않게 시선은 정면을 보고, 숨이 차면 바로 멈추세요.",
                hudTip = "시선 정면 · 손잡이 가볍게 잡기 · 숨이 차면 쉬었다 하세요"
            };
        if (n.Contains("스쿼트"))
            return new MachineGuide
            {
                part = "허벅지 전체 · 엉덩이 (등받이로 허리 안전)",
                howTo = "어깨 패드 아래로 들어가 등을 기대고, 무릎을 굽혀 천천히 앉았다가 발판으로 밀어 일어나세요.",
                caution = "무릎이 안쪽으로 모이지 않게 발끝 방향을 유지하고, 숨을 참지 마세요.",
                hudTip = "등받이 밀착 · 무릎과 발끝 같은 방향 · 천천히 앉았다 일어서기"
            };
        if (n.Contains("체스트"))
            return new MachineGuide
            {
                part = "가슴 · 팔 뒤쪽 (문 밀기·상체 힘)",
                howTo = "등받이에 등을 편하게 붙이고 손잡이를 잡은 뒤, 앞쪽으로 팔을 천천히 뻗어 밀어 주세요.",
                caution = "밀 때 숨을 내쉬고, 어깨 앞쪽에 통증이 있으면 무리하게 뒤로 젖히지 마세요.",
                hudTip = "등받이 밀착 · 숨을 내쉬며 앞쪽으로 천천히 밀기"
            };
        if (n.Contains("랫풀"))
            return new MachineGuide
            {
                part = "등 전체 · 구부정한 어깨 펴기",
                howTo = "의자에 앉아 위쪽 바를 넓게 잡고, 가슴 위쪽을 향해 팔꿈치를 아래로 천천히 당겨 내리세요.",
                caution = "허리를 뒤로 과하게 젖히지 말고, 등을 조이는 느낌으로 부드럽게 당기세요.",
                hudTip = "가슴 펴기 · 팔꿈치를 아래로 부드럽게 당기기"
            };
        if (n.Contains("익스텐션"))
            return new MachineGuide
            {
                part = "허벅지 앞쪽 · 계단 오를 때 무릎 받쳐 주기",
                howTo = "의자에 깊게 앉아 손잡이를 잡고, 발목 패드를 들어 올리듯 무릎을 천천히 펴 주세요.",
                caution = "무릎을 탁 튕기지 말고 끝에서 잠깐 멈춘 뒤 천천히 내려 주세요.",
                hudTip = "엉덩이 고정 · 반동 없이 무릎을 천천히 펴기"
            };
        if (n.Contains("레그프레스"))
            return new MachineGuide
            {
                part = "허벅지 전체 · 엉덩이 (허리 부담 적은 하체 운동)",
                howTo = "등받이에 허리를 꼭 붙이고 발판 중앙에 발을 올린 뒤, 다리 힘으로 발판을 천천히 밀어 주세요.",
                caution = "무릎을 끝까지 쫙 펴서 잠그지 말고, 약간 여유를 둔 상태로 반복하세요.",
                hudTip = "허리 등받이 밀착 · 무릎 완전히 잠그지 않기"
            };
        if (n.Contains("암컬"))
            return new MachineGuide
            {
                part = "팔 앞쪽 · 장바구니·물건 드는 힘",
                howTo = "앞쪽 패드에 팔꿈치를 안정적으로 고정하고, 손잡이를 어깨 쪽으로 천천히 접어 올리세요.",
                caution = "어깨나 허리 반동을 쓰지 말고 팔 앞쪽 힘으로 부드럽게 올렸다 내려 주세요.",
                hudTip = "팔꿈치 패드 고정 · 반동 없이 천천히 접어 올리기"
            };
        if (n.Contains("풀업") || n.Contains("턱걸이"))
            return new MachineGuide
            {
                part = "등 위쪽 · 팔 전체 · 손아귀 힘",
                howTo = "위쪽 바를 어깨너비보다 살짝 넓게 잡고, 가슴이 바에 가까워지도록 천천히 끌어올리세요.",
                caution = "어깨가 아프면 무리하게 매달리지 말고 편한 범위까지만 천천히 연습하세요.",
                hudTip = "어깨 힘 빼고 가슴을 바 쪽으로 천천히 끌어올리기"
            };
        return new MachineGuide
        {
            part = "온몸 근력 · 균형 운동",
            howTo = "바른 자세로 기구에 자리 잡고 천천히 움직여 보세요.",
            caution = "아프거나 불편하면 바로 멈추고 쉬었다 하세요.",
            hudTip = "아프면 바로 멈추세요 · 쉬었다 하셔도 돼요"
        };
    }

    // [추가] 인스펙터에 직접 입력한 설명이 있으면 우선 사용하고, 비어 있으면 기구별 기본 설명 사용
    MachineGuide GetEffectiveGuide()
    {
        var g = GetMachineGuide();
        if (!string.IsNullOrWhiteSpace(customTargetPart)) g.part    = customTargetPart.Trim();
        if (!string.IsNullOrWhiteSpace(customHowToUse))   g.howTo   = customHowToUse.Trim();
        if (!string.IsNullOrWhiteSpace(customSafetyTip))  g.caution = customSafetyTip.Trim();
        if (!string.IsNullOrWhiteSpace(customHudTip))     g.hudTip  = customHudTip.Trim();
        return g;
    }

    // [수정] 씬에 배치된 05_UI/ExerciseCanvas/MachineInfoCard에 설명을 채워 표시 (맞춤 코칭 중에는 숨김)
    void ShowInfoCard()
    {
        if (infoCardRoot == null) return;
        if (DoorSurvey.IsCoachingActive)
        {
            if (infoCardRoot.activeSelf) infoCardRoot.SetActive(false);
            return;
        }
        var g = GetEffectiveGuide();
        string niceName = FriendlyMachineName(machineName);
        if (infoTitleText != null)   infoTitleText.text   = $"{niceName}  안내";
        if (infoPartText != null)    infoPartText.text    = $"좋아지는 부위  ·  {g.part}";
        if (infoHowToText != null)   infoHowToText.text   = $"하는 법: {g.howTo}";
        if (infoCautionText != null) infoCautionText.text = $"주의할 점: {g.caution}";
        if (!infoCardRoot.activeSelf) infoCardRoot.SetActive(true);
    }

    // [수정] 인스펙터 체크박스(isContinuousCardio) 우선, 미체크 시 기구 이름으로 자동 판별
    bool IsContinuousCardio() => isContinuousCardio || (machineName != null && (machineName.Contains("계단") || machineName.Contains("스텝밀")));

    // [추가] 아이패드 리모컨에서 바로 기구 체험 시작 (자동 시범 켜기)
    public void StartFromRemote()
    {
        if (InUse || active) return;
        Begin();
        AutoDemoMode = true;
        autoPulling = true;
        autoHoldTimer = 0f;
    }

    // [추가] 아이패드 리모컨에서 현재 기구 체험 종료
    public void StopFromRemote()
    {
        if (!active) return;
        AutoDemoMode = false;
        End();
    }

    // '맞춤 코스 선택'처럼 다른 화면으로 넘어갈 때: 운동을 끝내되 마무리 음성·결과 팝업은 띄우지 않는다 (한 횟수는 기록)
    public void StopQuietly()
    {
        if (!active) return;
        AutoDemoMode = false;
        End(quiet: true);
    }

    // [추가] 아이패드 리모컨 '다른 각도 보기' 버튼으로 3D 근육 관찰 시점 회전
    public void RotateCameraFromRemote(float deltaYaw)
    {
        if (!active) return;
        yaw += deltaYaw;
        if (yaw > 110f) yaw = -85f;
        else if (yaw < -110f) yaw = 85f;
    }

    void Update()
    {
        if (seatPoint == null || player == null || machine == null) return;
        var kb = Keyboard.current; var mouse = Mouse.current;

        if (!active)
        {
            var pos = player.transform.position;
            var near = !PlayerFreeze.Frozen && !InUse && Time.frameCount != endedFrame && DistanceTo(pos) < useRange && IsClosestTo(pos);
            if (near)
            {
                // [수정] 가까이 온 기구만 공용 PromptBanner + 기구 설명 카드를 함께 표시
                promptOwner = this;
                // [수정] 왼쪽 노란 원에 이미 E가 있으므로 중복 (E) 제거해 한 줄로 깔끔하게 표시
                if (promptLabel != null) promptLabel.text = $"{FriendlyMachineName(machineName)} 하기";
                if (promptBanner != null) promptBanner.SetActive(true);
                ShowInfoCard();
                if (kb != null && kb.eKey.wasPressedThisFrame) Begin();
            }
            else if (promptOwner == this)
            {
                promptOwner = null;
                if (promptBanner != null) promptBanner.SetActive(false);
                if (infoCardRoot != null) infoCardRoot.SetActive(false);
            }
            return;
        }

        if (kb != null && (kb.eKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)) { End(); return; }

        // 마우스 오른쪽 버튼을 누른 채 움직이면 카메라를 돌려 앉은 모습을 여러 각도에서 본다
        if (mouse != null && mouse.rightButton.isPressed)
        {
            var look = mouse.delta.ReadValue() * 0.15f;
            yaw = Mathf.Clamp(yaw + look.x, -110f, 110f);
            pitch = Mathf.Clamp(pitch - look.y, 0f, 45f);
        }

        // [수정] 키보드 스페이스·화면 버튼 외에도 아이패드 자동 시범(AutoDemoMode) 리듬으로 부드럽게 반복
        bool manualPress = (kb != null && kb.spaceKey.isPressed) || holdBtn;
        bool isCardio = IsContinuousCardio();
        bool autoPress = false;
        if (AutoDemoMode)
        {
            if (isCardio)
            {
                autoPress = true;
            }
            else
            {
                if (autoHoldTimer > 0f)
                {
                    autoHoldTimer -= Time.deltaTime;
                    autoPress = autoPulling;
                }
                else if (autoPulling)
                {
                    autoPress = true;
                    if (pull >= 0.99f)
                    {
                        autoPulling = false;
                        autoHoldTimer = 0.35f; // 최대 수축 지점에서 3D 근육 강조 잠깐 유지
                    }
                }
                else
                {
                    autoPress = false;
                    if (pull <= 0.01f)
                    {
                        autoPulling = true;
                        autoHoldTimer = 0.35f; // 다음 반복 전 잠깐 호흡
                    }
                }
            }
        }
        bool pressing = manualPress || autoPress;

        if (isCardio)
        {
            // [추가] 천국의 계단(스텝밀): 누르는 동안 앞으로만 계속 오르고, 손을 떼면 그 자리에서 부드럽게 정지 (절대 역재생 안 함!)
            pull = Mathf.MoveTowards(pull, pressing ? 1f : 0f, 2.4f * Time.deltaTime);
            float delta = pull * 0.28f * Time.deltaTime; // 120프레임(6계단) 기준 자연스러운 오르기 속도
            cardioTime = (cardioTime + delta) % 1f;
            cardioStepAccum += delta;

            machine.Play(machineAnimState, 0, cardioTime);
            machine.Update(0f);
            SetDemoVisible(false);

            if (playerAnim != null && !string.IsNullOrEmpty(playerAnimState))
            {
                playerAnim.Play(playerAnimState, 0, cardioTime);
                playerAnim.Update(0f);
            }
            if (muscleHighlighter != null) muscleHighlighter.UpdateHighlight(pull);

            UpdateExerciseUi(pressing);

            // 6계단 루프 중 1계단(1/6 = 0.1667) 오를 때마다 1회(1걸음) 카운트
            const float oneStep = 1f / 6f;
            if (cardioStepAccum >= oneStep)
            {
                cardioStepAccum -= oneStep;
                reps++;
                OnRepCompleted(reps);
                if (reps >= targetReps) { End(); return; }
            }
            return;
        }

        var target = pressing ? 1f : 0f;
        pull = Mathf.MoveTowards(pull, target, pullSpeed * Time.deltaTime);

        machine.Play(machineAnimState, 0, pull * fullPullTime);
        machine.Update(0f);
        SetDemoVisible(false); // [추가] 매 프레임 Animator 갱신 직후 시범자 재활성화 완벽 차단

        if (playerAnim != null && !string.IsNullOrEmpty(playerAnimState))
        {
            playerAnim.Play(playerAnimState, 0, pull * fullPullTime);
            playerAnim.Update(0f);
        }
        if (muscleHighlighter != null) muscleHighlighter.UpdateHighlight(pull);

        // [추가] 왼쪽 세로 힘 강도 게이지 & 버튼 눌림 피드백 실시간 갱신
        UpdateExerciseUi(pressing);

        if (pull > 0.95f) wentDown = true;
        else if (pull < 0.1f && wentDown)
        {
            wentDown = false;
            reps++;
            OnRepCompleted(reps);
            if (reps >= targetReps) { End(); return; }
        }
    }

    // [추가] 씬 캔버스의 상단 HUD + 왼쪽 힘 강도 게이지 + 버튼 피드백 갱신
    void UpdateExerciseUi(bool pressing)
    {
        if (hudTitleText != null)
            hudTitleText.text = $"{FriendlyMachineName(machineName)}  ·  {reps} / {targetReps}회";
        if (hudSubText != null)
            hudSubText.text = GetEffectiveGuide().hudTip;

        if (strengthFill != null)
        {
            strengthFill.fillAmount = Mathf.Clamp01(pull);
            strengthFill.color = pull < 0.5f
                ? Color.Lerp(ColorLow, ColorMid, pull * 2f)
                : Color.Lerp(ColorMid, ColorHigh, (pull - 0.5f) * 2f);
        }
        if (strengthValueText != null)
        {
            strengthValueText.text = pull >= 0.95f ? "최대!" : $"{Mathf.RoundToInt(pull * 100f)}%";
            strengthValueText.color = pull >= 0.95f ? ColorMid : Color.white;
        }
        if (pullButton != null && pullButton.image != null)
        {
            pullButton.image.color = pressing ? BtnHeld : BtnNormal;
        }
    }

    void OnRepCompleted(int count)
    {
        string coachMent = "";
        switch (count)
        {
            case 1:
                coachMent = "좋아요! 정확한 자세로 잘 하고 계세요! 아프면 바로 멈추세요.";
                break;
            case 3:
                coachMent = "숨을 내쉬면서 힘을 주고, 천천히 돌아오세요. 힘들면 쉬었다 하셔도 돼요.";
                break;
            case 5:
                coachMent = "벌써 반이에요! 무리하지 마세요. 쉬었다 하셔도 돼요.";
                break;
            case 7:
                coachMent = "잘하고 계세요. 불편하면 바로 멈추셔도 괜찮아요.";
                break;
        }

        if (!string.IsNullOrEmpty(coachMent) && trainer != null)
            trainer.SayCoaching(coachMent);
    }

    void LateUpdate()
    {
        if (!active) return;
        // 사람 Animator는 이 스크립트의 Update 뒤에 자세를 다시 계산한다. 그래서 손·발 맞춤은 Animator가 끝난 LateUpdate에서 해야 화면에 남는다.
        if (playerAnim != null && !string.IsNullOrEmpty(playerAnimState)) ApplyDemoHandIK();
        var pivot = seatPoint.position + Vector3.up * 1.12f; // [수정] 헬스장 통합 스케일(1.28x) 기구에 맞춘 3인칭 시선 높이
        var rot = baseRot * Quaternion.Euler(-pitch, yaw + camYawOffset, 0f); // 기구 방향에 맞춘 3인칭 카메라 보정
        cam.transform.position = pivot + rot * new Vector3(0f, 0f, camDistance);
        cam.transform.LookAt(pivot);
    }

    // 시범자 몸통이 보미오보다 짧은 기구는 엉덩이를 맞추면 보미오 어깨가 높아 옆 손잡이에 손이 안 닿는다.
    // 운동하는 동안만 손잡이 부품을 보미오 팔이 닿는 자리로 옮기고, 끝나면 되돌린다. 평소 시범자는 원래 손잡이를 잡는다.
    void ShiftGrips(bool on)
    {
        if (gripParts == null || gripParts.Length == 0) { gripShiftWorld = Vector3.zero; return; }
        if (on)
        {
            gripShiftWorld = machine.transform.TransformVector(gripShiftLocal);
            gripOrigPos = new Vector3[gripParts.Length];
            for (int i = 0; i < gripParts.Length; i++)
            {
                if (gripParts[i] == null) continue;
                gripOrigPos[i] = gripParts[i].position;
                gripParts[i].position += gripShiftWorld;
            }
        }
        else
        {
            if (gripOrigPos != null)
                for (int i = 0; i < gripParts.Length && i < gripOrigPos.Length; i++)
                    if (gripParts[i] != null) gripParts[i].position = gripOrigPos[i];
            gripOrigPos = null;
            gripShiftWorld = Vector3.zero;
        }
    }

    // 시범자는 기구에 맞춰 만든 동작이라 손은 손잡이, 발은 발판·바닥에 있다. 보미오 손·발을 그 자리에 붙여 기구와 같이 움직이게 한다.
    // 시범자 체형이 보미오와 달라도(레그프레스·랫풀다운 등) 손·발이 기구에서 떨어지지 않는다. LateUpdate에서만 부른다.
    void ApplyDemoHandIK()
    {
        bool needIK = alignLimbsToDemo || forceDemoHandIK || (machineName != null && machineName.Contains("벤치프레스"));
        if (!needIK || playerAnim == null || !playerAnim.isHuman) return;

        if (spineLeanDeg != 0f)
        {
            // 허리·가슴 마디마다 같은 각도로 굽혀 등을 둥글게 말고, 고개는 그만큼 들어 시선을 유지한다
            int bent = 0;
            foreach (var b in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest })
            {
                var t = playerAnim.GetBoneTransform(b);
                if (t == null) continue;
                t.rotation = Quaternion.AngleAxis(spineLeanDeg, player.transform.right) * t.rotation;
                bent++;
            }
            var neck = playerAnim.GetBoneTransform(HumanBodyBones.Neck);
            if (neck != null && bent > 1) neck.rotation = Quaternion.AngleAxis(-spineLeanDeg * (bent - 1) * 0.6f, player.transform.right) * neck.rotation;
        }
        if (demoLeftHand != null && demoRightHand != null)
        {
            if (gripFollow != null)
            {
                // 손목 목표를 움직이는 손잡이에 붙여, 반복하는 동안 손바닥이 손잡이를 계속 감싼다
                SolveGripArm(0, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.LeftMiddleProximal,
                    gripTargetLeftLocal, gripRotLeftLocal, demoLeftHand, demoLeftForeArm);
                SolveGripArm(1, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal,
                    gripTargetRightLocal, gripRotRightLocal, demoRightHand, demoRightForeArm);
                gripCalibrated = true;
            }
            else
            {
                SolveOneArm(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, demoLeftHand, demoLeftForeArm, gripShiftWorld);
                SolveOneArm(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, demoRightHand, demoRightForeArm, gripShiftWorld);
            }
        }
        if (alignLimbsToDemo && demoLeftFoot != null && demoRightFoot != null)
        {
            if (footShiftLocal != Vector3.zero)
            {
                // 발을 옮겨도 무릎 방향은 시범자 무릎(앞쪽)을 그대로 써서 무릎이 앞으로 굽게 한다
                var fs = machine.transform.TransformVector(footShiftLocal);
                SolveLimb(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, demoLeftFoot.position + fs,
                    demoLeftLeg != null ? demoLeftLeg.position : (Vector3?)null, demoLeftFoot);
                SolveLimb(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, demoRightFoot.position + fs,
                    demoRightLeg != null ? demoRightLeg.position : (Vector3?)null, demoRightFoot);
            }
            else
            {
                SolveOneArm(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, demoLeftFoot, demoLeftLeg);
                SolveOneArm(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, demoRightFoot, demoRightLeg);
            }
        }
    }

    // 팔(어깨-팔꿈치-손)이나 다리(엉덩이-무릎-발) 하나를 목표에 닿게 구부린다. 이름은 팔이지만 다리에도 쓴다.
    void SolveOneArm(HumanBodyBones upBone, HumanBodyBones loBone, HumanBodyBones handBone, Transform demoHand, Transform demoElbow, Vector3 targetShift = default)
    {
        var up = playerAnim.GetBoneTransform(upBone);
        var lo = playerAnim.GetBoneTransform(loBone);
        var ha = playerAnim.GetBoneTransform(handBone);
        if (up == null || lo == null || ha == null || demoHand == null) return;

        float reach = (lo.position - up.position).magnitude + (ha.position - lo.position).magnitude;
        Vector3 target = demoHand.position + targetShift;
        float dist = Vector3.Distance(up.position, target);
        // 어깨에서 손 목표까지의 거리가 정상 팔 길이 범위 내일 때만 적용 (비정상 튐 방지)
        if (dist < 0.08f || dist > reach * 1.35f) return;

        Vector3 pole = demoElbow != null ? demoElbow.position + targetShift : lo.position;
        TrainerIK.Solve(up, lo, ha, target, pole);
        if (demoIsMixamoRig) ha.rotation = demoHand.rotation;
    }

    // 손잡이를 잡는 팔. 시작 자세(pull 0)에서는 저장해 둔 손목 목표·손 회전으로 잡고, 그 모양(손목 각도, 손바닥 점, 팔꿈치 방향)을 잰다.
    // 그다음부터는 손목 각도를 되도록 그대로 두고(바 방향만 맞춤) 손바닥 점이 손잡이의 같은 점에 오도록 손목 목표를 다시 계산한다. 팔꿈치는 기구에 고정된 방향으로 굽는다.
    void SolveGripArm(int i, HumanBodyBones upBone, HumanBodyBones loBone, HumanBodyBones handBone, HumanBodyBones midBone,
        Vector3 wristLocal, Quaternion rotLocal, Transform demoHand, Transform demoElbow)
    {
        var up = playerAnim.GetBoneTransform(upBone);
        var lo = playerAnim.GetBoneTransform(loBone);
        var ha = playerAnim.GetBoneTransform(handBone);
        var mid = playerAnim.GetBoneTransform(midBone);
        if (up == null || lo == null || ha == null) return;
        if (!gripCalibrated)
        {
            var t = gripFollow.TransformPoint(wristLocal);
            SolveLimb(upBone, loBone, handBone, t, demoElbow != null ? demoElbow.position + (t - demoHand.position) : (Vector3?)null, null, gripFollow.rotation * rotLocal);
            var palm = mid != null ? (ha.position + mid.position) * 0.5f : ha.position;
            gripHandRel[i] = Quaternion.Inverse(lo.rotation) * ha.rotation;
            gripPalmLocal[i] = Quaternion.Inverse(ha.rotation) * (palm - ha.position);
            gripAnchorLocal[i] = gripFollow.InverseTransformPoint(palm);
            gripHandOnBar[i] = Quaternion.Inverse(gripFollow.rotation) * ha.rotation;
            var away = lo.position - (up.position + ha.position) * 0.5f;
            gripPoleLocal[i] = machine.transform.InverseTransformPoint(lo.position + (away.sqrMagnitude > 1e-6f ? away.normalized : Vector3.down) * 0.3f);
            return;
        }
        Vector3 anchor = gripFollow.TransformPoint(gripAnchorLocal[i]);
        Vector3 pole = machine.transform.TransformPoint(gripPoleLocal[i]);
        Quaternion handRot = GripHandRot(i, lo);
        for (int k = 0; k < 2; k++)
        {
            TrainerIK.Solve(up, lo, ha, anchor - handRot * gripPalmLocal[i], pole);
            handRot = GripHandRot(i, lo);
        }
        ha.rotation = handRot;
    }

    // 손 회전: 실제로 바를 꽉 쥐면 손은 바 위에서 미끄러지거나 구르지 않는다. 그래서 손은 손잡이와 함께 돈다.
    // 다만 손목이 시작 자세보다 지나치게 꺾이지 않도록, 아래팔 기준 손목 각도와 비교해 꺾임을 가볍게 덜어 준다.
    Quaternion GripHandRot(int i, Transform lo)
    {
        var onBar = gripFollow.rotation * gripHandOnBar[i];
        var relaxed = lo.rotation * gripHandRel[i];
        return Quaternion.Slerp(onBar, relaxed, gripWristRelax);
    }

    // 목표 점과 무릎·팔꿈치 방향을 직접 받아 팔·다리 하나를 구부린다. 끝 뼈 회전은 시범자 것을 쓴다.
    void SolveLimb(HumanBodyBones upBone, HumanBodyBones loBone, HumanBodyBones endBone, Vector3 target, Vector3? pole, Transform rotFrom, Quaternion? endRot = null)
    {
        var up = playerAnim.GetBoneTransform(upBone);
        var lo = playerAnim.GetBoneTransform(loBone);
        var en = playerAnim.GetBoneTransform(endBone);
        if (up == null || lo == null || en == null) return;
        float reach = (lo.position - up.position).magnitude + (en.position - lo.position).magnitude;
        float dist = Vector3.Distance(up.position, target);
        if (dist < 0.08f || dist > reach * 1.35f) return;
        TrainerIK.Solve(up, lo, en, target, pole ?? lo.position);
        if (endRot.HasValue) en.rotation = endRot.Value;
        else if (demoIsMixamoRig && rotFrom != null) en.rotation = rotFrom.rotation;
    }

    static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

    float DistanceTo(Vector3 p) => Flat(p - seatPoint.position).magnitude;

    // 범위가 겹치는 기구가 여러 개여도 가장 가까운 하나만 안내한다
    bool IsClosestTo(Vector3 p)
    {
        float d = DistanceTo(p);
        foreach (var s in all)
            if (s != this && s.seatPoint != null && s.DistanceTo(p) < d) return false;
        return true;
    }

    // 코스·태블릿·리모컨이 플레이어를 세우는 자리. 기구와 시범 동작이 잘 보이고, 옆 기구보다 이 기구에 더 가까운 곳이다.
    public void GetViewpoint(out Vector3 pos, out float viewYaw)
    {
        string n = gameObject.name;
        Vector3 fwd = Flat(transform.forward).normalized;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

        Vector3 dir;
        if (n.Contains("HipAdduction") || n.Contains("StairClimber") || n.Contains("BenchPress")) dir = -fwd * 1.6f + right * 1.6f; // 등받이 반대쪽
        else if (n.Contains("LyingLegCurl")) dir = right * 2.1f; // 앞뒤가 다른 기구로 막혀 있어 옆에 선다
        else if (n.Contains("LatPulldown")) dir = fwd * 1.5f - right * 1.6f; // 태블릿 거치대 반대쪽
        else if (n.Contains("PullUp")) dir = fwd * 2.2f; // 옆은 태블릿 거치대라 정면에 선다
        else dir = fwd * 1.8f + right * 1.2f;

        pos = transform.position + dir;
        viewYaw = Quaternion.LookRotation(Flat(-dir), Vector3.up).eulerAngles.y;
    }

    // "누워서 가슴 운동 운동"처럼 겹치지 않게, 이름이 '운동'으로 끝나지 않을 때만 붙인다
    static string WithExercise(string name) => name.EndsWith("운동") ? name : name + " 운동";

    void Begin()
    {
        active = true; InUse = true; activeStation = this;
        pull = 0; cardioTime = 0; cardioStepAccum = 0; reps = 0; wentDown = false; holdBtn = false;
        promptOwner = null;
        if (promptBanner != null) promptBanner.SetActive(false);
        if (infoCardRoot != null) infoCardRoot.SetActive(false);
        if (exerciseHudRoot != null) exerciseHudRoot.SetActive(true);
        if (pullButtonLabel != null) pullButtonLabel.text = $"{GetActionVerb()} (꾹 누르기)";
        UpdateExerciseUi(false);

        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        player.SetExerciseUiHidden(true); // [추가] 우측 하단 '시점 고정' 버튼 즉시 숨김

        // 기구를 0프레임으로 맞춘 뒤 기존 시범 캐릭터의 정확한 Hips 위치를 읽고 시범자만 완벽 숨김
        // 기구가 화면 밖이면(CullUpdateTransforms) Update(0)이 본을 안 움직여 엉덩이·레버 위치가 옛 값이 된다. 맞춤 코스처럼 기구 앞으로 가지 않고 바로 시작할 때 생긴다.
        machine.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        machine.enabled = true; machine.speed = 0f;
        machine.Play(machineAnimState, 0, 0f);
        machine.Update(0f);
        Vector3? targetHipsWorld = demoHips != null
            ? (Vector3?)(demoHips.position + machine.transform.TransformVector(hipsOffsetLocal))
            : null;
        SetDemoVisible(false);
        ShiftGrips(true);
        gripCalibrated = false;

        var faceT = facing != null ? facing : seatPoint;
        var f = Flat(faceT.forward).normalized;
        exitPos = seatPoint.position + f * exitDistance;
        if (!IsClosestTo(exitPos)) GetViewpoint(out exitPos, out _); // 앞이 옆 기구 자리면(라잉 레그컬 등) 관찰 자리에 내린다
        exitPos.y = player.transform.position.y; // [수정] 기구 콜라이더 밖 안전 거리로 하차
        player.enabled = false; cc.enabled = false;
        origPlayerScale = player.transform.localScale;
        baseRot = Quaternion.LookRotation(f, Vector3.up); yaw = -42f; pitch = 12f;
        playerAnim = player.GetComponentInChildren<Animator>();
        if (!string.IsNullOrEmpty(playerAnimState))
        {
            player.transform.localScale = machine.transform.lossyScale;
            player.transform.SetPositionAndRotation(seatPoint.position, baseRot);
        }
        else
        {
            player.transform.SetPositionAndRotation(new Vector3(seatPoint.position.x, player.transform.position.y, seatPoint.position.z), baseRot);
        }
        var an = playerAnim; an.SetFloat("Speed", 0f); an.SetBool("Jump", false);
        var parts = new System.Collections.Generic.List<Renderer>();
        foreach (var r in player.GetComponentsInChildren<Renderer>(true)) foreach (var n in player.hiddenInFirstPerson) if (r.name.Contains(n)) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; parts.Add(r); break; }
        headParts = parts.ToArray();
        if (!string.IsNullOrEmpty(playerAnimState))
        {
            // 사람 Animator도 CullUpdateTransforms라서, 시작할 때 몸이 화면에 안 보이면(1인칭·맞춤 코스·리모컨) Update(0)이 뼈를 안 움직인다.
            // 그러면 서 있는 자세의 엉덩이로 자리를 잡아 사람이 의자 앞·아래에 앉고 손이 바에 안 닿는다. 운동 중에는 항상 갱신한다.
            origPlayerCulling = playerAnim.cullingMode;
            playerAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            playerAnim.speed = 0f;
            playerAnim.Play(playerAnimState, 0, 0f);
            playerAnim.Update(0f);
            var bomioHips = playerAnim.GetBoneTransform(HumanBodyBones.Hips);
            if (targetHipsWorld.HasValue && bomioHips != null)
            {
                player.transform.position += (targetHipsWorld.Value - bomioHips.position);
            }
            ApplyDemoHandIK(); // [추가] 운동 시작 첫 프레임부터 양손을 손잡이에 정확히 밀착
        }
        else if (pose != null) pose.enabled = true;
        // [추가] 운동 시작과 동시에 자극되는 근육 부위를 보미오 3D 모델에 색칠 시작
        if (muscleHighlighter == null && player != null)
            muscleHighlighter = player.GetComponent<MuscleHighlighter>() ?? player.gameObject.AddComponent<MuscleHighlighter>();
        if (muscleHighlighter != null)
            muscleHighlighter.BeginHighlight(machineName, muscleGroupOverride);
        fpCam.enabled = false; cam.gameObject.SetActive(true);

        if (trainer != null)
        {
            var g = GetEffectiveGuide();
            trainer.StartCoaching(seatPoint, faceT, an);
            trainer.SayCoaching($"{WithExercise(FriendlyMachineName(machineName))}을 시작할게요! {g.part}에 좋아요. {g.howTo}");
        }
    }

    void End(bool quiet = false)
    {
        active = false; InUse = false; AutoDemoMode = false; endedFrame = Time.frameCount;
        if (activeStation == this) activeStation = null;
        holdBtn = false;
        if (exerciseHudRoot != null) exerciseHudRoot.SetActive(false);

        if (pose != null) pose.enabled = false;
        if (muscleHighlighter != null) muscleHighlighter.EndHighlight(); // [추가] 운동 종료 시 근육 하이라이트 해제
        if (playerAnim != null && !string.IsNullOrEmpty(playerAnimState))
        {
            playerAnim.speed = 1f;
            playerAnim.cullingMode = origPlayerCulling;
            playerAnim.Play("Idle Walk Run Blend", 0, 0f);
        }
        cam.gameObject.SetActive(false); fpCam.enabled = true;
        foreach (var r in headParts) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        player.transform.localScale = origPlayerScale;
        player.transform.position = exitPos;
        player.cameraTransform.localRotation = Quaternion.identity;
        cc.enabled = true; player.enabled = true;
        player.SetExerciseUiHidden(false); // [추가] 시점 고정 버튼 복구

        // 운동이 끝나면 손잡이를 원래 자리로 돌리고, 기존 시범 캐릭터를 다시 보이게 하고 시범 애니메이션 재개
        ShiftGrips(false);
        SetDemoVisible(true);
        machine.speed = 1f; machine.enabled = true;
        machine.Play(machineAnimState, 0, 0f);

        VoiceGuide.StopAll(); // 운동을 끝내거나 중간에 나가면 읽던 코칭을 바로 끊고, 늦게 온 Gemini 답도 버린다
        if (trainer != null)
        {
            trainer.StopCoaching();
            // 끝까지 한 경우만 마무리 인사를 한다. 중간에 나가면 말없이 끝낸다.
            if (reps >= targetReps && !quiet)
                trainer.SayCoaching($"{reps}회 모두 하셨어요! 정말 잘하셨습니다. 이제 편하게 쉬세요. 불편한 곳이 있으면 현장 선생님과 먼저 이야기하세요.");
        }

        if (reps > 0)
        {
            SessionLog.Add(FriendlyMachineName(machineName), reps);
            // [수정] 씬 Reload 여부와 무관하게 운동 종료 시 유머 실생활 일러스트 팝업이 100% 뜨도록 호출
            if (!quiet) WorkoutBenefitPopup.ShowOrCreate(machineName, reps, font);
        }
    }
}
