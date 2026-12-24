using System;
using System.Collections;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace MiriSquat
{
    // JS(SendMessage("MiriBridge", ...))와 Unity C#을 연결하는 자세·근전도 브릿지 (P1-3)
    // 씬에서 반드시 이름이 정확히 "MiriBridge"인 GameObject에 부착한다.
    public class PoseBridge : MonoBehaviour
    {
        public static PoseBridge Instance { get; private set; }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void MiriSetPreview(int on);
#endif

        [Header("▼ [디버그 로그]")]
        [SerializeField] bool logIncomingFrames = false;

        // 2026-12-21: WebGL 빌드는 firebase_link.js가 근전도를 넣어 주지만, 에디터에는 그 경로가 없어서
        // SquatSimulator의 가짜 값만 들어왔다(실제 센서를 꺼도 막대가 움직인 이유).
        // 에디터에서도 Firebase를 직접 읽어 실제 ESP32 값을 쓴다. 켜 두면 시뮬레이터의 가짜 근전도는 멈춘다.
        [Header("▼ [에디터에서 실제 근전도(ESP32) 읽기]")]
        [Tooltip("에디터 플레이 때 Firebase의 실제 근전도를 읽는다. 끄면 예전처럼 시뮬레이터 가짜 값(G 키)을 쓴다. 빌드에는 영향 없음")]
        [SerializeField] bool editorReadRealEmg = true;
        [Tooltip("비워 두면 UserSettings/emg_url.txt(깃 제외)의 주소를 쓴다. 주소를 여기에 적으면 씬과 함께 커밋되니 비워 둔다")]
        [SerializeField] string editorEmgUrl = "";
        [Tooltip("켜면 Firebase 실시간 스트림으로 받는다(ESP32가 보내는 즉시, 초당 약 10번). 끄면 아래 간격으로 한 번씩 물어본다(느림)")]
        [SerializeField] bool editorUseStream = true;
        [SerializeField] float editorPollSeconds = 0.2f;

        // 에디터에서 실제 센서를 읽는 중이면 true (SquatSimulator가 보고 가짜 근전도를 멈춘다)
        public bool EditorReadsRealEmg => Application.isEditor && editorReadRealEmg;

        public event Action<PoseFrame> PoseReceived;
        public event Action<EmgFrame> EmgReceived;
        public event Action<string> StatusChanged;

        public PoseFrame LastPose { get; private set; }
        public EmgFrame LastEmg { get; private set; }
        public string LastStatus { get; private set; } = "";

        public bool PoseAlive => lastPoseTime >= 0f && (Time.unscaledTime - lastPoseTime) <= 1.0f;
        public bool EmgAlive => lastEmgTime >= 0f && (Time.unscaledTime - lastEmgTime) <= 3.0f; // Firebase 경유. 와이파이가 잠깐 느려져도 바로 끊김으로 보지 않게 3초
        public float PoseFps { get; private set; }

        float lastPoseTime = -99f;
        float lastEmgTime = -99f;
        int poseFramesInWindow;
        float poseFpsWindowStart;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            poseFpsWindowStart = Time.unscaledTime;
        }

        void Start()
        {
#if UNITY_EDITOR
            if (string.IsNullOrWhiteSpace(editorEmgUrl))
            {
                // Firebase 주소를 공개 저장소에 올리지 않으려고 컴퓨터마다 따로 둔다 (UserSettings는 깃 제외)
                string path = System.IO.Path.Combine(Application.dataPath, "..", "UserSettings", "emg_url.txt");
                editorEmgUrl = System.IO.File.Exists(path) ? System.IO.File.ReadAllText(path).Trim() : "";
            }
            if (editorReadRealEmg && editorEmgUrl.Length == 0)
            {
                editorReadRealEmg = false; // 주소가 없으면 시뮬레이터의 가짜 값(G 키)을 쓴다
                Debug.LogWarning("[PoseBridge] UserSettings/emg_url.txt가 없어 실제 센서 대신 가짜 값을 씁니다. README 2번을 보세요.");
            }
            if (editorReadRealEmg) StartCoroutine(editorUseStream ? EditorStreamRealEmg() : EditorPollRealEmg());
#endif
        }

#if UNITY_EDITOR
        // 2026-12-22: 0.2초마다 물어보는 방식은 요청 한 번에 0.3~0.5초가 걸려 실제로는 0.5~0.7초에 한 번만 바뀌었다.
        // ESP32는 초당 10번 보내고 있으므로, Firebase REST 스트림(Server-Sent Events)으로 받아 바뀌는 즉시 넣는다.
        [Serializable]
        struct SseMessage
        {
            public string path;
            public EmgFrame data;
        }

        // 스트림 응답을 줄 단위로 잘라 "data: ..." 줄만 넘긴다. ReceiveData는 메인 스레드에서 불린다
        class SseLineHandler : DownloadHandlerScript
        {
            readonly StringBuilder pending = new StringBuilder();
            readonly Action<string> onData;
            public bool GotAny { get; private set; }

            public SseLineHandler(Action<string> onData) : base(new byte[4096])
            {
                this.onData = onData;
            }

            protected override bool ReceiveData(byte[] bytes, int length)
            {
                if (bytes == null || length <= 0) return true;
                pending.Append(Encoding.UTF8.GetString(bytes, 0, length));
                while (true)
                {
                    string text = pending.ToString();
                    int nl = text.IndexOf('\n');
                    if (nl < 0) break;
                    string line = text.Substring(0, nl).TrimEnd('\r');
                    pending.Remove(0, nl + 1);
                    if (line.StartsWith("data:"))
                    {
                        GotAny = true;
                        onData(line.Substring(5).Trim());
                    }
                }
                return true;
            }
        }

        IEnumerator EditorStreamRealEmg()
        {
            long lastMs = long.MinValue;
            bool first = true;
            Debug.Log($"[PoseBridge] 에디터에서 실제 근전도 스트림 시작: {editorEmgUrl}");

            void HandleData(string json)
            {
                // 연결 유지용 "null"과 일부만 바뀐 값(path가 "/"가 아님)은 건너뛴다. ESP32는 항상 전체를 PUT한다
                if (string.IsNullOrEmpty(json) || json == "null") return;
                SseMessage msg;
                try { msg = JsonUtility.FromJson<SseMessage>(json); }
                catch (Exception) { return; }
                if (msg.path != "/") return;
                var frame = msg.data;
                // 처음 받는 값은 예전에 남아 있던 값일 수 있어 기준으로만 쓴다
                if (first) { lastMs = frame.ms; first = false; return; }
                if (frame.ms == lastMs) return;
                lastMs = frame.ms;
                InjectEmg(frame);
            }

            while (editorReadRealEmg)
            {
                var handler = new SseLineHandler(HandleData);
                using (var req = new UnityWebRequest(editorEmgUrl, UnityWebRequest.kHttpVerbGET, handler, null))
                {
                    req.SetRequestHeader("Accept", "text/event-stream");
                    req.timeout = 0; // 스트림은 계속 열려 있어야 한다
                    yield return req.SendWebRequest();
                    // 여기 오면 연결이 끊긴 것. 잠깐 쉬고 다시 연결한다
                    if (logIncomingFrames || !handler.GotAny)
                        Debug.LogWarning($"[PoseBridge] 근전도 스트림 끊김, 다시 연결: {req.error}");
                }
                yield return new WaitForSecondsRealtime(1f);
            }
        }

        // 에디터 전용(예전 방식): Firebase REST로 근전도 값을 계속 읽는다. ms(ESP32 시간)가 바뀐 값만 넣으므로
        // ESP32를 끄면 값이 더 안 들어오고, 3초 뒤 MuscleActivation이 '끊김'으로 본다.
        IEnumerator EditorPollRealEmg()
        {
            long lastMs = long.MinValue;
            bool first = true;
            var wait = new WaitForSecondsRealtime(Mathf.Max(0.05f, editorPollSeconds));
            Debug.Log($"[PoseBridge] 에디터에서 실제 근전도 읽기 시작: {editorEmgUrl}");
            while (editorReadRealEmg)
            {
                using (var req = UnityWebRequest.Get(editorEmgUrl))
                {
                    req.timeout = 3;
                    yield return req.SendWebRequest();
                    if (req.result == UnityWebRequest.Result.Success)
                    {
                        string json = req.downloadHandler.text;
                        if (!string.IsNullOrEmpty(json) && json != "null")
                        {
                            EmgFrame frame;
                            try { frame = JsonUtility.FromJson<EmgFrame>(json); }
                            catch (Exception) { frame = default; }
                            // 처음 읽은 값은 예전에 남아 있던 값일 수 있어 기준으로만 쓴다
                            if (first) { lastMs = frame.ms; first = false; }
                            else if (frame.ms != lastMs)
                            {
                                lastMs = frame.ms;
                                InjectEmg(frame);
                            }
                        }
                    }
                    else if (logIncomingFrames)
                    {
                        Debug.LogWarning($"[PoseBridge] 근전도 읽기 실패: {req.error}");
                    }
                }
                yield return wait;
            }
        }
#endif

        void OnEnable()
        {
            SetPreviewVisible(true);
        }

        void OnDisable()
        {
            SetPreviewVisible(false);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            float now = Time.unscaledTime;
            if (now - poseFpsWindowStart >= 1.0f)
            {
                PoseFps = poseFramesInWindow / Mathf.Max(0.001f, now - poseFpsWindowStart);
                poseFramesInWindow = 0;
                poseFpsWindowStart = now;
            }
        }

        public static void SetPreviewVisible(bool visible)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            MiriSetPreview(visible ? 1 : 0);
#endif
        }

        // JS SendMessage("MiriBridge", "OnPose", json) 진입점
        public void OnPose(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                var frame = JsonUtility.FromJson<PoseFrame>(json);
                InjectPose(frame);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[PoseBridge] OnPose 파싱 실패: {e.Message}");
            }
        }

        // JS SendMessage("MiriBridge", "OnEmg", json) 진입점
        public void OnEmg(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                var frame = JsonUtility.FromJson<EmgFrame>(json);
                InjectEmg(frame);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[PoseBridge] OnEmg 파싱 실패: {e.Message}");
            }
        }

        // JS SendMessage("MiriBridge", "OnPoseStatus", "camera_error"|"model_error"|"ready"|"no_korean_voice")
        public void OnPoseStatus(string status)
        {
            LastStatus = status ?? "";
            Debug.Log($"[PoseBridge] Status: {LastStatus}");
            StatusChanged?.Invoke(LastStatus);
        }

        // 에디터 시뮬레이터(SquatSimulator)에서도 동일한 경로로 데이터 주입
        public void InjectPose(PoseFrame frame)
        {
            LastPose = frame;
            lastPoseTime = Time.unscaledTime;
            poseFramesInWindow++;
            if (logIncomingFrames)
                Debug.Log($"[PoseBridge] Pose t={frame.t:F2} ok={frame.ok} lk={frame.lk:F1} rk={frame.rk:F1} lean={frame.lean:F1} vis={frame.vis:F2}");
            PoseReceived?.Invoke(frame);
        }

        public void InjectEmg(EmgFrame frame)
        {
            LastEmg = frame;
            lastEmgTime = Time.unscaledTime;
            EmgReceived?.Invoke(frame);
        }
    }
}
