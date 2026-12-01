using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MiriSquat
{
    // 큰 화면에 떠 있는 버튼을 그대로 아이패드 리모컨에 비춘다.
    // - 화면(Screen Space) 캔버스에서 보이고 누를 수 있는 uGUI Button을 모아 RemoteBridge.PublishUi로 보낸다.
    // - 팝업처럼 화면 전체를 덮는 판이 있는 맨 위 캔버스가 있으면 그 캔버스의 버튼만 보낸다.
    // - 아이패드에서 누르면 그 버튼의 onClick을 실행한다.
    //   EventTrigger로 PointerDown/Up을 받는 '꾹 누르기' 버튼은 hold 버튼으로 보내고, 누르는 동안만 눌린 상태로 만든다.
    // - 새 화면을 만들 때 uGUI Button만 쓰면 따로 코드를 쓰지 않아도 아이패드에 뜬다.
    // - 스쿼트 흐름(ExperienceFlow)이 있는 씬은 그쪽이 직접 화면을 보내므로 비추지 않는다.
    [DisallowMultipleComponent]
    public class RemoteMirror : MonoBehaviour
    {
        const int MaxButtons = 8;            // remote.js가 2열로 그릴 수 있는 최대 개수
        const float ScanInterval = 0.25f;
        const float FullScreenCover = 0.85f; // 화면의 85% 이상을 덮는 판이 있으면 팝업으로 본다

        [SerializeField] bool logPublish = true;

        RemoteBridge bridge;
        bool disabledByFlow;
        float nextScan;
        string lastSignature;
        bool forceRepublish;

        readonly Dictionary<string, Button> idToButton = new Dictionary<string, Button>();
        readonly List<Button> scratch = new List<Button>();
        GameObject holding; // 아이패드에서 꾹 누르고 있는 버튼

        void Start()
        {
            disabledByFlow = FindAnyObjectByType<ExperienceFlow>() != null;
            if (disabledByFlow && logPublish) Debug.Log("[RemoteMirror] 스쿼트 흐름이 화면을 직접 보내는 씬이라 자동 비추기를 끕니다.");
        }

        void OnEnable()
        {
            bridge = GetComponent<RemoteBridge>();
            if (bridge != null)
            {
                bridge.OptionChosen += OnOptionChosen;
                bridge.OnlineStatusChanged += OnOnlineChanged;
            }
        }

        void OnDisable()
        {
            if (bridge != null)
            {
                bridge.OptionChosen -= OnOptionChosen;
                bridge.OnlineStatusChanged -= OnOnlineChanged;
            }
            ReleaseHold();
        }

        void Update()
        {
            // 리모컨이 연결되지 않았으면 화면을 읽지 않는다 (라즈베리파이 성능 절약). 에디터에서는 항상 online.
            if (disabledByFlow || bridge == null || !bridge.IsOnline) return;
            if (Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + ScanInterval;
            Scan();
        }

        // ---------- 화면 읽기 ----------

        void Scan()
        {
            var canvases = CollectButtonsByCanvas(out var allCanvases);

            // 맨 위(정렬 순서가 가장 큰) 캔버스부터 보며, 화면을 덮는 팝업 캔버스가 있으면 그것만 쓴다
            allCanvases.Sort((a, b) => b.sortingOrder.CompareTo(a.sortingOrder));
            Canvas modal = null;
            foreach (var c in allCanvases)
            {
                if (HasFullScreenBlocker(c)) { modal = c; break; }
            }

            var buttons = new List<Button>();
            Canvas textScope = null;
            if (modal != null)
            {
                if (canvases.TryGetValue(modal, out var list)) buttons.AddRange(list);
                textScope = modal;
            }
            else
            {
                foreach (var c in allCanvases)
                {
                    if (!canvases.TryGetValue(c, out var list)) continue;
                    buttons.AddRange(list);
                    if (textScope == null) textScope = c;
                }
            }

            // 큰 화면에서 보이는 순서(위→아래, 왼쪽→오른쪽)로 정렬
            buttons.Sort((a, b) =>
            {
                var pa = ScreenCenter(a.transform as RectTransform);
                var pb = ScreenCenter(b.transform as RectTransform);
                if (Mathf.Abs(pa.y - pb.y) > 40f) return pb.y.CompareTo(pa.y);
                return pa.x.CompareTo(pb.x);
            });
            if (buttons.Count > MaxButtons) buttons.RemoveRange(MaxButtons, buttons.Count - MaxButtons);

            ReadTitleAndSub(textScope, out var title, out var sub);

            var options = new List<RemoteOption>();
            var newMap = new Dictionary<string, Button>();
            var sig = new StringBuilder(title).Append('|').Append(sub);
            for (int i = 0; i < buttons.Count; i++)
            {
                var b = buttons[i];
                var id = "b" + i;
                var hold = IsHoldButton(b);
                var label = ButtonLabel(b);
                options.Add(new RemoteOption(id, label, hold));
                newMap[id] = b;
                sig.Append('|').Append(b.GetInstanceID()).Append(':').Append(label).Append(hold ? "*" : "");
            }

            var signature = sig.ToString();
            if (signature == lastSignature && !forceRepublish) return;
            // 꾹 누르는 동안에는 글자만 바뀌어도 다시 보내지 않는다 (아이패드 버튼이 새로 그려지면 손을 뗀 것처럼 된다)
            if (holding != null && !forceRepublish) return;

            lastSignature = signature;
            forceRepublish = false;
            idToButton.Clear();
            foreach (var kv in newMap) idToButton[kv.Key] = kv.Value;

            var step = options.Count > 0 ? "mirror" : "mirror_wait";
            if (options.Count == 0 && string.IsNullOrEmpty(sub)) sub = "큰 화면을 보며 천천히 움직여 주세요.";
            bridge.PublishUi(step, title, sub, options);
            if (logPublish)
            {
                var labels = new List<string>();
                foreach (var o in options) labels.Add(o.hold ? o.label + "(꾹)" : o.label);
                Debug.Log($"[RemoteMirror] publish: {title} [{string.Join(", ", labels)}]");
            }
        }

        Dictionary<Canvas, List<Button>> CollectButtonsByCanvas(out List<Canvas> canvasesWithContent)
        {
            var map = new Dictionary<Canvas, List<Button>>();
            canvasesWithContent = new List<Canvas>();
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas || !c.isActiveAndEnabled || c.renderMode == RenderMode.WorldSpace) continue;
                canvasesWithContent.Add(c);
            }

            scratch.Clear();
            scratch.AddRange(FindObjectsByType<Button>(FindObjectsSortMode.None));
            foreach (var b in scratch)
            {
                if (!IsUsable(b)) continue;
                var root = b.GetComponentInParent<Canvas>()?.rootCanvas;
                if (root == null || root.renderMode == RenderMode.WorldSpace || !root.isActiveAndEnabled) continue;
                if (!map.TryGetValue(root, out var list)) map[root] = list = new List<Button>();
                list.Add(b);
            }
            return map;
        }

        static bool IsUsable(Button b)
        {
            if (b == null || !b.isActiveAndEnabled || !b.IsInteractable()) return false;
            var g = b.targetGraphic;
            // 완전히 투명한 덮개 버튼(예: 입력칸 위 투명 버튼)과 숨겨진 버튼은 뺀다
            if (g != null && g.canvasRenderer.GetInheritedAlpha() < 0.05f && string.IsNullOrEmpty(ButtonLabel(b))) return false;
            var rt = b.transform as RectTransform;
            if (rt == null || rt.rect.width < 2f || rt.rect.height < 2f) return false;
            var p = ScreenCenter(rt);
            return p.x >= 0 && p.y >= 0 && p.x <= Screen.width && p.y <= Screen.height;
        }

        static bool HasFullScreenBlocker(Canvas canvas)
        {
            float screenArea = Mathf.Max(1f, Screen.width * (float)Screen.height);
            foreach (var g in canvas.GetComponentsInChildren<Graphic>(false))
            {
                if (!g.isActiveAndEnabled || !g.raycastTarget) continue;
                if (g.canvasRenderer.GetInheritedAlpha() * g.color.a < 0.3f) continue;
                var r = ScreenRect(g.rectTransform);
                var visible = Rect.MinMaxRect(Mathf.Max(0, r.xMin), Mathf.Max(0, r.yMin), Mathf.Min(Screen.width, r.xMax), Mathf.Min(Screen.height, r.yMax));
                if (visible.width > 0 && visible.height > 0 && visible.width * visible.height / screenArea >= FullScreenCover) return true;
            }
            return false;
        }

        static void ReadTitleAndSub(Canvas scope, out string title, out string sub)
        {
            title = ""; sub = "";
            if (scope == null) return;
            var found = new List<(float size, float y, string text)>();
            foreach (var t in scope.GetComponentsInChildren<Text>(false))
                AddText(found, t, t.text, t.fontSize, t.canvasRenderer.GetInheritedAlpha() * t.color.a);
            foreach (var t in scope.GetComponentsInChildren<TMP_Text>(false))
                AddText(found, t, t.text, t.fontSize, t.canvasRenderer.GetInheritedAlpha() * t.color.a);
            // 큰 글자 우선, 같으면 위쪽 글자 우선
            found.Sort((a, b) => Mathf.Abs(a.size - b.size) > 0.5f ? b.size.CompareTo(a.size) : b.y.CompareTo(a.y));
            if (found.Count > 0) title = found[0].text;
            for (int i = 1; i < found.Count; i++)
            {
                if (found[i].text == title) continue;
                sub = found[i].text;
                break;
            }
        }

        static void AddText(List<(float, float, string)> list, Graphic g, string text, float size, float alpha)
        {
            if (!g.isActiveAndEnabled || alpha < 0.1f || string.IsNullOrWhiteSpace(text)) return;
            if (g.GetComponentInParent<Button>() != null) return; // 버튼 글자는 제목으로 쓰지 않는다
            var clean = StripRichText(text).Trim();
            if (clean.Length == 0 || clean.Length > 200) return;
            list.Add((size, ScreenCenter(g.rectTransform).y, clean));
        }

        static string ButtonLabel(Button b)
        {
            var parts = new List<string>();
            foreach (var t in b.GetComponentsInChildren<Text>(false))
                if (t.isActiveAndEnabled && !string.IsNullOrWhiteSpace(t.text)) parts.Add(StripRichText(t.text).Trim());
            foreach (var t in b.GetComponentsInChildren<TMP_Text>(false))
                if (t.isActiveAndEnabled && !string.IsNullOrWhiteSpace(t.text)) parts.Add(StripRichText(t.text).Trim());
            // 버튼 안 첫 줄(가장 큰 안내)만 쓴다. 예: "오르기 (꾹 누르기)" + "키보드 Space 길게 누르기" → 앞의 것
            var label = parts.Count > 0 ? parts[0].Split('\n')[0] : b.gameObject.name;
            return label.Length > 40 ? label.Substring(0, 40) : label;
        }

        static string StripRichText(string s)
        {
            if (s.IndexOf('<') < 0) return s;
            var sb = new StringBuilder(s.Length);
            bool inTag = false;
            foreach (var ch in s)
            {
                if (ch == '<') { inTag = true; continue; }
                if (ch == '>' && inTag) { inTag = false; continue; }
                if (!inTag) sb.Append(ch);
            }
            return sb.ToString();
        }

        static bool IsHoldButton(Button b)
        {
            var trig = b.GetComponent<EventTrigger>();
            if (trig == null || trig.triggers == null) return false;
            foreach (var e in trig.triggers)
                if (e.eventID == EventTriggerType.PointerDown) return true;
            return false;
        }

        static Rect ScreenRect(RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            var canvas = rt.GetComponentInParent<Canvas>()?.rootCanvas;
            var cam = canvas != null && canvas.renderMode == RenderMode.ScreenSpaceCamera ? canvas.worldCamera : null;
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            foreach (var c in corners)
            {
                var p = RectTransformUtility.WorldToScreenPoint(cam, c);
                min = Vector2.Min(min, p); max = Vector2.Max(max, p);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        static Vector2 ScreenCenter(RectTransform rt) => rt == null ? Vector2.zero : ScreenRect(rt).center;

        // ---------- 아이패드 입력 ----------

        void OnOnlineChanged(bool online)
        {
            if (!online) { ReleaseHold(); return; }
            forceRepublish = true; // 다시 연결되면 지금 화면을 바로 보낸다
            nextScan = 0f;
        }

        void OnOptionChosen(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            bool down = id.EndsWith(":down"), up = id.EndsWith(":up");
            var baseId = down || up ? id.Substring(0, id.LastIndexOf(':')) : id;
            if (!idToButton.TryGetValue(baseId, out var b) || b == null) return;

            if (down)
            {
                ReleaseHold();
                holding = b.gameObject;
                ExecuteEvents.Execute(holding, NewPointer(), ExecuteEvents.pointerDownHandler);
                return;
            }
            if (up)
            {
                if (holding == b.gameObject) ReleaseHold();
                return;
            }

            if (logPublish) Debug.Log($"[RemoteMirror] 아이패드 누름: {ButtonLabel(b)}");
            if (b.IsInteractable()) b.onClick.Invoke();
            // 같은 화면이 그대로여도(예: 고르기 버튼) 아이패드 버튼 잠금이 풀리도록 다음 검사에서 다시 보낸다
            forceRepublish = true;
            nextScan = 0f;
        }

        void ReleaseHold()
        {
            if (holding == null) return;
            var go = holding;
            holding = null;
            if (go != null) ExecuteEvents.Execute(go, NewPointer(), ExecuteEvents.pointerUpHandler);
            forceRepublish = true;
        }

        static PointerEventData NewPointer() => new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
    }
}
