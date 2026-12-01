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

        // 화면 전환 시 호출: seq + 1 후 stations/{sid}/ui 발행
        public int PublishUi(string step, string title, string sub, List<RemoteOption> options, int remain = -1, int count = -1)
        {
            CurrentSeq++;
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

        // JS SendMessage("MiriBridge", "OnRemote", json) 진입점 (JS에서만 불러서 코드 제거되지 않게 Preserve)
        [Preserve]
        public void OnRemote(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                var input = JsonUtility.FromJson<RemoteInputPayload>(json);
                HandleInput(input.id, input.seq, "iPad");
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

        bool HandleInput(string id, int seq, string source)
        {
            if (string.IsNullOrEmpty(id)) return false;

            // 4-4 규칙: 현재 seq와 일치할 때만 처리, 같은 seq 두 번째 입력은 무시
            if (seq != CurrentSeq)
            {
                if (logRemoteEvents)
                    Debug.Log($"[RemoteBridge] 이전/불일치 seq 무시 ({source}: id={id}, seq={seq}, cur={CurrentSeq})");
                return false;
            }

            // 꾹 누르기 버튼: "id:down" / "id:up"은 같은 화면에서 여러 번 오므로 소비 처리하지 않는다
            bool holdEdge = id.EndsWith(":down", StringComparison.Ordinal) || id.EndsWith(":up", StringComparison.Ordinal);
            string baseId = holdEdge ? id.Substring(0, id.LastIndexOf(':')) : id;

            if (seqConsumed && !holdEdge)
            {
                if (logRemoteEvents)
                    Debug.Log($"[RemoteBridge] 중복 입력 무시 ({source}: id={id}, seq={seq})");
                return false;
            }

            if (CurrentUi != null && CurrentUi.options != null && CurrentUi.options.Count > 0)
            {
                bool valid = false;
                for (int i = 0; i < CurrentUi.options.Count; i++)
                {
                    if (CurrentUi.options[i].id == baseId)
                    {
                        valid = true;
                        break;
                    }
                }
                if (!valid)
                {
                    if (logRemoteEvents)
                        Debug.LogWarning($"[RemoteBridge] 현재 화면에 없는 옵션 id 무시: {id}");
                    return false;
                }
            }

            if (!holdEdge) seqConsumed = true;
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
