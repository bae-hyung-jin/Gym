using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Scripting;
using UnityEngine.UI;

namespace MiriSquat
{
    // 웹캠 손 커서: 키보드·마우스 없이 손을 들어 버튼을 누른다.
    // - pose_runner.js가 든 손의 화면 좌표를 SendMessage("MiriHandCursor", "OnHand", {"ok":1,"x":0~1,"y":0~1})로 보낸다 (y는 위가 0).
    // - 커서가 같은 버튼 위에 dwellSeconds(1.5초) 머물면 onClick. 원이 차오르며 남은 시간을 보여 준다.
    // - EventTrigger로 PointerDown을 받는 '꾹 누르기' 버튼은 손을 올려 두는 동안만 눌린다.
    // - 가까운 버튼(magnetRadius 안)으로 끌어당겨 맞추기 쉽게 한다. 팝업 뒤에 가려진 버튼은 고르지 않는다.
    // - ExperienceFlow가 있는 씬(SquatStation)에서는 스쿼트 중 손이 오르내리므로 끈다.
    // - F4: 마우스를 손처럼 쓰는 시험 모드 (에디터·웹캠 없는 PC에서 확인용, 클릭 없이 머물기만으로 눌림).
    public class HandCursor : MonoBehaviour
    {
        const string ObjectName = "MiriHandCursor";

        [SerializeField] float dwellSeconds = 1.5f;     // 이만큼 머물면 누름
        [SerializeField] float holdDelay = 0.4f;        // 꾹 누르기 버튼은 이만큼 올려 두면 누르기 시작
        [SerializeField] float cooldownSeconds = 1.5f;  // 누른 뒤 같은 자리에서 다시 누르기까지 기다림
        [SerializeField] float magnetRadius = 120f;     // 1080p 기준 px. 이 안의 가장 가까운 버튼을 고른다
        [SerializeField] float lostTimeout = 2f;        // 이만큼 손 소식이 없으면 커서 숨김
        [SerializeField] float smoothing = 18f;         // 클수록 손을 빨리 따라감
        [SerializeField] float steadyCutoff = 0.8f;     // 손을 멈췄을 때 떨림 거르기 (Hz). 작을수록 덜 떨리고 조금 늦게 따라옴
        [SerializeField] float speedResponse = 6f;      // 손이 빠를수록 거르기를 푸는 정도. 클수록 빨리 따라옴
        [SerializeField] float deadZone = 0.012f;       // 화면 높이 기준. 이보다 작은 움직임은 무시

        static HandCursor instance;

        [System.Serializable] struct HandMsg { public int ok; public float x; public float y; }

        RectTransform cursorRoot;
        Image ring, fill, dot;
        Vector2 target, pos;
        Vector2 filtered, velocity;                     // 떨림을 거른 손 위치와 속도
        bool hasHand, mouseMode, disabledInScene, placed;
        float lastHandTime = -99f;

        Button hovered, clickedButton;
        float hoverStart, cooldownUntil;
        GameObject holding;

        readonly List<Button> reachable = new List<Button>();
        float nextRefresh;
        readonly List<RaycastResult> hits = new List<RaycastResult>();

        static readonly Color RingIdle = new Color(1f, 1f, 1f, 0.9f);
        static readonly Color RingOnTarget = new Color(1f, 0.78f, 0.18f, 1f);   // 버튼 위: 노랑 (화면 버튼 색과 맞춤)
        static readonly Color FillColor = new Color(1f, 0.78f, 0.18f, 0.75f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (instance != null) return;
            var go = new GameObject(ObjectName);
            DontDestroyOnLoad(go);
            instance = go.AddComponent<HandCursor>();
        }

        void Awake()
        {
            BuildVisual();
            SceneManager.sceneLoaded += OnSceneLoaded;
            CheckScene();
        }

        void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

        void OnSceneLoaded(Scene s, LoadSceneMode m)
        {
            ResetDwell();
            CheckScene();
        }

        void CheckScene()
        {
            disabledInScene = FindAnyObjectByType<ExperienceFlow>() != null;
        }

        // JS SendMessage("MiriHandCursor", "OnHand", json) 진입점
        [Preserve]
        public void OnHand(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            HandMsg m;
            try { m = JsonUtility.FromJson<HandMsg>(json); }
            catch { return; }
            float dt = Time.unscaledTime - lastHandTime;
            lastHandTime = Time.unscaledTime;
            hasHand = m.ok == 1;
            if (!hasHand) return;
            var raw = new Vector2(Mathf.Clamp01(m.x) * Screen.width, (1f - Mathf.Clamp01(m.y)) * Screen.height);
            if (!placed)
            {
                pos = target = filtered = raw;
                velocity = Vector2.zero;
                placed = true;
                return;
            }
            Steady(raw, Mathf.Max(dt, 0.001f), Screen.height);
        }

        // One Euro 필터: 손이 멈추면 강하게, 빨리 움직이면 약하게 거른다. 남은 작은 흔들림은 deadZone 안에서 무시한다.
        void Steady(Vector2 raw, float dt, float height)
        {
            velocity = Vector2.Lerp(velocity, (raw - filtered) / dt, Alpha(1f, dt));
            filtered = Vector2.Lerp(filtered, raw, Alpha(steadyCutoff + speedResponse * velocity.magnitude / height, dt));
            target = Vector2.MoveTowards(filtered, target, deadZone * height);
        }

        static float Alpha(float cutoffHz, float dt) => 1f - Mathf.Exp(-2f * Mathf.PI * cutoffHz * dt);

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f4Key.wasPressedThisFrame)
            {
                mouseMode = !mouseMode;
                Debug.Log($"[HandCursor] 마우스 시험 모드 {(mouseMode ? "켬" : "끔")}");
            }

            if (mouseMode && Mouse.current != null)
            {
                target = Mouse.current.position.ReadValue();
                if (!placed) { pos = target; placed = true; }
            }

            bool visible = !disabledInScene && (mouseMode || (hasHand && Time.unscaledTime - lastHandTime < lostTimeout));
            if (!visible)
            {
                if (cursorRoot.gameObject.activeSelf) cursorRoot.gameObject.SetActive(false);
                ResetDwell();
                placed = false;
                return;
            }
            if (!cursorRoot.gameObject.activeSelf) cursorRoot.gameObject.SetActive(true);

            pos = Vector2.Lerp(pos, target, 1f - Mathf.Exp(-smoothing * Time.unscaledDeltaTime));
            cursorRoot.position = pos;

            if (Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + 0.3f;
                RefreshReachable();
            }

            UpdateDwell(PickTarget(pos));
        }

        // ---------- 버튼 고르기 ----------

        Button PickTarget(Vector2 p)
        {
            var under = ButtonAt(p);
            if (under != null) return under;

            float scale = Screen.height / 1080f;
            float best = magnetRadius * scale;
            Button nearest = null;
            foreach (var b in reachable)
            {
                if (b == null || !b.isActiveAndEnabled || !b.IsInteractable()) continue;
                float d = DistanceToRect(p, b.transform as RectTransform);
                if (d < best) { best = d; nearest = b; }
            }
            return nearest;
        }

        Button ButtonAt(Vector2 p)
        {
            var es = EventSystem.current;
            if (es == null) return null;
            hits.Clear();
            es.RaycastAll(new PointerEventData(es) { position = p }, hits);
            foreach (var h in hits)
            {
                if (h.gameObject == null || h.gameObject.transform.IsChildOf(cursorRoot)) continue;
                var b = h.gameObject.GetComponentInParent<Button>();
                if (b != null && b.IsInteractable()) return b;
                return null; // 맨 위에 맞은 것이 버튼이 아니면(팝업 판 등) 그 뒤 버튼은 고르지 않는다
            }
            return null;
        }

        // 화면에 보이고, 다른 판에 가려지지 않은 버튼만 끌어당기기 후보로 둔다
        void RefreshReachable()
        {
            reachable.Clear();
            foreach (var b in FindObjectsByType<Button>(FindObjectsSortMode.None))
            {
                if (!b.isActiveAndEnabled || !b.IsInteractable()) continue;
                var rt = b.transform as RectTransform;
                if (rt == null) continue;
                var c = ScreenCenter(rt);
                if (c.x < 0 || c.y < 0 || c.x > Screen.width || c.y > Screen.height) continue;
                if (ButtonAt(c) == b) reachable.Add(b);
            }
        }

        // ---------- 머물러 누르기 ----------

        void UpdateDwell(Button t)
        {
            float now = Time.unscaledTime;
            if (t != hovered)
            {
                ReleaseHold();
                hovered = t;
                hoverStart = now;
            }

            if (t == null)
            {
                SetVisual(false, 0f);
                return;
            }

            bool isHold = IsHoldButton(t);
            if (isHold)
            {
                float k = Mathf.Clamp01((now - hoverStart) / holdDelay);
                if (k >= 1f && holding == null)
                {
                    holding = t.gameObject;
                    ExecuteEvents.Execute(holding, NewPointer(), ExecuteEvents.pointerDownHandler);
                }
                // 누르는 동안은 원이 가득 찬 채로 살짝 맥박친다
                SetVisual(true, holding != null ? 0.85f + 0.15f * Mathf.Sin(now * 8f) : k);
                return;
            }

            // 방금 누른 버튼 위에 그대로 있으면 쉬는 시간 동안 다시 누르지 않는다
            if (t == clickedButton && now < cooldownUntil)
            {
                SetVisual(true, 0f);
                hoverStart = now;
                return;
            }

            float progress = Mathf.Clamp01((now - hoverStart) / dwellSeconds);
            SetVisual(true, progress);
            if (progress >= 1f)
            {
                Debug.Log($"[HandCursor] 누름: {t.name}");
                t.onClick.Invoke();
                clickedButton = t;
                cooldownUntil = now + cooldownSeconds;
                hoverStart = now;
                nextRefresh = 0f; // 화면이 바뀌었을 수 있으니 바로 다시 찾는다
            }
        }

        void ResetDwell()
        {
            ReleaseHold();
            hovered = null;
            clickedButton = null;
            if (fill != null) fill.fillAmount = 0f;
        }

        void ReleaseHold()
        {
            if (holding == null) return;
            var go = holding;
            holding = null;
            if (go != null) ExecuteEvents.Execute(go, NewPointer(), ExecuteEvents.pointerUpHandler);
        }

        static bool IsHoldButton(Button b)
        {
            var trig = b.GetComponent<EventTrigger>();
            if (trig == null || trig.triggers == null) return false;
            foreach (var e in trig.triggers)
                if (e.eventID == EventTriggerType.PointerDown) return true;
            return false;
        }

        PointerEventData NewPointer() => new PointerEventData(EventSystem.current) { position = pos, button = PointerEventData.InputButton.Left };

        // ---------- 화면 좌표 ----------

        static Rect ScreenRect(RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            var canvas = rt.GetComponentInParent<Canvas>();
            var root = canvas != null ? canvas.rootCanvas : null;
            var cam = root != null && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            foreach (var c in corners)
            {
                var p = RectTransformUtility.WorldToScreenPoint(cam, c);
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        static Vector2 ScreenCenter(RectTransform rt) => ScreenRect(rt).center;

        static float DistanceToRect(Vector2 p, RectTransform rt)
        {
            if (rt == null) return float.MaxValue;
            var r = ScreenRect(rt);
            float dx = Mathf.Max(r.xMin - p.x, 0f, p.x - r.xMax);
            float dy = Mathf.Max(r.yMin - p.y, 0f, p.y - r.yMax);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        // ---------- 커서 그림 ----------

        void BuildVisual()
        {
            var canvasGo = new GameObject("HandCursorCanvas", typeof(Canvas), typeof(CanvasGroup));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000; // 모든 화면 위
            var group = canvasGo.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false; // 커서가 버튼 클릭을 가리지 않게
            group.interactable = false;

            cursorRoot = new GameObject("Cursor", typeof(RectTransform)).GetComponent<RectTransform>();
            cursorRoot.SetParent(canvasGo.transform, false);
            float size = 110f * Mathf.Max(0.6f, Screen.height / 1080f);
            cursorRoot.sizeDelta = new Vector2(size, size);

            var disc = MakeCircleSprite(128, 1f);
            var ringSprite = MakeCircleSprite(128, 0.16f);

            fill = MakeImage("Fill", disc, FillColor, size * 0.92f);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Radial360;
            fill.fillOrigin = (int)Image.Origin360.Top;
            fill.fillClockwise = true;
            fill.fillAmount = 0f;
            ring = MakeImage("Ring", ringSprite, RingIdle, size);
            dot = MakeImage("Dot", disc, new Color(0.13f, 0.17f, 0.25f, 0.95f), size * 0.22f);

            cursorRoot.gameObject.SetActive(false);
        }

        Image MakeImage(string name, Sprite sprite, Color color, float size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(cursorRoot, false);
            rt.sizeDelta = new Vector2(size, size);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        void SetVisual(bool onTarget, float progress)
        {
            ring.color = onTarget ? RingOnTarget : RingIdle;
            fill.fillAmount = progress;
            float s = onTarget ? 1.12f : 1f;
            cursorRoot.localScale = new Vector3(s, s, 1f);
        }

        // thickness 1 = 꽉 찬 원, 0.16 = 바깥 테두리만
        static Sprite MakeCircleSprite(int px, float thickness)
        {
            var tex = new Texture2D(px, px, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float r = px * 0.5f - 1f, inner = r * (1f - thickness);
            var c = new Vector2(px * 0.5f - 0.5f, px * 0.5f - 0.5f);
            for (int y = 0; y < px; y++)
                for (int x = 0; x < px; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), c);
                    float a = Mathf.Clamp01(r - d + 0.5f) * (thickness >= 1f ? 1f : Mathf.Clamp01(d - inner + 0.5f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, px, px), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
