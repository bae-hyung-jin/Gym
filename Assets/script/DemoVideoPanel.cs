using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 맞춤 코스 시범 영상 창 (AIGym 씬 DemoVideoCanvas/Panel_DemoVideo, DemoVideoUiBuilder가 씬에 만들어 둔 오브젝트).
// 큰 화면 '루틴 영상보기'와 리모컨 '루틴 영상보기'가 같은 창을 연다. 이전 단계·다시 보기·다음 단계·닫기도 둘이 같이 쓴다.
public class DemoVideoPanel : MonoBehaviour
{
    [SerializeField] GameObject panel;
    [SerializeField] RawImage video;
    [SerializeField] Text title;
    [SerializeField] Text placeholder;
    [SerializeField] HomeDemoPlayer player;
    [SerializeField] Button prevButton;
    [SerializeField] Button nextButton;

    public static DemoVideoPanel Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.panel != null && Instance.panel.activeSelf;
    public static event Action Changed; // 열림·단계 바뀜 (리모컨 화면 갱신용)
    public static event Action Closed;  // 리모컨이 앞 화면으로 돌아가는 데 쓴다

    readonly List<(string label, string clip)> course = new();
    public int Index { get; private set; }
    public int Count => course.Count;
    public string CurrentTitle => title != null ? title.text : "";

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

    // items: (화면 문구, 영상 id) — 영상 id 예: "leg_ext" → StreamingAssets/RoutineVideos/leg_ext.mp4
    public static bool ShowCourse(List<(string label, string clip)> items, int start)
    {
        if (Instance == null || Instance.panel == null || items == null || items.Count == 0) return false;
        var s = Instance;
        s.course.Clear();
        s.course.AddRange(items);
        s.panel.SetActive(true);
        s.Go(Mathf.Clamp(start, 0, items.Count - 1));
        return true;
    }

    void Go(int i)
    {
        Index = i;
        if (title != null) title.text = $"{course[i].label} 시범 영상";
        if (prevButton != null) prevButton.interactable = i > 0;
        if (nextButton != null) nextButton.interactable = i < course.Count - 1;
        Replay();
        Changed?.Invoke();
    }

    // 큰 화면 버튼 OnClick
    public void Replay()
    {
        if (player != null && course.Count > 0) player.Play($"RoutineVideos/{course[Index].clip}.mp4");
    }

    public void Prev() { if (Index > 0) Go(Index - 1); }
    public void Next() { if (Index < course.Count - 1) Go(Index + 1); }

    public void Close()
    {
        if (player != null) player.Stop();
        if (panel != null) panel.SetActive(false);
        Closed?.Invoke();
    }
}
