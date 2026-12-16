#if UNITY_EDITOR
using MiriSquat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// 주먹 꽉 쥐기(GripCoach) 화면을 SquatStation 씬의 SquatCanvas 아래에 '씬 오브젝트'로 한 번 만들어 주는 메뉴.
// 실행 중에 코드로 UI를 만들지 않는다. 여기서 만든 Panel_Grip은 씬에 저장되므로 이후에는 인스펙터에서 마음대로 고치면 된다.
// 사용법: SquatStation 씬 열기 -> Tools > 미리와봄 > 주먹 쥐기 UI 만들기 -> Ctrl+S로 씬 저장
public static class GripUiBuilder
{
    const string FontPath = "Assets/Fonts/Freesentation-7Bold.ttf";

    static readonly Color Navy = new Color32(0x20, 0x2C, 0x4D, 0xFF);
    static readonly Color SubNavy = new Color32(0x3A, 0x46, 0x68, 0xFF);
    static readonly Color CardBg = new Color32(0xFF, 0xF9, 0xEC, 0xF2);
    static readonly Color Yellow = new Color32(0xFF, 0xC5, 0x31, 0xFF);
    static readonly Color DarkYellow = new Color32(0xD9, 0x95, 0x00, 0xFF);
    static readonly Color BarBg = new Color32(0xE3, 0xE6, 0xEC, 0xFF);
    static readonly Color Grey = new Color32(0x6B, 0x72, 0x80, 0xFF);

    static Font font;

    [MenuItem("Tools/미리와봄/주먹 쥐기 UI 만들기 (SquatStation)")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("주먹 쥐기 UI", "플레이를 멈춘 뒤 실행해 주세요.", "확인");
            return;
        }

        var canvasGo = GameObject.Find("SquatCanvas");
        if (canvasGo == null)
        {
            EditorUtility.DisplayDialog("주먹 쥐기 UI", "SquatStation 씬을 열고 다시 실행해 주세요. (SquatCanvas를 찾지 못했어요)", "확인");
            return;
        }

        var flow = Object.FindFirstObjectByType<ExperienceFlow>(FindObjectsInactive.Include);
        if (flow == null)
        {
            EditorUtility.DisplayDialog("주먹 쥐기 UI", "씬에서 ExperienceFlow를 찾지 못했어요.", "확인");
            return;
        }

        Transform canvas = canvasGo.transform;
        var old = canvas.Find("Panel_Grip");
        if (old != null)
        {
            bool rebuild = EditorUtility.DisplayDialog("주먹 쥐기 UI",
                "Panel_Grip이 이미 있어요. 지우고 새로 만들까요?\n(인스펙터에서 고친 내용은 사라져요. Ctrl+Z로 되돌릴 수 있어요)",
                "새로 만들기", "취소");
            if (!rebuild) { Selection.activeGameObject = old.gameObject; return; }
            Undo.DestroyObjectImmediate(old.gameObject);
        }

        font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);

        // ── 루트 패널 (화면 전체, 평소 꺼 둠) ─────────────────────
        var panel = NewRect("Panel_Grip", canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var subtitle = canvas.Find("SubtitleBar");
        if (subtitle != null) panel.SetSiblingIndex(subtitle.GetSiblingIndex()); // 자막 막대 아래에 깔리도록

        var card = NewImage("Card_GripBg", panel, new Vector2(0f, 30f), new Vector2(1500f, 820f), CardBg);
        card.raycastTarget = false;

        var title = NewText("Txt_GripTitle", panel, new Vector2(0f, 360f), new Vector2(1400f, 90f), 64, Navy, "주먹 꽉 쥐기");
        var guide = NewText("Txt_GripGuide", panel, new Vector2(0f, 265f), new Vector2(1400f, 110f), 38, SubNavy, "");

        // ── 센서 붙이기 ───────────────────────────────────────────
        var gAttach = NewRect("Group_Attach", panel, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        NewText("Txt_AttachSteps", gAttach, new Vector2(0f, 90f), new Vector2(1200f, 220f), 40, Navy,
            "① 손목과 팔꿈치 사이, 아래팔 안쪽에 센서를 붙여요\n② 손을 편하게 펴고 기다려요\n③ 손목이나 손가락이 아프면 바로 멈춰요");
        var sensorState = NewText("Txt_SensorState", gAttach, new Vector2(0f, -60f), new Vector2(1200f, 70f), 40, DarkYellow, "센서 연결 확인 중이에요");

        // ── 운동 중 (꽉/펴 + 카운트다운 + 횟수 + 피드백) ─────────────
        var gExercise = NewRect("Group_Exercise", panel, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var rep = NewText("Txt_GripRep", gExercise, new Vector2(560f, 360f), new Vector2(320f, 80f), 48, Navy, "0 / 5회");
        rep.alignment = TextAnchor.MiddleRight;
        var phase = NewText("Txt_GripPhase", gExercise, new Vector2(0f, 120f), new Vector2(1400f, 130f), 96, Navy, "꽉 쥐세요!");
        var countdown = NewText("Txt_GripCountdown", gExercise, new Vector2(0f, -15f), new Vector2(400f, 140f), 120, DarkYellow, "3");
        var feedback = NewText("Txt_GripFeedback", gExercise, new Vector2(0f, -310f), new Vector2(1400f, 80f), 44, Navy, "");

        // ── 신호 막대 (센서 붙이기·운동 중에 보임) ─────────────────
        var bar = NewRect("SignalBar", panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -170f), new Vector2(1100f, 70f));
        var barBg = bar.gameObject.AddComponent<Image>();
        barBg.color = BarBg;
        barBg.raycastTarget = false;
        var fillRt = NewRect("Img_SignalFill", bar, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var fill = fillRt.gameObject.AddComponent<Image>();
        fill.color = Yellow;
        fill.raycastTarget = false;
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        fill.fillAmount = 0.3f;
        var lineRt = NewRect("Img_TargetLine", bar, new Vector2(0.45f, 0.5f), new Vector2(0.45f, 0.5f), Vector2.zero, new Vector2(8f, 110f));
        var line = lineRt.gameObject.AddComponent<Image>();
        line.color = Navy;
        line.raycastTarget = false;
        NewText("Txt_TargetLabel", lineRt, new Vector2(0f, 75f), new Vector2(200f, 40f), 28, Navy, "목표");
        var signal = NewText("Txt_SignalLabel", bar, new Vector2(0f, -65f), new Vector2(600f, 50f), 34, SubNavy, "힘 0%");

        // ── 결과 ───────────────────────────────────────────────────
        var gResult = NewRect("Group_Result", panel, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var rSuccess = NewText("Txt_ResultSuccess", gResult, new Vector2(0f, 140f), new Vector2(1400f, 100f), 64, Navy, "3초 유지 성공  0 / 5회");
        var rHold = NewText("Txt_ResultHold", gResult, new Vector2(0f, 40f), new Vector2(1400f, 80f), 48, SubNavy, "평균 유지 시간  0.0초");
        var rComment = NewText("Txt_ResultComment", gResult, new Vector2(0f, -80f), new Vector2(1300f, 120f), 40, Navy, "");
        NewText("Txt_GripFact", gResult, new Vector2(0f, -250f), new Vector2(1300f, 110f), 30, Grey,
            "쥐는 힘(악력)은 어르신 근력을 간단히 살펴보는 지표로 많이 쓰여요.\n이 체험은 근육이 일하는 정도를 보는 연습이에요. 악력(kg) 측정이나 진단이 아니에요.");

        gAttach.gameObject.SetActive(true);
        gExercise.gameObject.SetActive(false);
        gResult.gameObject.SetActive(false);

        // ── GripCoach 붙이고 연결 ────────────────────────────────
        var coach = flow.GetComponent<GripCoach>();
        if (coach == null) coach = Undo.AddComponent<GripCoach>(flow.gameObject);

        var so = new SerializedObject(coach);
        SetRef(so, "flow", flow);
        SetRef(so, "activation", flow.GetComponent<MuscleActivation>() ?? Object.FindFirstObjectByType<MuscleActivation>(FindObjectsInactive.Include));
        SetRef(so, "remoteBridge", flow.GetComponent<RemoteBridge>() ?? Object.FindFirstObjectByType<RemoteBridge>(FindObjectsInactive.Include));
        SetRef(so, "panelGrip", panel.gameObject);
        SetRef(so, "groupAttach", gAttach.gameObject);
        SetRef(so, "groupExercise", gExercise.gameObject);
        SetRef(so, "groupResult", gResult.gameObject);
        SetRef(so, "signalBarRoot", bar.gameObject);
        SetSlot(so, "titleText", title);
        SetSlot(so, "guideText", guide);
        SetSlot(so, "sensorStateText", sensorState);
        SetSlot(so, "phaseText", phase);
        SetSlot(so, "countdownText", countdown);
        SetSlot(so, "repText", rep);
        SetSlot(so, "signalText", signal);
        SetSlot(so, "feedbackText", feedback);
        SetSlot(so, "resultSuccessText", rSuccess);
        SetSlot(so, "resultHoldText", rHold);
        SetSlot(so, "resultCommentText", rComment);
        SetRef(so, "signalFill", fill);
        SetRef(so, "targetLine", lineRt);
        so.ApplyModifiedProperties();

        var fso = new SerializedObject(flow);
        SetRef(fso, "gripCoach", coach);
        fso.ApplyModifiedProperties();

        panel.gameObject.SetActive(false);

        Undo.RegisterCreatedObjectUndo(panel.gameObject, "주먹 쥐기 UI 만들기");
        EditorSceneManager.MarkSceneDirty(canvasGo.scene);
        Selection.activeGameObject = panel.gameObject;
        Debug.Log("[GripUiBuilder] SquatCanvas/Panel_Grip을 만들고 GripCoach를 연결했어요. Ctrl+S로 씬을 저장해 주세요. (Panel_Grip은 평소 꺼져 있고 체험 중에만 켜져요)");
    }

    static RectTransform NewRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = sizeDelta;
        return rt;
    }

    static Image NewImage(string name, Transform parent, Vector2 pos, Vector2 size, Color color)
    {
        var rt = NewRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        img.type = Image.Type.Sliced;
        img.color = color;
        return img;
    }

    static Text NewText(string name, Transform parent, Vector2 pos, Vector2 size, int fontSize, Color color, string value)
    {
        var rt = NewRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
        var t = rt.gameObject.AddComponent<Text>();
        if (font != null) t.font = font;
        t.fontSize = fontSize;
        t.color = color;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.lineSpacing = 1.1f;
        t.raycastTarget = false;
        t.text = value;
        return t;
    }

    static void SetRef(SerializedObject so, string prop, Object value)
    {
        var p = so.FindProperty(prop);
        if (p != null) p.objectReferenceValue = value;
        else Debug.LogWarning($"[GripUiBuilder] {so.targetObject.GetType().Name}.{prop} 필드를 찾지 못했어요.");
    }

    static void SetSlot(SerializedObject so, string slot, Text text)
    {
        var p = so.FindProperty(slot + ".legacy");
        if (p != null) p.objectReferenceValue = text;
        else Debug.LogWarning($"[GripUiBuilder] {slot}.legacy 필드를 찾지 못했어요.");
    }
}
#endif
