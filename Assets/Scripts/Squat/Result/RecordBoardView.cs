using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace MiriSquat
{
    // P4-5: 오늘의 기록 보드 (상위 5명 + 내 순위 / 3명 미만 시 기준 범위 막대 표시 / team 연습 기록 분리)
    public class RecordBoardView : MonoBehaviour
    {
        [Header("▼ [데이터 참조]")]
        [SerializeField] RecordStore recordStore;
        [SerializeField] ChairStandNorms normsAsset;

        [Header("▼ [UI 슬롯 (TMP 또는 UI Text)]")]
        [SerializeField] UiTextSlot totalParticipantsText; // "오늘 함께한 분 ○○명"
        [SerializeField] UiTextSlot mySummaryText;         // "오늘 70~74세 여성 8명 중 3번째" 또는 기준 범위 안내
        [SerializeField] UiTextSlot leaderboardText;       // 상위 5명 목록 또는 기준 범위 막대 텍스트
        [SerializeField] UiTextSlot nextGoalText;          // "다음 목표: ○회" (하위·꼴찌 표현 금지)
        [SerializeField] UiTextSlot practiceRecordsText;   // 팀 리허설 기록(회색 "연습 기록", 선택)

        [Header("▼ [3명 미만 기준 범위 막대 (선택)]")]
        [SerializeField] GameObject normBarGroup;
        [SerializeField] RectTransform normBarTrack;
        [SerializeField] RectTransform normBarMarker;

        ChairStandNorms runtimeNorms;
        RecordItem currentRecord;
        bool hasCurrentRecord;

        ChairStandNorms ActiveNorms
        {
            get
            {
                if (normsAsset != null) return normsAsset;
                if (runtimeNorms == null) runtimeNorms = ChairStandNorms.CreateRuntimeDefault();
                return runtimeNorms;
            }
        }

        void Awake()
        {
            if (recordStore == null) recordStore = GetComponent<RecordStore>() ?? RecordStore.Instance;
        }

        void OnEnable()
        {
            if (recordStore == null) recordStore = RecordStore.Instance;
            if (recordStore != null)
                recordStore.RecordsUpdated += OnRecordsUpdated;
            if (hasCurrentRecord) Refresh();
        }

        void OnDisable()
        {
            if (recordStore != null)
                recordStore.RecordsUpdated -= OnRecordsUpdated;
        }

        public void ShowBoard(RecordItem myRecord)
        {
            currentRecord = myRecord;
            hasCurrentRecord = true;
            Refresh();
        }

        void OnRecordsUpdated(IReadOnlyList<RecordItem> _)
        {
            if (hasCurrentRecord) Refresh();
        }

        public void Refresh()
        {
            var all = recordStore != null ? recordStore.TodayRecords : System.Array.Empty<RecordItem>();

            int totalRealCount = 0;
            var sameGroupReal = new List<RecordItem>();
            var teamRecords = new List<RecordItem>();

            for (int i = 0; i < all.Count; i++)
            {
                var r = all[i];
                if (r.team)
                {
                    teamRecords.Add(r);
                    continue;
                }

                totalRealCount++;
                if (r.age == currentRecord.age && r.sex == currentRecord.sex)
                    sameGroupReal.Add(r);
            }

            totalParticipantsText.SetText($"오늘 함께한 분 {totalRealCount}명");

            int startAge = ChairStandNorms.ParseStartAge(currentRecord.age);
            bool isFemale = currentRecord.sex != "M";
            string sexKor = isFemale ? "여성" : "남성";
            string ageLabel = currentRecord.age == "80+" ? "80세 이상" : currentRecord.age.Replace("-", "~") + "세";
            var eval = ActiveNorms.Evaluate(startAge, isFemale, currentRecord.count);

            nextGoalText.SetText($"다음 목표: {eval.nextGoalCount}회");

            // 같은 그룹 기록이 3명 미만(또는 팀 리허설 기록)이면 순위 대신 기준 범위 막대 위 내 기록 표시
            if (currentRecord.team || sameGroupReal.Count < 3)
            {
                if (normBarGroup != null) normBarGroup.SetActive(true);
                UpdateBarMarker(eval.barPosition01);

                string prefix = currentRecord.team ? "[연습 기록] " : "";
                mySummaryText.SetText($"{prefix}{currentRecord.nick}님 · {currentRecord.count}회 ({eval.levelSummary})");

                string barAscii = BuildTextBar(eval.barPosition01);
                leaderboardText.SetText(
                    $"{ageLabel} {sexKor} 기준 범위 ({eval.minCount}~{eval.maxCount}회)\n" +
                    $"{barAscii}\n" +
                    $"내 기록: {currentRecord.count}회 · {eval.fitnessAgeText}");
            }
            else
            {
                if (normBarGroup != null) normBarGroup.SetActive(false);

                // 횟수 내림차순, 같으면 먼저 기록한 순
                sameGroupReal.Sort((a, b) =>
                {
                    int cmp = b.count.CompareTo(a.count);
                    return cmp != 0 ? cmp : a.ts.CompareTo(b.ts);
                });

                int myRank = 1;
                for (int i = 0; i < sameGroupReal.Count; i++)
                {
                    if (sameGroupReal[i].nick == currentRecord.nick &&
                        sameGroupReal[i].count == currentRecord.count &&
                        sameGroupReal[i].ts == currentRecord.ts)
                    {
                        myRank = i + 1;
                        break;
                    }
                    if (sameGroupReal[i].count > currentRecord.count)
                        myRank = i + 2;
                }

                mySummaryText.SetText($"오늘 {ageLabel} {sexKor} {sameGroupReal.Count}명 중 {myRank}번째");

                var sb = new StringBuilder();
                int limit = Mathf.Min(5, sameGroupReal.Count);
                for (int i = 0; i < limit; i++)
                {
                    var r = sameGroupReal[i];
                    bool isMe = r.nick == currentRecord.nick && r.count == currentRecord.count && r.ts == currentRecord.ts;
                    string mark = isMe ? "  ◀ 나" : "";
                    sb.AppendLine($"{i + 1}. {r.nick} — {r.count}회{mark}");
                }
                leaderboardText.SetText(sb.ToString().TrimEnd());
            }

            if (teamRecords.Count > 0)
            {
                var tsb = new StringBuilder();
                tsb.Append("연습 기록: ");
                int tLimit = Mathf.Min(3, teamRecords.Count);
                for (int i = 0; i < tLimit; i++)
                {
                    if (i > 0) tsb.Append(" · ");
                    tsb.Append($"{teamRecords[i].nick}({teamRecords[i].count}회)");
                }
                practiceRecordsText.SetColor(new Color(0.6f, 0.64f, 0.7f, 1f));
                practiceRecordsText.SetText(tsb.ToString());
            }
            else
            {
                practiceRecordsText.SetText("");
            }
        }

        void UpdateBarMarker(float pos01)
        {
            if (normBarTrack == null || normBarMarker == null) return;
            float w = normBarTrack.rect.width;
            if (w <= 1f) return;
            var p = normBarMarker.anchoredPosition;
            p.x = Mathf.Lerp(-w * 0.5f, w * 0.5f, Mathf.Clamp01(pos01));
            normBarMarker.anchoredPosition = p;
        }

        static string BuildTextBar(float pos01)
        {
            const int slots = 16;
            int idx = Mathf.Clamp(Mathf.RoundToInt(pos01 * (slots - 1)), 0, slots - 1);
            var sb = new StringBuilder(slots + 4);
            sb.Append('[');
            for (int i = 0; i < slots; i++)
                sb.Append(i == idx ? '●' : '━');
            sb.Append(']');
            return sb.ToString();
        }
    }
}
