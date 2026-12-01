using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Scripting;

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

        public event Action<PoseFrame> PoseReceived;
        public event Action<EmgFrame> EmgReceived;
        public event Action<string> StatusChanged;

        public PoseFrame LastPose { get; private set; }
        public EmgFrame LastEmg { get; private set; }
        public string LastStatus { get; private set; } = "";

        public bool PoseAlive => lastPoseTime >= 0f && (Time.unscaledTime - lastPoseTime) <= 1.0f;
        public bool EmgAlive => lastEmgTime >= 0f && (Time.unscaledTime - lastEmgTime) <= 1.0f;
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
        [Preserve]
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
        [Preserve]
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
        [Preserve]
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
