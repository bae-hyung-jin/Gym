using UnityEngine;

namespace MiriSquat
{
    // P5-1: 양쪽 허벅지 근전도(EMG) 기준값 보정 · 0~1 정규화 · 30초 평균/최고 기록
    public class MuscleActivation : MonoBehaviour
    {
        [Header("▼ [정규화·연결 설정]")]
        [Range(0.05f, 1f)] [SerializeField] float emaAlpha = 0.3f;
        [SerializeField] float minCalibrationSpan = 200f; // 최소 rest + 200 보장
        [SerializeField] float disconnectTimeoutSeconds = 1.0f;
        [SerializeField] float defaultRestValue = 250f;
        [SerializeField] float defaultMaxValue = 1800f;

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
            IsConnected = lastReceiveTime >= 0f && (Time.unscaledTime - lastReceiveTime) <= disconnectTimeoutSeconds;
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
            lastReceiveTime = Time.unscaledTime;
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

            NormalizedLeft = emaAlpha * rawNormL + (1f - emaAlpha) * NormalizedLeft;
            NormalizedRight = emaAlpha * rawNormR + (1f - emaAlpha) * NormalizedRight;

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
