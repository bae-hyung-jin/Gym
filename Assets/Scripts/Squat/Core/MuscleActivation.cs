using UnityEngine;

namespace MiriSquat
{
    // P5-1: 양쪽 허벅지 근전도(EMG) 기준값 보정 · 0~1 정규화 · 30초 평균/최고 기록
    public class MuscleActivation : MonoBehaviour
    {
        [Header("▼ [정규화·연결 설정]")]
        [Tooltip("값을 부드럽게 만드는 시간(초). 값이 오는 간격과 상관없이 같은 느낌이 나게 시간 기준으로 계산한다. 0이면 받은 값 그대로")]
        [SerializeField] float smoothingSeconds = 0.15f;
        [SerializeField] float minCalibrationSpan = 30f; // 최소 rest + 30 보장 (2026-12-21 실측: 휴식 약 40, 주먹 쥠 200 이상)
        [Tooltip("이 시간 동안 값이 안 오면 끊김으로 본다. WebGL에서는 Firebase로 0.5~1초에 한 번 오므로 3초 이상 (3초보다 작게 넣어도 3초로 씀)")]
        [SerializeField] float disconnectTimeoutSeconds = 3.0f;
        const float MinDisconnectTimeoutSeconds = 3.0f;
        [SerializeField] float defaultRestValue = 5f;   // 보정 전 기본 휴식값 (2026-12-22 잡음 필터 펌웨어, 아래팔 쉴 때 2~8)
        [SerializeField] float defaultMaxValue = 100f;  // 보정 전 기본 최대값 (쥘 때 50~100)

        public float NormalizedLeft { get; private set; }
        public float NormalizedRight { get; private set; }
        public float RawLeft { get; private set; }
        public float RawRight { get; private set; }
        public float RestLeft => restL;
        public float RestRight => restR;
        public float MaxLeft => maxL;
        public float MaxRight => maxR;
        public bool IsConnected { get; private set; }

        public float AvgLeft => sampleCount > 0 ? sumLeft / sampleCount : 0f;
        public float AvgRight => sampleCount > 0 ? sumRight / sampleCount : 0f;
        public float PeakLeft { get; private set; }
        public float PeakRight { get; private set; }

        float restL, restR;
        float maxL, maxR;
        bool restCalibrating;
        float restSumL, restSumR;
        int restSamples;

        bool peakCapturing;
        bool recording;
        float sumLeft, sumRight;
        int sampleCount;
        float lastReceiveTime = -99f;

        void Awake()
        {
            ResetCalibration();
        }

        void OnEnable()
        {
            if (PoseBridge.Instance != null)
                PoseBridge.Instance.EmgReceived += OnEmgReceived;
        }

        void Start()
        {
            if (PoseBridge.Instance != null)
            {
                PoseBridge.Instance.EmgReceived -= OnEmgReceived;
                PoseBridge.Instance.EmgReceived += OnEmgReceived;
            }
        }

        void OnDisable()
        {
            if (PoseBridge.Instance != null)
                PoseBridge.Instance.EmgReceived -= OnEmgReceived;
        }

        void Update()
        {
            float timeout = Mathf.Max(disconnectTimeoutSeconds, MinDisconnectTimeoutSeconds);
            IsConnected = lastReceiveTime >= 0f && (Time.unscaledTime - lastReceiveTime) <= timeout;
        }

        public void ResetCalibration()
        {
            restL = defaultRestValue;
            restR = defaultRestValue;
            maxL = Mathf.Max(defaultMaxValue, restL + minCalibrationSpan);
            maxR = Mathf.Max(defaultMaxValue, restR + minCalibrationSpan);
            restCalibrating = false;
            peakCapturing = false;
            recording = false;
            NormalizedLeft = 0f;
            NormalizedRight = 0f;
            ResetRecording();
        }

        // 수동 보정(F2 등): 현재 기준값으로 즉시 재설정
        public void Calibrate(float newRestL, float newRestR, float newMaxL, float newMaxR)
        {
            restL = newRestL;
            restR = newRestR;
            maxL = Mathf.Max(newMaxL, restL + minCalibrationSpan);
            maxR = Mathf.Max(newMaxR, restR + minCalibrationSpan);
        }

        // 연습 단계 시작 2초 동안 가만히 앉은 상태의 평균값 측정 시작
        public void BeginRestCalibration()
        {
            restCalibrating = true;
            peakCapturing = false;
            restSumL = 0f;
            restSumR = 0f;
            restSamples = 0;
        }

        public void EndRestCalibration()
        {
            restCalibrating = false;
            if (restSamples > 0)
            {
                restL = restSumL / restSamples;
                restR = restSumR / restSamples;
            }
            maxL = restL + minCalibrationSpan;
            maxR = restR + minCalibrationSpan;
        }

        // 연습 1회 동안 최대값 수집
        public void BeginPracticePeakCapture()
        {
            peakCapturing = true;
        }

        public void EndPracticePeakCapture()
        {
            peakCapturing = false;
            maxL = Mathf.Max(maxL, restL + minCalibrationSpan);
            maxR = Mathf.Max(maxR, restR + minCalibrationSpan);
        }

        public void ResetRecording()
        {
            sumLeft = 0f;
            sumRight = 0f;
            sampleCount = 0;
            PeakLeft = 0f;
            PeakRight = 0f;
        }

        public void SetRecording(bool on)
        {
            recording = on;
        }

        void OnEmgReceived(EmgFrame frame)
        {
            float now = Time.unscaledTime;
            float dt = lastReceiveTime >= 0f ? now - lastReceiveTime : 0f;
            lastReceiveTime = now;
            IsConnected = true;
            RawLeft = frame.l;
            RawRight = frame.r;

            if (restCalibrating)
            {
                restSumL += frame.l;
                restSumR += frame.r;
                restSamples++;
            }

            if (peakCapturing || recording)
            {
                // 연습 또는 측정 중 기존 max보다 큰 값이 들어오면 max 자동 갱신
                if (frame.l > maxL) maxL = frame.l;
                if (frame.r > maxR) maxR = frame.r;
            }

            float spanL = Mathf.Max(minCalibrationSpan, maxL - restL);
            float spanR = Mathf.Max(minCalibrationSpan, maxR - restR);

            float rawNormL = Mathf.Clamp01((frame.l - restL) / spanL);
            float rawNormR = Mathf.Clamp01((frame.r - restR) / spanR);

            // 시간 기준 부드럽게: 값이 0.1초마다 오든 1초마다 오든 같은 반응 속도
            // (예전엔 받을 때마다 30%씩만 따라가서, 0.6초 간격이면 화면이 2초 가까이 늦었다)
            float alpha = (smoothingSeconds <= 0f || dt <= 0f) ? 1f : 1f - Mathf.Exp(-dt / smoothingSeconds);
            NormalizedLeft = alpha * rawNormL + (1f - alpha) * NormalizedLeft;
            NormalizedRight = alpha * rawNormR + (1f - alpha) * NormalizedRight;

            if (recording)
            {
                sumLeft += NormalizedLeft;
                sumRight += NormalizedRight;
                sampleCount++;
                if (NormalizedLeft > PeakLeft) PeakLeft = NormalizedLeft;
                if (NormalizedRight > PeakRight) PeakRight = NormalizedRight;
            }
        }
    }
}
