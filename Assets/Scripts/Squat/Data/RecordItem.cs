using System;

namespace MiriSquat
{
    // 4-6. 오늘의 기록 고정 JSON 구조: records/{yyyy-MM-dd}/{자동키}
    [Serializable]
    public struct RecordItem
    {
        public string nick;
        public string age;   // 예: "70-74" 또는 "80+"
        public string sex;   // "F" | "M"
        public int count;    // 0~60
        public long ts;      // Unix ms
        public bool team;    // true: 팀 리허설 기록 (순위 계산 제외)
    }

    // 4-8. OnRecords(json) 수신 래퍼 ({ "items": [...] })
    [Serializable]
    public class RecordListPayload
    {
        public RecordItem[] items;
    }
}
