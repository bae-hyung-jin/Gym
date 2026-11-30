using System;
using UnityEngine;

namespace MiriSquat
{
    // [추가] T5: 30초 의자 일어서기 연령대별 기준표 ScriptableObject (국민체력100 또는 Rikli & Jones 수치 교체 가능)
    [CreateAssetMenu(fileName = "ChairStandNorms", menuName = "MiriSquat/Chair Stand Norms")]
    public class ChairStandNorms : ScriptableObject
    {
        [Serializable]
        public struct AgeRangeNorm
        {
            public string label;   // 예: "70~74"
            public int startAge;   // 예: 70
            public int endAge;     // 예: 74
            public int femaleMin;
            public int femaleMax;
            public int maleMin;
            public int maleMax;

            public int Min(bool isFemale) => isFemale ? femaleMin : maleMin;
            public int Max(bool isFemale) => isFemale ? femaleMax : maleMax;
            public float Mid(bool isFemale) => (Min(isFemale) + Max(isFemale)) * 0.5f;
        }

        public struct Evaluation
        {
            public string ageGroupCode;   // 예: "70-74"
            public string ageGroupLabel;  // 예: "70~74세"
            public string levelCode;      // "above" | "within" | "below"
            public string levelSummary;   // 예: "기준 안이에요"
            public string levelDetail;    // 예: "70~74세 여성 기준(10~15회) 안이에요"
            public string fitnessAgeText; // 예: "약 70~74세 수준 (참고용)"
            public string sourceCitation;
        }

        [Header("▼ [기준 출처 표기]")]
        public string sourceCitation = "참고 기준: 시니어 체력검사(Rikli & Jones) 30초 의자 일어서기";

        [Header("▼ [연령대별 30초 의자 일어서기 정상 범위]")]
        public AgeRangeNorm[] entries = DefaultEntries();

        public static AgeRangeNorm[] DefaultEntries()
        {
            return new[]
            {
                new AgeRangeNorm { label = "60~64", startAge = 60, endAge = 64, femaleMin = 12, femaleMax = 17, maleMin = 14, maleMax = 19 },
                new AgeRangeNorm { label = "65~69", startAge = 65, endAge = 69, femaleMin = 11, femaleMax = 16, maleMin = 12, maleMax = 18 },
                new AgeRangeNorm { label = "70~74", startAge = 70, endAge = 74, femaleMin = 10, femaleMax = 15, maleMin = 12, maleMax = 17 },
                new AgeRangeNorm { label = "75~79", startAge = 75, endAge = 79, femaleMin = 10, femaleMax = 15, maleMin = 11, maleMax = 17 },
                new AgeRangeNorm { label = "80~84", startAge = 80, endAge = 84, femaleMin = 9,  femaleMax = 14, maleMin = 10, maleMax = 15 },
                new AgeRangeNorm { label = "85~89", startAge = 85, endAge = 89, femaleMin = 8,  femaleMax = 13, maleMin = 8,  maleMax = 14 },
                new AgeRangeNorm { label = "90~94", startAge = 90, endAge = 94, femaleMin = 4,  femaleMax = 11, maleMin = 7,  maleMax = 12 },
            };
        }

        public static ChairStandNorms CreateRuntimeDefault()
        {
            var inst = CreateInstance<ChairStandNorms>();
            inst.entries = DefaultEntries();
            return inst;
        }

        public Evaluation Evaluate(int startAge, bool isFemale, int count)
        {
            var list = (entries != null && entries.Length > 0) ? entries : DefaultEntries();

            // 선택한 연령대에 가장 가까운 항목 찾기
            AgeRangeNorm selected = list[0];
            int bestAgeDiff = int.MaxValue;
            for (int i = 0; i < list.Length; i++)
            {
                int diff = Mathf.Abs(list[i].startAge - startAge);
                if (diff < bestAgeDiff)
                {
                    bestAgeDiff = diff;
                    selected = list[i];
                }
            }

            int min = selected.Min(isFemale);
            int max = selected.Max(isFemale);
            string sexKor = isFemale ? "여성" : "남성";

            string levelCode;
            string levelSummary;
            string levelDetail;
            if (count > max)
            {
                levelCode = "above";
                levelSummary = "또래 평균보다 훌륭해요!";
                levelDetail = $"{selected.label}세 {sexKor} 평균({min}~{max}회)보다 높아요!";
            }
            else if (count >= min)
            {
                levelCode = "within";
                levelSummary = "또래 평균만큼 잘하셨어요";
                levelDetail = $"{selected.label}세 {sexKor} 평균({min}~{max}회) 안에 들어요.";
            }
            else
            {
                levelCode = "below";
                levelSummary = "조금 아쉬워요";
                levelDetail = $"{selected.label}세 {sexKor} 평균({min}~{max}회)보다 조금 적어요.\n꾸준히 하시면 금방 좋아져요!";
            }

            // 체력 나이(참고용): 같은 성별 표에서 범위 중간값과 가장 가까운 연령대
            AgeRangeNorm closest = list[0];
            float bestMidDiff = float.MaxValue;
            for (int i = 0; i < list.Length; i++)
            {
                float diff = Mathf.Abs(list[i].Mid(isFemale) - count);
                if (diff < bestMidDiff)
                {
                    bestMidDiff = diff;
                    closest = list[i];
                }
            }

            string fitnessAge = count >= list[0].Max(isFemale)
                ? $"약 {list[0].label}세 이상 수준 (참고용)"
                : $"약 {closest.label}세 수준 (참고용)";

            return new Evaluation
            {
                ageGroupCode = $"{selected.startAge}-{selected.endAge}",
                ageGroupLabel = $"{selected.label}세",
                levelCode = levelCode,
                levelSummary = levelSummary,
                levelDetail = levelDetail,
                fitnessAgeText = fitnessAge,
                sourceCitation = sourceCitation,
            };
        }
    }
}
