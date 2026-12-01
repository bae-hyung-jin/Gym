using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Scripting;

namespace MiriSquat
{
    // 오늘의 기록 저장·구독 브릿지 (P4-5)
    // MiriBridge GameObject에 부착: WebGL은 MiriSaveRecord + OnRecords, 에디터는 메모리 저장소 사용
    public class RecordStore : MonoBehaviour
    {
        public static RecordStore Instance { get; private set; }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void MiriSaveRecord(string json);
#endif

        [Header("▼ [리허설 설정]")]
        [SerializeField] bool teamMode = false; // true: 팀 리허설 기록 (순위 계산 제외)

        public bool IsTeamMode
        {
            get => teamMode;
            set => teamMode = value;
        }

        public IReadOnlyList<RecordItem> TodayRecords => records;
        public event Action<IReadOnlyList<RecordItem>> RecordsUpdated;

        readonly List<RecordItem> records = new List<RecordItem>();

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public RecordItem SaveRecord(string nick, string ageGroup, string sex, int count)
        {
            var item = new RecordItem
            {
                nick = string.IsNullOrWhiteSpace(nick) ? "씩씩한 호랑이" : nick.Trim(),
                age = string.IsNullOrWhiteSpace(ageGroup) ? "70-74" : ageGroup,
                sex = sex == "M" ? "M" : "F",
                count = Mathf.Clamp(count, 0, 60),
                ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                team = teamMode,
            };

#if UNITY_WEBGL && !UNITY_EDITOR
            MiriSaveRecord(JsonUtility.ToJson(item));
            // 네트워크 지연 중에도 보드에 즉시 보이도록 로컬 반영 (OnRecords 수신 시 서버 목록으로 교체)
            records.Add(item);
            RecordsUpdated?.Invoke(records);
#else
            records.Add(item);
            Debug.Log($"[RecordStore] 에디터 메모리 저장: {item.nick} ({item.age}, {item.sex}, {item.count}회, team={item.team})");
            RecordsUpdated?.Invoke(records);
#endif
            return item;
        }

        // JS SendMessage("MiriBridge", "OnRecords", '{"items":[...]}') 진입점
        [Preserve]
        public void OnRecords(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                var wrapper = JsonUtility.FromJson<RecordListPayload>(json);
                records.Clear();
                if (wrapper != null && wrapper.items != null)
                {
                    records.AddRange(wrapper.items);
                }
                RecordsUpdated?.Invoke(records);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[RecordStore] OnRecords 파싱 실패: {e.Message}");
            }
        }

        public void ClearLocalRecords()
        {
            records.Clear();
            RecordsUpdated?.Invoke(records);
        }
    }
}
