using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Scripting;

namespace MiriSquat
{
    // 아이패드 리모컨 양방향 브릿지 (P3-4)
    // MiriBridge GameObject에 부착: PublishUi / UpdateInfo (C#->JS) 및 OnRemote / OnRemoteStatus (JS->C#)
    public class RemoteBridge : MonoBehaviour
    {
        public static RemoteBridge Instance { get; private set; }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void MiriPublishUi(string json);
#endif

        [Header("▼ [디버그 로그]")]
        [SerializeField] bool logRemoteEvents = false;

        public event Action<string> OptionChosen;
        public event Action<bool> OnlineStatusChanged;
        public event Action<RemoteUiPayload> UiPublished;

        static int s_globalSeq; // [추가] 씬 전환(intro -> AIGym -> SquatStation) 시에도 seq가 계속 증가해 리모컨이 즉시 갱신되도록 유지
        static long s_lastHandledTs; // [추가] stop_ex 등 긴급 정지 버튼이 seq 경합으로 무시되지 않도록 최신 타임스탬프 추적

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetGlobalSeq()
        {
            s_globalSeq = 0;
            s_lastHandledTs = 0;
        }

        public int CurrentSeq { get; private set; }
        public bool IsOnline { get; private set; }
        public RemoteUiPayload CurrentUi { get; private set; }
        public string LastInputSummary { get; private set; } = "(없음)";

        bool seqConsumed;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
#if UNITY_EDITOR
            IsOnline = true;
#else
            IsOnline = false;
#endif
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // 화면 전환 시 호출: 전역 seq + 1 후 stations/{sid}/ui 발행
        public int PublishUi(string step, string title, string sub, List<RemoteOption> options, int remain = -1, int count = -1)
        {
            s_globalSeq++;
            CurrentSeq = s_globalSeq;
            seqConsumed = false;

            var payload = new RemoteUiPayload
            {
                seq = CurrentSeq,
                step = step ?? "",
                title = title ?? "",
                sub = sub ?? "",
                options = options != null ? new List<RemoteOption>(options) : new List<RemoteOption>(),
                info = new RemoteInfo(remain, count),
                ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            };

            CurrentUi = payload;
            SendUiPayload(payload);
            UiPublished?.Invoke(payload);
            return CurrentSeq;
        }

        // 카운트다운/측정 중 1초마다 같은 seq로 숫자만 갱신
        public void UpdateInfo(int remain, int count)
        {
            if (CurrentUi == null) return;
            CurrentUi.info = new RemoteInfo(remain, count);
            CurrentUi.ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            SendUiPayload(CurrentUi);
            UiPublished?.Invoke(CurrentUi);
        }

        // 같은 seq에서 안내 문구(sub)만 부드럽게 갱신 (예: 센서 연결 상태)
        public void UpdateSub(string sub)
        {
            if (CurrentUi == null) return;
            if (CurrentUi.sub == (sub ?? "")) return;
            CurrentUi.sub = sub ?? "";
            CurrentUi.ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            SendUiPayload(CurrentUi);
            UiPublished?.Invoke(CurrentUi);
        }

        // JS SendMessage("MiriBridge", "OnRemote", json) 진입점
        [Preserve]
        public void OnRemote(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                var input = JsonUtility.FromJson<RemoteInputPayload>(json);
                HandleInput(input.id, input.seq, "iPad", input.ts);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[RemoteBridge] OnRemote 파싱 실패: {e.Message}");
            }
        }

        // JS SendMessage("MiriBridge", "OnRemoteStatus", "online"|"offline") 진입점
        [Preserve]
        public void OnRemoteStatus(string status)
        {
            bool online = string.Equals(status, "online", StringComparison.OrdinalIgnoreCase);
            if (IsOnline == online) return;
            IsOnline = online;
            if (logRemoteEvents) Debug.Log($"[RemoteBridge] Status: {(online ? "online" : "offline")}");
            OnlineStatusChanged?.Invoke(online);
        }

        // 직원 숫자키(1~5)로 현재 options의 0-based 항목 선택
        public bool TriggerOptionByIndex(int zeroBasedIndex)
        {
            if (CurrentUi == null || CurrentUi.options == null) return false;
            if (zeroBasedIndex < 0 || zeroBasedIndex >= CurrentUi.options.Count) return false;
            return HandleInput(CurrentUi.options[zeroBasedIndex].id, CurrentSeq, $"Key{zeroBasedIndex + 1}");
        }

        // 모니터 화면 버튼(직원·테스트용)에서도 동일한 seq 보호 경로 사용
        public bool TriggerOptionById(string optionId)
        {
            return HandleInput(optionId, CurrentSeq, "Monitor");
        }

        bool HasCurrentOption(string id)
        {
            if (CurrentUi == null || CurrentUi.options == null) return false;
            for (int i = 0; i < CurrentUi.options.Count; i++)
                if (CurrentUi.options[i].id == id) return true;
            return false;
        }

        bool HandleInput(string id, int seq, string source, long ts = 0)
        {
            if (string.IsNullOrEmpty(id)) return false;

            // [수정] '메인으로 나가기(go_intro)'는 어느 화면(30초 측정·연습 등 버튼 없는 화면 포함)에서든 즉시 작동해야 함
            bool isGlobalExit = id == "go_intro"
                && CurrentUi != null
                && CurrentUi.step != "intro"
                && (ts == 0 || ts > s_lastHandledTs)
                && seq >= CurrentSeq - 3 && seq <= CurrentSeq;

            // [수정] '운동 그만하기(stop_ex)'는 안전·종료 버튼이므로 직전 버튼(잠시 멈추기/각도 회전 등)과
            // seq가 1~2칸 어긋나더라도 새로운 터치(ts 증가)라면 무시하지 않고 즉시 종료 처리한다.
            bool isFreshStop = id == "stop_ex"
                && ts > s_lastHandledTs
                && HasCurrentOption("stop_ex")
                && seq >= CurrentSeq - 2 && seq <= CurrentSeq;

            if (!isGlobalExit && !isFreshStop)
            {
                // 4-4 규칙: 현재 seq와 일치할 때만 처리, 같은 seq 두 번째 입력은 무시
                if (seq != CurrentSeq)
                {
                    if (logRemoteEvents)
                        Debug.Log($"[RemoteBridge] 이전/불일치 seq 무시 ({source}: id={id}, seq={seq}, cur={CurrentSeq})");
                    return false;
                }

                if (seqConsumed)
                {
                    if (logRemoteEvents)
                        Debug.Log($"[RemoteBridge] 중복 입력 무시 ({source}: id={id}, seq={seq})");
                    return false;
                }

                if (CurrentUi != null && CurrentUi.options != null && CurrentUi.options.Count > 0)
                {
                    if (!HasCurrentOption(id))
                    {
                        if (logRemoteEvents)
                            Debug.LogWarning($"[RemoteBridge] 현재 화면에 없는 옵션 id 무시: {id}");
                        return false;
                    }
                }
            }

            seqConsumed = true;
            if (ts > s_lastHandledTs) s_lastHandledTs = ts;
            LastInputSummary = $"{source}:{id} (seq {seq})";
            if (logRemoteEvents) Debug.Log($"[RemoteBridge] 선택 처리: {LastInputSummary}");
            OptionChosen?.Invoke(id);
            return true;
        }

        void SendUiPayload(RemoteUiPayload payload)
        {
            string json = JsonUtility.ToJson(payload);
#if UNITY_WEBGL && !UNITY_EDITOR
            MiriPublishUi(json);
#else
            if (logRemoteEvents)
                Debug.Log($"[RemoteBridge] PublishUi seq={payload.seq} step={payload.step} title={payload.title} opts={payload.options.Count}");
#endif
        }
    }
}
