#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// 맞춤 코스 시범 영상 창(DemoVideoCanvas)을 AIGym 씬에 '씬 오브젝트'로 한 번 만들어 주는 메뉴. 실행 중에 코드로 UI를 만들지 않는다.
// 만든 뒤에는 인스펙터에서 고치면 된다. 배치 모드: -executeMethod DemoVideoUiBuilder.BuildInAIGym (씬을 열고 만든 뒤 저장)
public static class DemoVideoUiBuilder
{
    const string ScenePath = "Assets/Scenes/AIGym.unity";
    const string FontPath = "Assets/Fonts/Freesentation-7Bold.ttf";

    static readonly Color Navy = new Color32(0x20, 0x2C, 0x4D, 0xFF);
    static readonly Color CardBg = new Color32(0xFF, 0xF9, 0xEC, 0xFF);
    static readonly Color Yellow = new Color32(0xFF, 0xC5, 0x31, 0xFF);
    static Font font;

    public static void BuildInAIGym()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Build();
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[DemoVideoUiBuilder] AIGym 씬에 DemoVideoCanvas를 만들고 저장했어요");
    }

    [MenuItem("Tools/미리와봄/시범 영상 창 만들기 (AIGym)")]
    public static void Build()
    {
        var old = GameObject.Find("DemoVideoCanvas");
        if (old != null) Object.DestroyImmediate(old);
        font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);

        var canvasGo = new GameObject("DemoVideoCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500; // 온보딩·코스 카드보다 위
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var player = canvasGo.AddComponent<HomeDemoPlayer>();
        var panelComp = canvasGo.AddComponent<DemoVideoPanel>();

        var panel = NewImage("Panel_DemoVideo", canvasGo.transform, Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0.7f));
        Stretch(panel.rectTransform);
        var card = NewImage("Card", panel.transform, Vector2.zero, new Vector2(1400, 960), CardBg);
        var title = NewText("Title", card.transform, new Vector2(0, 410), new Vector2(1300, 80), 56, Navy, "시범 영상");
        NewImage("VideoBg", card.transform, new Vector2(0, 10), new Vector2(1280, 720), Color.black);
        var raw = new GameObject("Video", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        Place(raw.rectTransform, card.transform, new Vector2(0, 10), new Vector2(1280, 720));
        raw.enabled = false;
        var placeholder = NewText("Placeholder", card.transform, new Vector2(0, 10), new Vector2(1200, 300), 44, Color.white, "");
        // 리모컨 gym_video 버튼과 같은 이름·순서
        var prev = NewButton("Btn_Prev", card.transform, new Vector2(-495, -420), "< 이전 단계", Yellow, Navy);
        var replay = NewButton("Btn_Replay", card.transform, new Vector2(-165, -420), "다시 보기", Yellow, Navy);
        var next = NewButton("Btn_Next", card.transform, new Vector2(165, -420), "다음 단계 >", Yellow, Navy);
        var close = NewButton("Btn_Close", card.transform, new Vector2(495, -420), "닫기", Navy, Color.white);
        UnityEventTools.AddPersistentListener(prev.onClick, panelComp.Prev);
        UnityEventTools.AddPersistentListener(replay.onClick, panelComp.Replay);
        UnityEventTools.AddPersistentListener(next.onClick, panelComp.Next);
        UnityEventTools.AddPersistentListener(close.onClick, panelComp.Close);

        var so = new SerializedObject(panelComp);
        so.FindProperty("panel").objectReferenceValue = panel.gameObject;
        so.FindProperty("video").objectReferenceValue = raw;
        so.FindProperty("title").objectReferenceValue = title;
        so.FindProperty("placeholder").objectReferenceValue = placeholder;
        so.FindProperty("player").objectReferenceValue = player;
        so.FindProperty("prevButton").objectReferenceValue = prev;
        so.FindProperty("nextButton").objectReferenceValue = next;
        so.ApplyModifiedPropertiesWithoutUndo();

        panel.gameObject.SetActive(false);
        EditorSceneManager.MarkSceneDirty(canvasGo.scene);
        Selection.activeGameObject = canvasGo;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }

    static void Place(RectTransform rt, Transform parent, Vector2 pos, Vector2 size)
    {
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    static Image NewImage(string name, Transform parent, Vector2 pos, Vector2 size, Color color)
    {
        var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        Place(img.rectTransform, parent, pos, size);
        img.color = color;
        return img;
    }

    static Text NewText(string name, Transform parent, Vector2 pos, Vector2 size, int fontSize, Color color, string value)
    {
        var t = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        Place(t.rectTransform, parent, pos, size);
        t.font = font;
        t.fontSize = fontSize;
        t.color = color;
        t.alignment = TextAnchor.MiddleCenter;
        t.raycastTarget = false;
        t.text = value;
        return t;
    }

    static Button NewButton(string name, Transform parent, Vector2 pos, string label, Color bg, Color fg)
    {
        var img = NewImage(name, parent, pos, new Vector2(310, 110), bg);
        img.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        img.type = Image.Type.Sliced;
        var btn = img.gameObject.AddComponent<Button>();
        NewText("Text", img.transform, Vector2.zero, new Vector2(310, 110), 44, fg, label);
        return btn;
    }
}
#endif
