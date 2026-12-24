using System;
using System.Collections.Generic;
using UnityEngine;

namespace MiriSquat
{
    // P2: 의자 스쿼트 횟수 카운트 및 시니어 맞춤 자세 피드백 판정기
    public class SquatCounter : MonoBehaviour
    {
        [Serializable]
        public struct RepRecord
        {
            public int repIndex;
            public float duration;
            public float minAngle;
            public string feedbackTag;
        }

        [Header("▼ [각도·필터 기준 (인스펙터에서 자유 조절)]")]
        [Range(0.05f, 1f)] [SerializeField] float emaAlpha = 0.35f;
        [SerializeField] float sitAngle = 115f;
        [SerializeField] float easySitAngle = 125f; // 무릎 불편 사용자용 완화된 앉기 기준
        [SerializeField] float standAngle = 155f;

        [Header("▼ [자세 피드백 기준]")]
        [SerializeField] float leanLimitAngle = 50f;
        [SerializeField] float asymmetryLimitAngle = 20f;
        [SerializeField] float asymmetryHoldSeconds = 0.5f;
        [SerializeField] float minRepDurationSeconds = 1.2f;
        [SerializeField] float notVisibleHoldSeconds = 0.5f;
        [SerializeField] float feedbackCooldownSeconds = 4.0f;
        [Tooltip("자세 값이 이 시간 넘게 한 번도 안 오면 카메라가 끊긴 것으로 본다. 사람이 안 보일 때도 0.5초마다 값이 오므로 그보다 길게 둔다")]
        [SerializeField] float poseSilentSeconds = 1.0f;

        public event Action<int> RepCompleted;
        // P2 공개 API: (code, message) — code: hidden | lean | asym | fast | good
        public event Action<string, string> FeedbackChanged;

        public int Count { get; private set; }
        public float SmoothedKneeAngle { get; private set; } = 170f;
        public bool IsTracking { get; private set; }
        public bool IsSitting { get; private set; }
        public bool IsEasyMode => easyMode;
        public float NotVisibleDuration { get; private set; }
        public List<RepRecord> Reps => records;
        public IReadOnlyList<RepRecord> Records => records;

        readonly List<RepRecord> records = new List<RepRecord>();
        readonly HashSet<string> sessionFeedbackTags = new HashSet<string>();

        bool counting;
        bool easyMode;
        bool emaInitialized;
        float sitStartTime;
        float currentRepMinAngle = 180f;
        string currentRepFeedbackTag = "";

        float lostStartTime = -1f;
        float asymStartTime = -1f;
        bool everReceivedPose;  // 카메라 없이 진행하는 경우(처음부터 값이 없음)와 도중에 끊긴 경우를 구분한다
        float silentDuration;   // 마지막 자세 값 뒤로 지난 시간
        string lastFeedbackText = "";
        float lastFeedbackTime = -99f;

        float ActiveSitAngle => easyMode ? easySitAngle : sitAngle;

        void OnEnable()
        {
            if (PoseBridge.Instance != null)
                PoseBridge.Instance.PoseReceived += OnPoseReceived;
        }

        void Start()
        {
            if (PoseBridge.Instance != null)
            {
                PoseBridge.Instance.PoseReceived -= OnPoseReceived;
                PoseBridge.Instance.PoseReceived += OnPoseReceived;
            }
        }

        void OnDisable()
        {
            if (PoseBridge.Instance != null)
                PoseBridge.Instance.PoseReceived -= OnPoseReceived;
        }

        // 2026-12-24: 카메라 선이 빠지면 "안 보임(ok:false)"조차 오지 않아 IsTracking이 켜진 채로 남고 30초가 계속 흘렀다.
        // 값이 끊긴 시간을 직접 재서 "안 보임"과 똑같이 다룬다. (deltaTime을 더하므로 브라우저 탭을 내렸다 와도 한꺼번에 늘지 않는다)
        void Update()
        {
            if (!everReceivedPose) return;
            silentDuration += Time.deltaTime;
            if (silentDuration < poseSilentSeconds) return;
            IsTracking = false;
            NotVisibleDuration = Mathf.Max(NotVisibleDuration, silentDuration);
        }

        public void ResetCount()
        {
            Count = 0;
            IsSitting = false;
            emaInitialized = false;
            SmoothedKneeAngle = 170f;
            currentRepMinAngle = 180f;
            currentRepFeedbackTag = "";
            lostStartTime = -1f;
            asymStartTime = -1f;
            NotVisibleDuration = 0f;
            silentDuration = 0f;
            lastFeedbackText = "";
            lastFeedbackTime = -99f;
            records.Clear();
            sessionFeedbackTags.Clear();
        }

        public void SetCounting(bool on)
        {
            counting = on;
            if (!on)
            {
                IsSitting = false;
                asymStartTime = -1f;
            }
        }

        public void SetEasyMode(bool easy)
        {
            easyMode = easy;
        }

        public List<string> GetDistinctFeedbackTags()
        {
            return new List<string>(sessionFeedbackTags);
        }

        void OnPoseReceived(PoseFrame frame)
        {
            float now = frame.t > 0f ? frame.t : Time.time;
            everReceivedPose = true;
            silentDuration = 0f;

            // 1순위: 사람 안 보임 (0.5초 이상 시 상태 유지, 카운트 안 함)
            if (!frame.ok)
            {
                IsTracking = false;
                if (lostStartTime < 0f) lostStartTime = now;
                NotVisibleDuration = now - lostStartTime;

                if (counting && NotVisibleDuration >= notVisibleHoldSeconds)
                {
                    EmitFeedback("hidden", "몸 전체가 화면에 보이게 서 주세요", now, recordSessionTag: true);
                }
                return;
            }

            IsTracking = true;
            lostStartTime = -1f;
            NotVisibleDuration = 0f;

            float avgKnee = (frame.lk + frame.rk) * 0.5f;
            SmoothedKneeAngle = emaInitialized
                ? (emaAlpha * avgKnee + (1f - emaAlpha) * SmoothedKneeAngle)
                : avgKnee;
            emaInitialized = true;

            if (!counting) return;

            // 좌우 무릎 각도 차이 추적
            float kneeDiff = Mathf.Abs(frame.lk - frame.rk);
            if (kneeDiff > asymmetryLimitAngle)
            {
                if (asymStartTime < 0f) asymStartTime = now;
            }
            else
            {
                asymStartTime = -1f;
            }

            // 상태 전이: Standing <-> Sitting (히스테리시스)
            if (!IsSitting)
            {
                if (SmoothedKneeAngle < ActiveSitAngle)
                {
                    IsSitting = true;
                    sitStartTime = now;
                    currentRepMinAngle = SmoothedKneeAngle;
                    currentRepFeedbackTag = "";
                }
            }
            else
            {
                if (SmoothedKneeAngle < currentRepMinAngle)
                    currentRepMinAngle = SmoothedKneeAngle;

                if (SmoothedKneeAngle > standAngle)
                {
                    IsSitting = false;
                    float duration = now - sitStartTime;
                    Count++;

                    string tag = currentRepFeedbackTag;
                    if (duration < minRepDurationSeconds)
                    {
                        tag = "fast";
                        EmitFeedback("fast", "조금만 천천히 해 볼까요", now, recordSessionTag: true);
                    }
                    else
                    {
                        string praise = (Count % 3 == 0) ? "아주 잘하고 계세요" : "좋아요!";
                        EmitFeedback("good", praise, now, recordSessionTag: false);
                    }

                    records.Add(new RepRecord
                    {
                        repIndex = Count,
                        duration = duration,
                        minAngle = currentRepMinAngle,
                        feedbackTag = string.IsNullOrEmpty(tag) ? "good" : tag,
                    });

                    RepCompleted?.Invoke(Count);
                    currentRepMinAngle = 180f;
                    currentRepFeedbackTag = "";
                    return;
                }
            }

            // 실시간 자세 피드백 (우선순위: 상체 숙임 > 좌우 불균형)
            if (IsSitting && frame.lean > leanLimitAngle)
            {
                currentRepFeedbackTag = "lean";
                EmitFeedback("lean", "가슴을 펴고 천천히 일어나 볼까요", now, recordSessionTag: true);
            }
            else if (asymStartTime >= 0f && (now - asymStartTime) >= asymmetryHoldSeconds)
            {
                if (string.IsNullOrEmpty(currentRepFeedbackTag))
                    currentRepFeedbackTag = "asym";
                EmitFeedback("asym", "양쪽 다리에 고르게 힘을 주세요", now, recordSessionTag: true);
            }
        }

        void EmitFeedback(string code, string message, float now, bool recordSessionTag)
        {
            if (string.IsNullOrEmpty(message)) return;
            if (recordSessionTag && !string.IsNullOrEmpty(code))
                sessionFeedbackTags.Add(code);

            // 같은 말은 4초 안에 반복하지 않음
            if (message == lastFeedbackText && (now - lastFeedbackTime) < feedbackCooldownSeconds)
                return;

            lastFeedbackText = message;
            lastFeedbackTime = now;
            FeedbackChanged?.Invoke(code, message);
        }
    }
}
