using System;
using UnityEngine;
using UnityEngine.UI;

// 맞춤 코스 기구 시범 영상 창 (AIGym 씬 DemoVideoCanvas/Panel_DemoVideo, DemoVideoUiBuilder가 씬에 만들어 둔 오브젝트).
// 리모컨 '영상 보기'가 열고, '다시 보기'·'닫기'는 리모컨과 큰 화면 버튼이 같이 쓴다.
public class DemoVideoPanel : MonoBehaviour
{
    [SerializeField] GameObject panel;
    [SerializeField] RawImage video;
    [SerializeField] Text title;
    [SerializeField] Text placeholder;
    [SerializeField] HomeDemoPlayer player;

    public static DemoVideoPanel Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.panel != null && Instance.panel.activeSelf;
    public static event Action Closed; // 리모컨이 영상 화면에서 원래 화면으로 돌아가는 데 쓴다

    string path;

    void Awake()
    {
        Instance = this;
        if (player != null) player.Bind(video, placeholder);
        if (panel != null) panel.SetActive(false);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // clipId 예: "leg_ext" → StreamingAssets/RoutineVideos/leg_ext.mp4. 파일이 없으면 HomeDemoPlayer가 안내 문구를 띄운다.
    public static bool Show(string clipId, string label)
    {
        if (Instance == null || Instance.panel == null) return false;
        var s = Instance;
        s.path = string.IsNullOrEmpty(clipId) ? "" : $"RoutineVideos/{clipId}.mp4";
        if (s.title != null) s.title.text = $"{label} 시범 영상";
        s.panel.SetActive(true);
        s.Replay();
        return true;
    }

    // 큰 화면 '다시 보기' 버튼 OnClick
    public void Replay()
    {
        if (player != null) player.Play(path);
    }

    // 큰 화면 '닫기' 버튼 OnClick
    public void Close()
    {
        if (player != null) player.Stop();
        if (panel != null) panel.SetActive(false);
        Closed?.Invoke();
    }
}
