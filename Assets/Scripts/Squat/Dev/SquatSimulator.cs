using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace MiriSquat
{
    // [추가] 에디터 Play 모드에서 웹캠·Firebase 없이 의자 스쿼트와 근전도를 시뮬레이션하는 컴포넌트
    // Space: 앉기(0.8초 170°->90°), 떼면 일어서기 / A: 좌우 불균형 / L: 상체 숙임 / H: 사람 안 보임
    // G: 주먹 꽉 쥐기(왼쪽 채널 = 아래팔 센서 EMG가 최고값으로 오름, 떼면 내려감)
    public class SquatSimulator : MonoBehaviour
    {
        [Header("▼ [시뮬레이터 활성화]")]
        [SerializeField] bool forceEnable = false; // 빌드에서도 테스트하고 싶을 때만 체크
        [SerializeField] bool logStatus = false;

        [Header("▼ [각도·속도 설정]")]
        [SerializeField] float standAngle = 170f;
        [SerializeField] float sitAngle = 90f;
        [SerializeField] float transitionSeconds = 0.8f;

        [Header("▼ [가짜 EMG 설정]")]
        [SerializeField] float emgRest = 260f;
        [SerializeField] float emgPeak = 1850f;

        float currentAngle;
        float prevAngle;
        float poseTimer;
        float emgTimer;
        float gripEffort;

        bool IsActive =>
#if UNITY_EDITOR
            true;
#else
            forceEnable;
#endif

        void Start()
        {
            currentAngle = standAngle;
            prevAngle = standAngle;
        }

        void Update()
        {
            if (!IsActive || PoseBridge.Instance == null) return;

            bool keySit  = IsKeyHeld(SimKey.Space);
            bool keyAsym = IsKeyHeld(SimKey.A);
            bool keyLean = IsKeyHeld(SimKey.L);
            bool keyHide = IsKeyHeld(SimKey.H);
            bool keyGrip = IsKeyHeld(SimKey.G);

            float speed = Mathf.Abs(standAngle - sitAngle) / Mathf.Max(0.1f, transitionSeconds);
            float target = keySit ? sitAngle : standAngle;
            prevAngle = currentAngle;
            currentAngle = Mathf.MoveTowards(currentAngle, target, speed * Time.deltaTime);

            // 30fps로 PoseFrame 주입
            poseTimer += Time.deltaTime;
            if (poseTimer >= (1f / 30f))
            {
                poseTimer = 0f;
                float rk = currentAngle;
                float lk = keyAsym ? Mathf.Min(178f, currentAngle + 25f) : currentAngle;
                float lean = keyLean ? 55f : Mathf.Lerp(5f, 18f, Mathf.InverseLerp(standAngle, sitAngle, currentAngle));

                var pose = new PoseFrame
                {
                    t = Time.time,
                    ok = !keyHide,
                    lk = Mathf.Round(lk * 10f) / 10f,
                    rk = Mathf.Round(rk * 10f) / 10f,
                    lean = Mathf.Round(lean * 10f) / 10f,
                    vis = keyHide ? 0.1f : 0.94f,
                };
                PoseBridge.Instance.InjectPose(pose);

                if (logStatus)
                    Debug.Log($"[SquatSimulator] ok={pose.ok} lk={pose.lk} rk={pose.rk} lean={pose.lean}");
            }

            // 10Hz로 가짜 EMG 주입 (움직이거나 앉아 있을 때 값이 상승, 좌우 약간 다르게)
            // 에디터에서 실제 센서를 읽는 중(PoseBridge Editor Read Real Emg 켜짐)이면 가짜 값은 넣지 않는다
            if (PoseBridge.Instance.EditorReadsRealEmg) return;
            emgTimer += Time.deltaTime;
            if (emgTimer >= 0.1f)
            {
                emgTimer = 0f;
                float depth01 = Mathf.InverseLerp(standAngle, sitAngle, currentAngle);
                float motion01 = Mathf.Clamp01(Mathf.Abs(currentAngle - prevAngle) / Mathf.Max(0.1f, speed * Time.deltaTime));
                float effort = Mathf.Clamp01(depth01 * 0.72f + motion01 * 0.38f);
                // 주먹 쥐기: G를 누르는 동안 왼쪽(아래팔) 채널 힘이 서서히 오르고, 떼면 서서히 내려간다
                gripEffort = Mathf.MoveTowards(gripEffort, keyGrip ? 1f : 0f, 0.35f);
                float effortL = Mathf.Max(effort, gripEffort);

                float noiseL = Mathf.PerlinNoise(Time.time * 3.1f, 1.3f) * 90f;
                float noiseR = Mathf.PerlinNoise(Time.time * 3.1f, 7.7f) * 90f;

                float lBias = keyAsym ? 0.62f : 1.0f;
                float rBias = keyAsym ? 1.08f : 0.93f;

                var emg = new EmgFrame
                {
                    l = Mathf.Clamp(emgRest + (emgPeak - emgRest) * effortL * lBias + noiseL, 0f, 4095f),
                    r = Mathf.Clamp(emgRest + (emgPeak - emgRest) * effort * rBias + noiseR, 0f, 4095f),
                    ms = (long)(Time.time * 1000f),
                };
                PoseBridge.Instance.InjectEmg(emg);
            }
        }

        enum SimKey { Space, A, L, H, G }

        static bool IsKeyHeld(SimKey key)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                switch (key)
                {
                    case SimKey.Space: return kb.spaceKey.isPressed;
                    case SimKey.A:     return kb.aKey.isPressed;
                    case SimKey.L:     return kb.lKey.isPressed;
                    case SimKey.H:     return kb.hKey.isPressed;
                    case SimKey.G:     return kb.gKey.isPressed;
                }
            }
            return false;
#else
            switch (key)
            {
                case SimKey.Space: return Input.GetKey(KeyCode.Space);
                case SimKey.A:     return Input.GetKey(KeyCode.A);
                case SimKey.L:     return Input.GetKey(KeyCode.L);
                case SimKey.H:     return Input.GetKey(KeyCode.H);
                case SimKey.G:     return Input.GetKey(KeyCode.G);
                default:           return false;
            }
#endif
        }
    }
}
