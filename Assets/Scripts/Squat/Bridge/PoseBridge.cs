using System;
using System.Collections;
using System.Runtime.InteropServices;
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
        [SerializeField] string editorEmgUrl = "https://miriwabom-default-rtdb.asia-southeast1.firebasedatabase.app/stations/station1/emg.json";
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
        public bool EmgAlive => lastEmgTime >= 0f && (Time.unscaledTime - lastEmgTime) <= 3.0f; // Firebase 경유라 0.5~1초 간격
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
            if (editorReadRealEmg) StartCoroutine(EditorPollRealEmg());
#endif
        }

#if UNITY_EDITOR
        // 에디터 전용: Firebase REST로 근전도 값을 계속 읽는다. ms(ESP32 시간)가 바뀐 값만 넣으므로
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
