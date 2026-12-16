using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

// [추가] 집 시범 영상(StreamingAssets/HomeDemo/{동작id}.mp4)을 RawImage에 반복 재생한다.
// 영상 파일이 아직 없으면 오류 대신 '시범 영상은 아직 준비 중이에요' 안내를 보여 준다.
// WebGL은 VideoClip 에셋을 재생할 수 없어서 StreamingAssets 주소(URL)로 재생한다.
// DoorSurvey가 있는 온보딩 캔버스는 꺼질 수 있어서, 시간이 걸리는 일(RunLater)도 이 컴포넌트가 대신 돌린다.
public class HomeDemoPlayer : MonoBehaviour
{
    VideoPlayer player;
    RenderTexture texture;
    RawImage target;
    Text placeholder;
    int playTicket;

    public void Bind(RawImage videoTarget, Text placeholderText)
    {
        target = videoTarget;
        placeholder = placeholderText;
        if (player != null) return;

        player = gameObject.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.isLooping = true;
        player.source = VideoSource.Url;
        player.renderMode = VideoRenderMode.RenderTexture;
        player.audioOutputMode = VideoAudioOutputMode.None; // 안내 음성은 TrainerVoice가 읽는다
        texture = new RenderTexture(1280, 720, 0);
        player.targetTexture = texture;
        player.prepareCompleted += OnPrepared;
        player.errorReceived += OnError;
    }

    // relativePath 예: "HomeDemo/leg_ext.mp4"
    public void Play(string relativePath)
    {
        Stop();
        int ticket = ++playTicket;
        if (target == null || player == null || string.IsNullOrEmpty(relativePath)) { ShowMissing(); return; }

        string url = Application.streamingAssetsPath + "/" + relativePath;
#if !UNITY_WEBGL || UNITY_EDITOR
        // 에디터·PC에서는 파일이 없으면 VideoPlayer가 콘솔 오류를 내므로 먼저 확인한다
        if (!System.IO.File.Exists(url)) { ShowMissing(); return; }
#endif
        target.enabled = false;
        SetPlaceholder("시범 영상을 불러오고 있어요...");
        player.url = url;
        player.Prepare();
        Debug.Log($"[시범 영상] 준비: {url} (#{ticket})");
    }

    public void Stop()
    {
        playTicket++;
        if (player != null && (player.isPlaying || player.isPrepared)) player.Stop();
        if (target != null) target.enabled = false;
    }

    void OnPrepared(VideoPlayer vp)
    {
        if (target == null) return;
        target.texture = texture;
        target.enabled = true;
        SetPlaceholder("");
        vp.Play();
    }

    void OnError(VideoPlayer vp, string message)
    {
        Debug.LogWarning($"[시범 영상] 재생 실패: {vp.url} ({message})");
        ShowMissing();
    }

    void ShowMissing()
    {
        if (target != null) target.enabled = false;
        SetPlaceholder("시범 영상은 아직 준비 중이에요.\n오른쪽 설명을 보고 천천히 따라 해 주세요.");
    }

    void SetPlaceholder(string text)
    {
        if (placeholder == null) return;
        placeholder.text = text;
        placeholder.enabled = !string.IsNullOrEmpty(text);
    }

    // 온보딩 캔버스가 꺼져 DoorSurvey 코루틴이 멈춰도 동작하도록 여기서 대신 기다린다
    public void RunLater(float seconds, Action action)
    {
        if (action == null) return;
        StartCoroutine(Later(seconds, action));
    }

    IEnumerator Later(float seconds, Action action)
    {
        yield return new WaitForSecondsRealtime(seconds);
        action();
    }

    void OnDestroy()
    {
        if (player != null)
        {
            player.prepareCompleted -= OnPrepared;
            player.errorReceived -= OnError;
        }
        if (texture != null) texture.Release();
    }
}
