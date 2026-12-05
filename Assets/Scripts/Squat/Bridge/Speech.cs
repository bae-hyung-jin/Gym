using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace MiriSquat
{
    // [추가] T7: 한국어 음성 안내 + 자막 이벤트 (WebGL은 MiriSpeech.jslib, 에디터는 Debug.Log)
    public static class Speech
    {
        public static event Action<string> SubtitleChanged;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void MiriSpeak(string text);
        [DllImport("__Internal")] static extern void MiriStopSpeak();
#endif

        public static void Say(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            SubtitleChanged?.Invoke(text);
#if UNITY_WEBGL && !UNITY_EDITOR
            MiriSpeak(text);
#else
            Debug.Log($"[MiriSpeech] {text}");
#endif
        }

        public static void Stop()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            MiriStopSpeak();
#endif
        }

        // 횟수 읽기용 자연스러운 한국어 수사 (1="하나", 2="둘", ..., 30="서른")
        public static string KoreanCount(int n)
        {
            if (n <= 0) return n.ToString();
            string[] ones = { "", "하나", "둘", "셋", "넷", "다섯", "여섯", "일곱", "여덟", "아홉" };
            string[] tens = { "", "열", "스물", "서른", "마흔", "쉰" };
            if (n < 60)
            {
                int t = n / 10;
                int o = n % 10;
                return tens[t] + ones[o];
            }
            return $"{n}회";
        }
    }
}
