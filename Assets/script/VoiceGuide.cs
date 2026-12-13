using System.Runtime.InteropServices;
using UnityEngine;

// [추가] 화면이 바뀔 때 앞 화면의 안내 음성을 한 번에 끊는다.
// 헬스장 트레이너 음성(TrainerVoice: Gemini TTS / 브라우저 음성)과 스쿼트 체험 음성(MiriSquat.Speech)을 모두 멈추고,
// 아직 받는 중인 Gemini 음성은 도착해도 재생하지 않는다.
// 씬을 옮기기 직전, 아이패드에서 화면을 바꾸는 버튼을 눌렀을 때 부른다.
public static class VoiceGuide
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern void WebSpeechStop();
#endif

    public static void StopAll()
    {
        TrainerVoice.StopAllInstances();
        MiriSquat.Speech.Stop();
#if UNITY_WEBGL && !UNITY_EDITOR
        // 트레이너 음성 재생기가 없는 씬에서도 브라우저가 읽고 있는 말을 끊는다
        WebSpeechStop();
#endif
    }
}
