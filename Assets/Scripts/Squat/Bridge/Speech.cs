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

        // [추가] Stop이 불릴 때마다 1씩 오른다. 늦게 오는 답(코치 한마디 등)이 그 사이 화면이 바뀌었는지 확인할 때 쓴다.
        public static int StopCount { get; private set; }

        public static void Stop()
        {
            StopCount++;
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
