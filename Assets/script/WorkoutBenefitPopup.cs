using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// [추가] 기구 운동 완료 시 "이 운동이 일상 어디에 좋은지" 유머러스한 문구 + 일러스트 카드를 띄워 주는 팝업
// 인스펙터에서 이미지(Sprite) 5장과 UI 텍스트를 자유롭게 교체·수정할 수 있습니다.
public class WorkoutBenefitPopup : MonoBehaviour
{
    public static WorkoutBenefitPopup Instance { get; private set; }

    [Header("▼ [팝업 UI 연결]")]
    [SerializeField] GameObject popupRoot;
    [SerializeField] Image illustrationImage;
    [SerializeField] Text titleText;
    [SerializeField] Text humorHeadlineText;
    [SerializeField] Text lifeDetailText;

    [Header("▼ [부위별 유머 일러스트 (인스펙터에서 자유 교체)]")]
    [SerializeField] Sprite spriteArm;
    [SerializeField] Sprite spriteChest;
    [SerializeField] Sprite spriteBack;
    [SerializeField] Sprite spriteLegs;
    [SerializeField] Sprite spriteCardio;

    bool isOpen;
    float openedAt; // [추가] 운동 종료 직후 같은 프레임 키 입력으로 팝업이 즉시 닫히는 현상 방지

    public static bool AnyOpen => Instance != null && Instance.isOpen; // [추가] 아이패드 리모컨에서 유머 팝업 열림 감지
    public static void CloseIfOpen() { if (Instance != null && Instance.isOpen) Instance.Close(); } // [추가] 아이패드 닫기 버튼 연동

    void Awake()
    {
        Instance = this;
        if (popupRoot != null) popupRoot.SetActive(false);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (!isOpen) return;
        if (Time.unscaledTime - openedAt < 0.5f) return; // 열린 직후 0.5초간 키보드 닫힘 방지
        var kb = Keyboard.current;
        if (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
            Close();
    }

    // [추가] 씬에 WorkoutBenefitSystem이 있으면 그 UI를 쓰고, 아직 씬 Reload 전이라도 즉시 팝업을 생성해 보여 준다
    public static void ShowOrCreate(string rawMachineName, int reps, Font fallbackFont = null)
    {
        var popup = Instance ?? FindFirstObjectByType<WorkoutBenefitPopup>(FindObjectsInactive.Include);
        if (popup == null)
            popup = CreateRuntimePopup(fallbackFont);
        popup.Show(rawMachineName, reps);
    }

    static WorkoutBenefitPopup CreateRuntimePopup(Font font)
    {
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var canvas = UiKit.MakeCanvas("WorkoutBenefitCanvas", 120);
        var host = canvas.gameObject;
        var comp = host.AddComponent<WorkoutBenefitPopup>();
        comp.spriteArm    = Resources.Load<Sprite>("LifeBenefit/Benefit_Arm");
        comp.spriteChest  = Resources.Load<Sprite>("LifeBenefit/Benefit_Chest");
        comp.spriteBack   = Resources.Load<Sprite>("LifeBenefit/Benefit_Back");
        comp.spriteLegs   = Resources.Load<Sprite>("LifeBenefit/Benefit_Legs");
        comp.spriteCardio = Resources.Load<Sprite>("LifeBenefit/Benefit_Cardio");

        // 어두운 배경 오버레이 + 중앙 카드
        var overlay = UiKit.Panel(canvas.transform, new Vector2(2200, 1400), Vector2.zero, new Color(0.03f, 0.05f, 0.09f, 0.78f));
        var card = UiKit.Panel(overlay.transform, new Vector2(1180, 620), new Vector2(0, 10), new Color(0.11f, 0.16f, 0.25f, 0.98f));

        // 왼쪽 일러스트
        var imgGo = new GameObject("Img_Illustration", typeof(RectTransform), typeof(Image));
        imgGo.transform.SetParent(card.transform, false);
        var imgRt = imgGo.GetComponent<RectTransform>();
        imgRt.sizeDelta = new Vector2(390, 390);
        imgRt.anchoredPosition = new Vector2(-345, 25);
        var illu = imgGo.GetComponent<Image>();
        illu.preserveAspect = true;

        // 오른쪽 텍스트 3줄
        var title = UiKit.Label(card.transform, font, "", 40, new Vector2(640, 70), new Vector2(210, 185), TextAnchor.MiddleLeft);
        title.color = new Color(1f, 0.86f, 0.30f, 1f);
        var humor = UiKit.Label(card.transform, font, "", 38, new Vector2(640, 150), new Vector2(210, 65), TextAnchor.MiddleLeft);
        humor.color = Color.white;
        var detail = UiKit.Label(card.transform, font, "", 28, new Vector2(640, 130), new Vector2(210, -75), TextAnchor.MiddleLeft);
        detail.color = new Color(0.72f, 0.96f, 0.86f, 1f);

        // 하단 닫기 버튼
        var closeBtn = UiKit.Btn(card.transform, font, "좋아요! 계속하기", 34, new Vector2(420, 78), new Vector2(0, -245), new Color(0.12f, 0.65f, 0.49f, 1f));
        closeBtn.onClick.AddListener(comp.Close);

        comp.popupRoot = overlay.gameObject;
        comp.illustrationImage = illu;
        comp.titleText = title;
        comp.humorHeadlineText = humor;
        comp.lifeDetailText = detail;
        overlay.gameObject.SetActive(false);
        return comp;
    }

    // [추가] ExerciseStation.End()에서 reps > 0일 때 호출
    public void Show(string rawMachineName, int reps)
    {
        if (popupRoot == null)
        {
            Debug.LogWarning("[WorkoutBenefitPopup] popupRoot가 비어 있어 팝업을 띄울 수 없습니다.");
            return;
        }

        string niceName = ExerciseStation.FriendlyMachineName(rawMachineName);
        GetBenefit(rawMachineName ?? "", out string headline, out string detail, out Sprite sprite);

        if (titleText != null) titleText.text = $"{niceName}  {reps}회 완료! 🎉";
        if (humorHeadlineText != null) humorHeadlineText.text = headline;
        if (lifeDetailText != null) lifeDetailText.text = detail;
        if (illustrationImage != null)
        {
            illustrationImage.sprite = sprite;
            illustrationImage.preserveAspect = true;
            illustrationImage.gameObject.SetActive(sprite != null);
        }

        openedAt = Time.unscaledTime;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Debug.Log($"[WorkoutBenefitPopup] 표시: {niceName} {reps}회 — {headline}");

        if (!isOpen)
        {
            isOpen = true;
            popupRoot.SetActive(true);
            PlayerFreeze.Push();
        }
    }

    // [추가] 확인 버튼 OnClick()에 연결
    public void Close()
    {
        if (!isOpen) return;
        isOpen = false;
        if (popupRoot != null) popupRoot.SetActive(false);
        PlayerFreeze.Pop();
    }

    void GetBenefit(string n, out string headline, out string detail, out Sprite sprite)
    {
        if (n.Contains("암컬"))
        {
            headline = "고스톱 패 찰지게 딱! 3시간 쳐도 팔이 안 저려요!";
            detail = "팔 앞쪽 힘이 짱짱해지면 명절 고스톱 판에서 3고 외칠 때도, 무거운 수박 들 때도 팔이 끄떡없어요!";
            sprite = spriteArm;
            return;
        }
        if (n.Contains("체스트"))
        {
            headline = "안 열리는 김치통·잼 뚜껑? 이젠 내가 집안 해결사!";
            detail = "가슴과 팔 미는 힘이 세지면 꽉 잠긴 김치통도, 무거운 아파트 현관문도 한 손으로 슥~ 열려요!";
            sprite = spriteChest;
            return;
        }
        if (n.Contains("벤치프레스"))
        {
            headline = "무거운 이불 팡팡~ 손주 번쩍 안아 올려도 거뜬해요!";
            detail = "가슴과 어깨 힘이 단단해지면 아침에 이불 갤 때도, 손주 비행기 태워 줄 때도 힘이 쏙 들어와요!";
            sprite = spriteChest;
            return;
        }
        if (n.Contains("랫풀"))
        {
            headline = "동창회 나가면 '어머, 10년 젊어졌네!' 소리 들어요!";
            detail = "굽었던 등과 어깨가 쫙 펴지면 옷 태가 확 살아나고, 걸음걸이부터 시원시원하고 당당해져요!";
            sprite = spriteBack;
            return;
        }
        if (n.Contains("풀업") || n.Contains("턱걸이"))
        {
            headline = "버스 급정거에도 손잡이 철벽 방어! 미동도 안 해요!";
            detail = "등 위쪽과 손아귀 힘이 꽉 잡혀서 흔들리는 버스·지하철에서도 한 손으로 여유롭게 버텨요!";
            sprite = spriteBack;
            return;
        }
        if (n.Contains("어덕션"))
        {
            headline = "지하철 빈자리 쟁탈전 우승 예약! 흔들림 없는 중심!";
            detail = "허벅지 안쪽이 탄탄해지면 붐비는 지하철이 덜컹거려도 두 발로 딱 버티고 중심을 잘 잡아요!";
            sprite = spriteLegs;
            return;
        }
        if (n.Contains("익스텐션"))
        {
            headline = "양반다리했다가 번쩍! '아이고 무릎이야' 소리 안녕~";
            detail = "허벅지 앞쪽이 무릎을 든든하게 지켜 줘서, 방바닥에서 일어날 때도 계단 오를 때도 끄떡없어요!";
            sprite = spriteLegs;
            return;
        }
        if (n.Contains("레그컬"))
        {
            headline = "동네 마실 2시간도 거뜬! 친구들 중 내가 제일 쌩쌩해요!";
            detail = "허벅지 뒤쪽이 튼튼해지면 걸을 때 무릎 충격이 줄어들어, 산책 끝나고도 다리가 가뿐해요!";
            sprite = spriteLegs;
            return;
        }
        if (n.Contains("레그프레스") || n.Contains("스쿼트"))
        {
            headline = "소파·방바닥에서 로켓 발사! 일어날 때 짚을 게 필요 없어요!";
            detail = "허벅지와 엉덩이 힘이 꽉 차면 낮은 의자나 방바닥에서도 반동 없이 한 번에 번쩍 일어나요!";
            sprite = spriteLegs;
            return;
        }
        if (n.Contains("계단") || n.Contains("스텝밀"))
        {
            headline = "동네 뒷산 약수터 1등 도착! 정상에서 여유롭게 커피 한 잔!";
            detail = "숨 차는 체력과 다리 힘이 함께 길러져, 나들이나 여행 가실 때 제일 앞에서 척척 걸으실 수 있어요!";
            sprite = spriteCardio;
            return;
        }

        headline = "오늘 운동 한 번으로 내일 걸음이 깃털처럼 가벼워져요!";
        detail = "꾸준히 몸을 움직이시면 일상생활의 모든 동작이 훨씬 편안하고 활기차져요.";
        sprite = spriteLegs;
    }
}
