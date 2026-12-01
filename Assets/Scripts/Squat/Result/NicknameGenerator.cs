using UnityEngine;

namespace MiriSquat
{
    // P4-5: 개인정보 없는 자동 닉네임 생성기 (형용사 20 × 동물 20 = 400조합)
    public static class NicknameGenerator
    {
        static readonly string[] Adjectives =
        {
            "씩씩한", "건강한", "활기찬", "다정한", "반가운",
            "행복한", "든든한", "부지런한", "명랑한", "기운찬",
            "따뜻한", "멋진", "유쾌한", "싱그러운", "상쾌한",
            "당당한", "즐거운", "씩씩하고 밝은", "튼튼한", "화사한",
        };

        static readonly string[] Animals =
        {
            "호랑이", "사슴", "토끼", "다람쥐", "제비",
            "학", "거북이", "강아지", "고양이", "부엉이",
            "참새", "수달", "여우", "판다", "기린",
            "돌고래", "나비", "까치", "곰", "사자",
        };

        public static string Generate(string avoid = null)
        {
            for (int attempt = 0; attempt < 10; attempt++)
            {
                string adj = Adjectives[Random.Range(0, Adjectives.Length)];
                string animal = Animals[Random.Range(0, Animals.Length)];
                // 20자 이내 유지 (Firebase rules: nick.length <= 20)
                string candidate = $"{adj} {animal}";
                if (candidate.Length > 20)
                    candidate = $"{Adjectives[0]} {animal}";
                if (candidate != avoid)
                    return candidate;
            }
            return "씩씩한 호랑이";
        }
    }
}
