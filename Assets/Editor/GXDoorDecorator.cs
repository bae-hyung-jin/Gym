using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// AIGym 씬의 GX룸 이동용 회색 큐브(03_Environment/Panel)를
// 실제 헬스장 강화유리문 + 금속 프레임 + GX룸 안내 포스터 + '새 단장 공사 중(입장 제한)' 표지판으로 꾸민다.
[InitializeOnLoad]
public static class GXDoorDecorator
{
    const string DecorRootName = "GX_GlassDoor_Decor";
    const string UserRevertedPrefKey = "MiriWaBom.GXDoorDecorator.UserRevertedV1";

    const string GlassMatPath = "Assets/M/GlassMat.mat";
    const string FrameMatPath = "Assets/M/SwitchMetalMat.mat";
    const string ChromeMatPath = "Assets/Materials/M_Chrome.mat";
    const string SignBodyMatPath = "Assets/M/SignBody.mat";
    const string AmberMatPath = "Assets/Materials/M_Accent_Amber.mat";

    const string PosterImgPath = "Assets/img/GXRoom_Poster.jpg";
    const string RoundedSpritePath = "Assets/img/RoundedRect.png";
    const string FontBoldPath = "Assets/Fonts/Freesentation-7Bold.ttf";
    const string FontExtraBoldPath = "Assets/Fonts/Freesentation-8ExtraBold.ttf";
    const string FontMediumPath = "Assets/Fonts/Freesentation-5Medium.ttf";

    static GXDoorDecorator()
    {
        EditorApplication.delayCall += TryAutoApplyIfMissing;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        EditorSceneManager.sceneOpened += OnSceneOpened;
    }

    static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode)
        {
            EditorApplication.delayCall += TryAutoApplyIfMissing;
        }
    }

    static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        if (scene.IsValid() && scene.name == "AIGym")
        {
            EditorApplication.delayCall += TryAutoApplyIfMissing;
        }
    }

    static void TryAutoApplyIfMissing()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) return;
        if (EditorPrefs.GetBool(UserRevertedPrefKey, false)) return;

        Scene activeScene = SceneManager.GetActiveScene();
        if (!activeScene.IsValid() || activeScene.name != "AIGym") return;

        GameObject panel = FindTargetPanel();
        if (panel == null) return;

        if (panel.transform.Find(DecorRootName) == null)
        {
            ApplyDecoration(blockEntry: true, focusInScene: false);
        }
    }

    [MenuItem("Tools/GX룸 유리문/1. 유리문 + 공사중 배너 적용 (입장 차단)", false, 10)]
    public static void ApplyClosedConstructionDoor()
    {
        ApplyDecoration(blockEntry: true, focusInScene: true);
    }

    [MenuItem("Tools/GX룸 유리문/2. 공사 완료 전환 (입장 허용)", false, 11)]
    public static void ApplyOpenPortalDoor()
    {
        ApplyDecoration(blockEntry: false, focusInScene: true);
    }

    [MenuItem("Tools/GX룸 유리문/3. 원래 회색 큐브로 되돌리기", false, 30)]
    public static void RevertToOriginalCube()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[GX룸 유리문] 플레이 모드를 종료한 뒤 실행해 주세요.");
            return;
        }

        GameObject panel = FindTargetPanel();
        if (panel == null)
        {
            Debug.LogError("[GX룸 유리문] 현재 씬에서 '03_Environment/Panel' 오브젝트를 찾지 못했습니다. AIGym 씬을 열어 주세요.");
            return;
        }

        Undo.SetCurrentGroupName("Revert GX Glass Door");
        int undoGroup = Undo.GetCurrentGroup();

        Transform existing = panel.transform.Find(DecorRootName);
        if (existing != null)
        {
            Undo.DestroyObjectImmediate(existing.gameObject);
        }

        MeshRenderer mr = panel.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            Undo.RecordObject(mr, "Restore Panel Renderer");
            mr.enabled = true;
        }

        BoxCollider box = panel.GetComponent<BoxCollider>();
        if (box != null)
        {
            Undo.RecordObject(box, "Restore Panel Trigger");
            box.enabled = true;
            box.isTrigger = true;
        }

        SetPortalScriptEnabled(panel, true);

        EditorPrefs.SetBool(UserRevertedPrefKey, true);
        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(panel.scene);
        EditorSceneManager.SaveScene(panel.scene);
        Debug.Log("[GX룸 유리문] 원래 회색 큐브(입장 가능) 상태로 되돌리고 씬을 저장했습니다.");
    }

    static void ApplyDecoration(bool blockEntry, bool focusInScene)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[GX룸 유리문] 플레이 모드를 종료한 뒤 실행해 주세요.");
            return;
        }

        GameObject panel = FindTargetPanel();
        if (panel == null)
        {
            Debug.LogError("[GX룸 유리문] 현재 씬에서 '03_Environment/Panel' 오브젝트를 찾지 못했습니다. AIGym 씬을 열어 주세요.");
            return;
        }

        EditorPrefs.SetBool(UserRevertedPrefKey, false);
        EnsurePosterTextureSettings();

        Undo.SetCurrentGroupName("Decorate GX Glass Door");
        int undoGroup = Undo.GetCurrentGroup();

        // 1) 기존 회색 큐브 렌더러 숨김 + 입장 차단(물리 벽) 또는 허용(트리거) 전환
        MeshRenderer panelRenderer = panel.GetComponent<MeshRenderer>();
        if (panelRenderer != null)
        {
            Undo.RecordObject(panelRenderer, "Hide Grey Cube Renderer");
            panelRenderer.enabled = false;
        }

        BoxCollider panelCollider = panel.GetComponent<BoxCollider>();
        if (panelCollider != null)
        {
            Undo.RecordObject(panelCollider, "Configure GX Door Collider");
            panelCollider.enabled = true;
            panelCollider.isTrigger = !blockEntry; // true면 통과 불가 유리문, false면 닿았을 때 씬 이동
        }

        SetPortalScriptEnabled(panel, !blockEntry);

        // 기존 장식이 있으면 교체
        Transform oldDecor = panel.transform.Find(DecorRootName);
        if (oldDecor != null)
        {
            Undo.DestroyObjectImmediate(oldDecor.gameObject);
        }

        // 2) 비균등 스케일(2.2, 2.5, 0.4) 보정 루트 생성 -> 내부 1유닛 = 정확히 1m
        Vector3 pScale = panel.transform.localScale;
        float width = Mathf.Max(0.5f, Mathf.Abs(pScale.x));   // 기본 2.2m
        float height = Mathf.Max(0.5f, Mathf.Abs(pScale.y));  // 기본 2.5m
        float depth = Mathf.Max(0.05f, Mathf.Abs(pScale.z));  // 기본 0.4m

        GameObject rootGo = new GameObject(DecorRootName);
        Undo.RegisterCreatedObjectUndo(rootGo, "Create GX Glass Door Decor");
        Transform root = rootGo.transform;
        root.SetParent(panel.transform, false);
        root.localPosition = Vector3.zero;
        root.localRotation = Quaternion.identity;
        root.localScale = new Vector3(
            1f / (Mathf.Approximately(pScale.x, 0f) ? 1f : pScale.x),
            1f / (Mathf.Approximately(pScale.y, 0f) ? 1f : pScale.y),
            1f / (Mathf.Approximately(pScale.z, 0f) ? 1f : pScale.z)
        );

        // 3) 프로젝트 머티리얼 & 폰트 로드
        Material glassMat = AssetDatabase.LoadAssetAtPath<Material>(GlassMatPath);
        Material frameMat = AssetDatabase.LoadAssetAtPath<Material>(FrameMatPath);
        Material chromeMat = AssetDatabase.LoadAssetAtPath<Material>(ChromeMatPath) ?? frameMat;
        Material signBodyMat = AssetDatabase.LoadAssetAtPath<Material>(SignBodyMatPath) ?? frameMat;
        Material amberMat = AssetDatabase.LoadAssetAtPath<Material>(AmberMatPath) ?? frameMat;

        Texture2D posterTex = AssetDatabase.LoadAssetAtPath<Texture2D>(PosterImgPath);
        Sprite roundedSprite = AssetDatabase.LoadAssetAtPath<Sprite>(RoundedSpritePath);
        Font fontBold = AssetDatabase.LoadAssetAtPath<Font>(FontBoldPath) ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Font fontExtraBold = AssetDatabase.LoadAssetAtPath<Font>(FontExtraBoldPath) ?? fontBold;
        Font fontMedium = AssetDatabase.LoadAssetAtPath<Font>(FontMediumPath) ?? fontBold;

        // 4) 금속 문틀 + 강화유리 도어 조립 (단위: m)
        float halfW = width * 0.5f;   // 1.10m
        float halfH = height * 0.5f;  // 1.25m
        float pillarW = 0.08f;
        float topBarH = 0.08f;
        float bottomBarH = 0.06f;
        float frameD = Mathf.Min(depth, 0.18f);

        // 외곽 프레임 (좌·우 기둥, 상단 프레임, 하단 스텐 문지방)
        CreatePart("Frame_Left", PrimitiveType.Cube, root,
            new Vector3(-halfW + pillarW * 0.5f, 0f, 0f),
            new Vector3(pillarW, height, frameD), frameMat);

        CreatePart("Frame_Right", PrimitiveType.Cube, root,
            new Vector3(halfW - pillarW * 0.5f, 0f, 0f),
            new Vector3(pillarW, height, frameD), frameMat);

        CreatePart("Frame_Top", PrimitiveType.Cube, root,
            new Vector3(0f, halfH - topBarH * 0.5f, 0f),
            new Vector3(width, topBarH, frameD), frameMat);

        CreatePart("Frame_BottomThreshold", PrimitiveType.Cube, root,
            new Vector3(0f, -halfH + bottomBarH * 0.5f, 0f),
            new Vector3(width, bottomBarH, frameD), chromeMat);

        // 상단 간판 박스 & 가로 바
        float innerW = width - pillarW * 2f; // 2.04m
        float signH = 0.25f;
        float signCenterY = halfH - topBarH - signH * 0.5f; // +1.045m
        float transomH = 0.05f;
        float transomY = signCenterY - signH * 0.5f - transomH * 0.5f; // +0.895m
        float signD = Mathf.Min(frameD - 0.04f, 0.12f);

        CreatePart("Header_SignBody", PrimitiveType.Cube, root,
            new Vector3(0f, signCenterY, 0f),
            new Vector3(innerW, signH, signD), signBodyMat);

        CreatePart("Header_TransomBar", PrimitiveType.Cube, root,
            new Vector3(0f, transomY, 0f),
            new Vector3(innerW, transomH, frameD), frameMat);

        // 좌·우 반투명 강화유리 도어 (GlassMat.mat 활용)
        float glassTopY = transomY - transomH * 0.5f;     // +0.87m
        float glassBottomY = -halfH + bottomBarH;         // -1.19m
        float glassH = glassTopY - glassBottomY;          // 2.06m
        float glassCenterY = (glassTopY + glassBottomY) * 0.5f; // -0.16m
        float leafGap = 0.014f;
        float leafW = (innerW - leafGap) * 0.5f;          // 약 1.013m

        CreatePart("Glass_DoorLeft", PrimitiveType.Cube, root,
            new Vector3(-(leafW + leafGap) * 0.5f, glassCenterY, 0f),
            new Vector3(leafW, glassH, 0.024f), glassMat, castShadows: false);

        CreatePart("Glass_DoorRight", PrimitiveType.Cube, root,
            new Vector3((leafW + leafGap) * 0.5f, glassCenterY, 0f),
            new Vector3(leafW, glassH, 0.024f), glassMat, castShadows: false);

        // 가운데 맞닿는 실링 바
        CreatePart("Glass_CenterSeam", PrimitiveType.Cube, root,
            new Vector3(0f, glassCenterY, 0f),
            new Vector3(0.014f, glassH, 0.032f), frameMat);

        // 실제 헬스장 강화유리문 코너 패치 피팅(금속 힌지 클램프) 4곳
        float patchW = 0.16f;
        float patchH = 0.085f;
        float patchX = innerW * 0.5f - patchW * 0.5f - 0.01f;
        CreatePart("Fitting_TopLeft", PrimitiveType.Cube, root,
            new Vector3(-patchX, glassTopY - patchH * 0.5f - 0.005f, 0f),
            new Vector3(patchW, patchH, 0.046f), chromeMat);
        CreatePart("Fitting_TopRight", PrimitiveType.Cube, root,
            new Vector3(patchX, glassTopY - patchH * 0.5f - 0.005f, 0f),
            new Vector3(patchW, patchH, 0.046f), chromeMat);
        CreatePart("Fitting_BottomLeft", PrimitiveType.Cube, root,
            new Vector3(-patchX, glassBottomY + patchH * 0.5f + 0.005f, 0f),
            new Vector3(patchW, patchH, 0.046f), chromeMat);
        CreatePart("Fitting_BottomRight", PrimitiveType.Cube, root,
            new Vector3(patchX, glassBottomY + patchH * 0.5f + 0.005f, 0f),
            new Vector3(patchW, patchH, 0.046f), chromeMat);

        // 유리문 하단 안전 충돌방지 띠
        CreatePart("SafetyBand_Left", PrimitiveType.Cube, root,
            new Vector3(-(leafW + leafGap) * 0.5f, -0.68f, 0f),
            new Vector3(leafW - 0.04f, 0.035f, 0.028f), chromeMat);
        CreatePart("SafetyBand_Right", PrimitiveType.Cube, root,
            new Vector3((leafW + leafGap) * 0.5f, -0.68f, 0f),
            new Vector3(leafW - 0.04f, 0.035f, 0.028f), chromeMat);

        // 스테인리스 손잡이 (포스터 아래 허리 높이 y = -0.35m, 앞·뒤 양면 부착)
        float handleY = -0.36f;
        BuildDoorHandlePair(root, -0.085f, handleY, chromeMat);
        BuildDoorHandlePair(root, 0.085f, handleY, chromeMat);

        // 공사중일 때 손잡이 사이 귀여운 호박색 잠금 포인트 바
        if (blockEntry)
        {
            CreatePart("Construction_LockBar", PrimitiveType.Cube, root,
                new Vector3(0f, handleY, 0f),
                new Vector3(0.24f, 0.042f, 0.125f), amberMat);
        }

        // 5) 유리문 정중앙 포스터 보드 + 앞/뒤 양면 안내 UI (어느 방향에서 접근해도 정면으로 보임)
        float posterCenterY = 0.30f; // 월드 기준 약 1.50m (1인칭 눈높이 정면)
        float boardW = 0.85f;
        float boardH = 0.95f;
        float boardD = 0.038f;

        CreatePart("Poster_BackingBoard", PrimitiveType.Cube, root,
            new Vector3(0f, posterCenterY, 0f),
            new Vector3(boardW, boardH, boardD), signBodyMat);

        float headerZ = signD * 0.5f + 0.003f;
        BuildHeaderSignCanvas(root, "HeaderSign_Front", new Vector3(0f, signCenterY, -headerZ), Quaternion.identity,
            innerW - 0.04f, signH - 0.02f, roundedSprite, fontBold, fontExtraBold, blockEntry);
        BuildHeaderSignCanvas(root, "HeaderSign_Back", new Vector3(0f, signCenterY, headerZ), Quaternion.Euler(0f, 180f, 0f),
            innerW - 0.04f, signH - 0.02f, roundedSprite, fontBold, fontExtraBold, blockEntry);

        float posterZ = boardD * 0.5f + 0.003f;
        BuildCenterPosterCanvas(root, "CenterPoster_Front", new Vector3(0f, posterCenterY, -posterZ), Quaternion.identity,
            posterTex, roundedSprite, fontBold, fontExtraBold, fontMedium, blockEntry);
        BuildCenterPosterCanvas(root, "CenterPoster_Back", new Vector3(0f, posterCenterY, posterZ), Quaternion.Euler(0f, 180f, 0f),
            posterTex, roundedSprite, fontBold, fontExtraBold, fontMedium, blockEntry);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(panel.scene);
        EditorSceneManager.SaveScene(panel.scene);

        if (focusInScene)
        {
            Selection.activeGameObject = panel;
            if (SceneView.lastActiveSceneView != null)
            {
                SceneView.lastActiveSceneView.Frame(new Bounds(panel.transform.position, new Vector3(3.2f, 3.0f, 3.2f)), false);
            }
        }

        string modeText = blockEntry ? "입장 차단 (새 단장 공사 중)" : "입장 허용 (GXStudio 연결)";
        Debug.Log($"[GX룸 유리문] 꾸미기 적용 및 AIGym 씬 자동 저장 완료! 상태: {modeText}");
    }

    static void BuildDoorHandlePair(Transform root, float x, float centerY, Material chromeMat)
    {
        string side = x < 0f ? "L" : "R";
        // 앞(-Z) / 뒤(+Z) 수직 손잡이 봉 (Cylinder 기본 높이 2 -> scale.y 0.15 = 30cm)
        CreatePart($"Handle_{side}_Front", PrimitiveType.Cylinder, root,
            new Vector3(x, centerY, -0.055f),
            new Vector3(0.026f, 0.15f, 0.026f), chromeMat);
        CreatePart($"Handle_{side}_Back", PrimitiveType.Cylinder, root,
            new Vector3(x, centerY, 0.055f),
            new Vector3(0.026f, 0.15f, 0.026f), chromeMat);

        // 유리와 연결되는 상·하 브래킷
        CreatePart($"HandleBracket_{side}_Top", PrimitiveType.Cube, root,
            new Vector3(x, centerY + 0.11f, 0f),
            new Vector3(0.022f, 0.022f, 0.11f), chromeMat);
        CreatePart($"HandleBracket_{side}_Bottom", PrimitiveType.Cube, root,
            new Vector3(x, centerY - 0.11f, 0f),
            new Vector3(0.022f, 0.022f, 0.11f), chromeMat);
    }

    static void BuildHeaderSignCanvas(
        Transform parent,
        string name,
        Vector3 localPos,
        Quaternion localRot,
        float widthMeters,
        float heightMeters,
        Sprite roundedSprite,
        Font fontBold,
        Font fontExtraBold,
        bool blockEntry)
    {
        Vector2 pxSize = new Vector2(Mathf.Round(widthMeters * 1000f), Mathf.Round(heightMeters * 1000f));
        RectTransform canvasRect = CreateWorldCanvas(parent, name, localPos, localRot, pxSize, 0.001f);

        CreateSlicedImage(canvasRect, "Bg", pxSize, Vector2.zero, new Color(0.09f, 0.12f, 0.18f, 1f), roundedSprite, 3.2f);

        // 왼쪽 민트 태그
        RectTransform leftBadge = CreateSlicedImage(canvasRect, "Tag_GX", new Vector2(300f, 108f), new Vector2(-780f, 0f),
            new Color(0.13f, 0.76f, 0.60f, 1f), roundedSprite, 4.2f);
        CreateText(leftBadge, "Label", "GX ROOM", fontExtraBold, 40, new Vector2(280f, 96f), Vector2.zero, new Color(0.06f, 0.11f, 0.15f, 1f));

        // 중앙 메인 타이틀
        CreateText(canvasRect, "MainTitle", "GX룸 · 단체 스트레칭실", fontBold, 68, new Vector2(1020f, 150f), new Vector2(-40f, 0f),
            new Color(0.97f, 0.98f, 1f, 1f));

        // 오른쪽 공사중/운영중 상태 배지
        Color statusBg = blockEntry ? new Color(1.0f, 0.78f, 0.12f, 1f) : new Color(0.16f, 0.82f, 0.62f, 1f);
        string statusStr = blockEntry ? "🚧 단장 공사 중" : "✨ 입장 가능";
        RectTransform rightBadge = CreateSlicedImage(canvasRect, "StatusBadge", new Vector2(390f, 112f), new Vector2(730f, 0f),
            statusBg, roundedSprite, 4.2f);
        CreateText(rightBadge, "StatusText", statusStr, fontExtraBold, 42, new Vector2(370f, 100f), Vector2.zero,
            new Color(0.10f, 0.12f, 0.16f, 1f));
    }

    static void BuildCenterPosterCanvas(
        Transform parent,
        string name,
        Vector3 localPos,
        Quaternion localRot,
        Texture2D posterTex,
        Sprite roundedSprite,
        Font fontBold,
        Font fontExtraBold,
        Font fontMedium,
        bool blockEntry)
    {
        Vector2 cardSize = new Vector2(820f, 920f);
        RectTransform canvasRect = CreateWorldCanvas(parent, name, localPos, localRot, cardSize, 0.001f);

        // 포스터 외곽 카드 배경
        CreateSlicedImage(canvasRect, "CardOuter", cardSize, Vector2.zero, new Color(0.97f, 0.98f, 0.99f, 1f), roundedSprite, 2.2f);

        // 1) 상단 귀여운 공사중/오픈 배너
        Color topBannerColor = blockEntry ? new Color(1.0f, 0.83f, 0.23f, 1f) : new Color(0.22f, 0.85f, 0.66f, 1f);
        string topBannerTitle = blockEntry ? "🚧  새 단장 공사 중이에요  🚧" : "✨  새 단장 완료 · 입장 가능  ✨";
        RectTransform topBanner = CreateSlicedImage(canvasRect, "TopBanner", new Vector2(764f, 104f), new Vector2(0f, 380f),
            topBannerColor, roundedSprite, 3.8f);
        CreateText(topBanner, "TopBannerText", topBannerTitle, fontExtraBold, 44, new Vector2(740f, 94f), Vector2.zero,
            new Color(0.10f, 0.12f, 0.16f, 1f));

        // 2) 중앙 GX룸 안내 포스터 일러스트 프레임
        RectTransform photoFrame = CreateSlicedImage(canvasRect, "PosterPhotoFrame", new Vector2(752f, 488f), new Vector2(0f, 66f),
            new Color(0.86f, 0.90f, 0.94f, 1f), roundedSprite, 2.8f);
        Mask mask = photoFrame.gameObject.AddComponent<Mask>();
        mask.showMaskGraphic = true;

        if (posterTex != null)
        {
            GameObject rawGo = new GameObject("PosterIllustration", typeof(RectTransform), typeof(RawImage));
            RectTransform rawRect = (RectTransform)rawGo.transform;
            rawRect.SetParent(photoFrame, false);
            rawRect.anchorMin = rawRect.anchorMax = rawRect.pivot = new Vector2(0.5f, 0.5f);
            float aspect = posterTex.height > 0 ? (float)posterTex.width / posterTex.height : 1.333f;
            float targetW = 752f;
            float targetH = Mathf.Max(488f, targetW / aspect);
            rawRect.sizeDelta = new Vector2(targetW, targetH);
            rawRect.anchoredPosition = Vector2.zero;

            RawImage rawImg = rawGo.GetComponent<RawImage>();
            rawImg.texture = posterTex;
            rawImg.color = Color.white;
            rawImg.raycastTarget = false;
        }

        // 포스터 좌측 하단 미리와봄 스튜디오 라벨
        RectTransform studioChip = CreateSlicedImage(photoFrame, "StudioChip", new Vector2(300f, 56f), new Vector2(-202f, -192f),
            new Color(0.08f, 0.12f, 0.19f, 0.84f), roundedSprite, 4.8f);
        CreateText(studioChip, "ChipText", "미리와봄 GX 스튜디오", fontBold, 27, new Vector2(284f, 50f), Vector2.zero, Color.white);

        // 3) 하단 안내 문구 박스
        Color noticeBg = blockEntry ? new Color(1.0f, 0.97f, 0.86f, 1f) : new Color(0.90f, 0.99f, 0.96f, 1f);
        RectTransform noticeBox = CreateSlicedImage(canvasRect, "NoticeBox", new Vector2(764f, 214f), new Vector2(0f, -304f),
            noticeBg, roundedSprite, 3.0f);

        string mainLine = blockEntry
            ? "더 쾌적한 단체 운동실을 준비하고 있어요!"
            : "요가 · 스트레칭 교실이 활짝 열렸어요!";
        string subLine = blockEntry
            ? "⛔ 현재 단장 중이라 입장이 제한됩니다"
            : "문 앞으로 걸어가면 바로 입장합니다";
        string footLine = blockEntry
            ? "공사가 끝나면 신나는 스트레칭 교실로 곧 만나요 😊"
            : "편안한 마음으로 들어오세요 😊";

        Color subColor = blockEntry ? new Color(0.85f, 0.28f, 0.06f, 1f) : new Color(0.05f, 0.58f, 0.42f, 1f);

        CreateText(noticeBox, "NoticeMain", mainLine, fontBold, 37, new Vector2(728f, 60f), new Vector2(0f, 56f),
            new Color(0.12f, 0.16f, 0.23f, 1f));
        CreateText(noticeBox, "NoticeSub", subLine, fontExtraBold, 34, new Vector2(728f, 56f), new Vector2(0f, -6f),
            subColor);
        CreateText(noticeBox, "NoticeFoot", footLine, fontMedium, 26, new Vector2(728f, 48f), new Vector2(0f, -64f),
            new Color(0.36f, 0.42f, 0.50f, 1f));

        // 맨 아래 포인트 바
        Color bottomStripe = blockEntry ? new Color(0.96f, 0.62f, 0.04f, 1f) : new Color(0.13f, 0.76f, 0.60f, 1f);
        CreateSlicedImage(canvasRect, "BottomAccent", new Vector2(680f, 10f), new Vector2(0f, -434f),
            bottomStripe, roundedSprite, 5.0f);
    }

    static RectTransform CreateWorldCanvas(Transform parent, string name, Vector3 localPos, Quaternion localRot, Vector2 sizeDelta, float scale)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        go.layer = 5;
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.localPosition = localPos;
        rt.localRotation = localRot;
        rt.localScale = new Vector3(scale, scale, scale);
        rt.sizeDelta = sizeDelta;

        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 2;

        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.dynamicPixelsPerUnit = 10f;
        return rt;
    }

    static RectTransform CreateSlicedImage(Transform parent, string name, Vector2 size, Vector2 pos, Color color, Sprite roundedSprite, float ppuMultiplier)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = 5;
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;

        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        if (roundedSprite != null)
        {
            img.sprite = roundedSprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = ppuMultiplier;
        }
        return rt;
    }

    static Text CreateText(Transform parent, string name, string content, Font font, int fontSize, Vector2 size, Vector2 pos, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.layer = 5;
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;

        Text txt = go.GetComponent<Text>();
        txt.font = font;
        txt.text = content;
        txt.fontSize = fontSize;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.horizontalOverflow = HorizontalWrapMode.Wrap;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.color = color;
        txt.raycastTarget = false;
        return txt;
    }

    static GameObject CreatePart(string name, PrimitiveType primitive, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, bool castShadows = true)
    {
        GameObject go = GameObject.CreatePrimitive(primitive);
        go.name = name;
        Collider col = go.GetComponent<Collider>();
        if (col != null)
        {
            Object.DestroyImmediate(col); // 충돌은 부모 Panel의 단일 BoxCollider가 담당
        }

        Transform tr = go.transform;
        tr.SetParent(parent, false);
        tr.localPosition = localPos;
        tr.localRotation = Quaternion.identity;
        tr.localScale = localScale;

        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            if (mat != null) mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }
        return go;
    }

    static void SetPortalScriptEnabled(GameObject panel, bool enabled)
    {
        MonoBehaviour[] behaviours = panel.GetComponents<MonoBehaviour>();
        foreach (MonoBehaviour mb in behaviours)
        {
            if (mb == null) continue;
            string typeName = mb.GetType().Name;
            if (typeName == "ScriptMachine" || typeName.Contains("Portal"))
            {
                Undo.RecordObject(mb, "Toggle GX Portal ScriptMachine");
                mb.enabled = enabled;
            }
        }
    }

    static void EnsurePosterTextureSettings()
    {
        AssetDatabase.ImportAsset(PosterImgPath, ImportAssetOptions.ForceSynchronousImport);
        TextureImporter importer = AssetImporter.GetAtPath(PosterImgPath) as TextureImporter;
        if (importer != null && (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled))
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 1024;
            importer.SaveAndReimport();
        }
    }

    static GameObject FindTargetPanel()
    {
        GameObject exact = GameObject.Find("03_Environment/Panel");
        if (exact != null) return exact;

        Scene activeScene = SceneManager.GetActiveScene();
        if (!activeScene.IsValid()) return null;

        foreach (GameObject root in activeScene.GetRootGameObjects())
        {
            foreach (BoxCollider box in root.GetComponentsInChildren<BoxCollider>(true))
            {
                if (box.gameObject.name == "Panel" && box.gameObject.layer == 0)
                {
                    return box.gameObject;
                }
            }
        }
        return null;
    }
}
