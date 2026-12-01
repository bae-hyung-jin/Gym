using System.Text;
using UnityEngine;

namespace MiriSquat
{
    // P3-6 / P4-5 / P7: 직원용 F3 디버그 오버레이 (Unity FPS, Pose FPS, seq, 연결 상태, 마지막 input, 무릎 각도, 근전도 raw, 팀 리허설 모드 토글)
    public class DebugOverlay : MonoBehaviour
    {
        [Header("▼ [표시 설정]")]
        [SerializeField] bool visibleOnStart = false;

        [Header("▼ [연결 참조 (비워도 자동 탐색)]")]
        [SerializeField] ExperienceFlow flow;
        [SerializeField] SquatCounter counter;
        [SerializeField] MuscleActivation muscle;
        [SerializeField] RemoteBridge remoteBridge;
        [SerializeField] RecordStore recordStore;

        public bool IsVisible { get; private set; }

        int unityFrames;
        float fpsTimer;
        float unityFps;
        GUIStyle boxStyle;
        GUIStyle labelStyle;
        GUIStyle btnStyle;

        void Awake()
        {
            IsVisible = visibleOnStart;
            if (flow == null) flow = GetComponent<ExperienceFlow>() ?? FindFirstObjectByType<ExperienceFlow>();
            if (counter == null) counter = GetComponent<SquatCounter>() ?? FindFirstObjectByType<SquatCounter>();
            if (muscle == null) muscle = GetComponent<MuscleActivation>() ?? FindFirstObjectByType<MuscleActivation>();
            if (remoteBridge == null) remoteBridge = GetComponent<RemoteBridge>() ?? RemoteBridge.Instance;
            if (recordStore == null) recordStore = GetComponent<RecordStore>() ?? RecordStore.Instance;
            fpsTimer = Time.unscaledTime;
        }

        void Update()
        {
            unityFrames++;
            float now = Time.unscaledTime;
            if (now - fpsTimer >= 0.5f)
            {
                unityFps = unityFrames / Mathf.Max(0.001f, now - fpsTimer);
                unityFrames = 0;
                fpsTimer = now;
            }
        }

        public void Toggle()
        {
            IsVisible = !IsVisible;
        }

        public void SetVisible(bool on)
        {
            IsVisible = on;
        }

        void OnGUI()
        {
            if (!IsVisible) return;

            if (boxStyle == null)
            {
                boxStyle = new GUIStyle(GUI.skin.box);
                boxStyle.normal.background = MakeTex(2, 2, new Color(0.07f, 0.10f, 0.16f, 0.88f));
                boxStyle.padding = new RectOffset(14, 14, 12, 12);

                labelStyle = new GUIStyle(GUI.skin.label);
                labelStyle.fontSize = 15;
                labelStyle.normal.textColor = new Color(0.93f, 0.96f, 1f, 1f);
                labelStyle.richText = false;

                btnStyle = new GUIStyle(GUI.skin.button);
                btnStyle.fontSize = 14;
            }

            var poseBridge = PoseBridge.Instance;
            var rb = remoteBridge != null ? remoteBridge : RemoteBridge.Instance;
            var rs = recordStore != null ? recordStore : RecordStore.Instance;

            var sb = new StringBuilder();
            sb.AppendLine("[미리와봄 직원 디버그 (F3 토글)]");
            sb.AppendLine($"FPS: Unity {unityFps:F1} | Pose {(poseBridge != null ? poseBridge.PoseFps : 0f):F1}");

            string stepStr = flow != null ? flow.CurrentStep.ToString() : "-";
            int seq = rb != null ? rb.CurrentSeq : 0;
            string remoteState = rb != null ? (rb.IsOnline ? "ONLINE" : "OFFLINE") : "-";
            string lastIn = rb != null ? rb.LastInputSummary : "-";
            sb.AppendLine($"Step: {stepStr} | seq: {seq} | Remote: {remoteState}");
            sb.AppendLine($"Last Input: {lastIn}");

            if (poseBridge != null)
            {
                var p = poseBridge.LastPose;
                float smooth = counter != null ? counter.SmoothedKneeAngle : 0f;
                int cnt = counter != null ? counter.Count : 0;
                sb.AppendLine($"Pose: {(poseBridge.PoseAlive ? "ALIVE" : "DEAD")} ok={p.ok} lk={p.lk:F1} rk={p.rk:F1} avg={smooth:F1} lean={p.lean:F1} vis={p.vis:F2} cnt={cnt}");
            }

            if (muscle != null)
            {
                sb.AppendLine($"EMG: {(muscle.IsConnected ? "CONNECTED" : "OFF")} raw=({muscle.RawLeft:F0}, {muscle.RawRight:F0}) norm=({muscle.NormalizedLeft * 100f:F0}%, {muscle.NormalizedRight * 100f:F0}%)");
            }

            if (rb != null && rb.CurrentUi != null)
            {
                sb.AppendLine($"iPad Title: {rb.CurrentUi.title}");
                if (rb.CurrentUi.options != null && rb.CurrentUi.options.Count > 0)
                {
                    sb.Append("Keys [1-5]: ");
                    for (int i = 0; i < rb.CurrentUi.options.Count; i++)
                    {
                        if (i > 0) sb.Append(" | ");
                        sb.Append($"{i + 1}:{rb.CurrentUi.options[i].label}");
                    }
                    sb.AppendLine();
                }
            }

            sb.Append("Staff: F1=처음  F2=EMG보정  F3=디버그  F4=센서건너뛰기  Space=앉기(에디터)");

            GUILayout.BeginArea(new Rect(14, 14, 640, 290), boxStyle);
            GUILayout.Label(sb.ToString(), labelStyle);

            GUILayout.BeginHorizontal();
            if (rs != null)
            {
                string teamLabel = rs.IsTeamMode ? "팀 리허설 모드: ON (team=true)" : "팀 리허설 모드: OFF (실전)";
                if (GUILayout.Button(teamLabel, btnStyle, GUILayout.Height(30)))
                {
                    rs.IsTeamMode = !rs.IsTeamMode;
                }
            }
            if (flow != null && GUILayout.Button("F1 처음으로", btnStyle, GUILayout.Height(30), GUILayout.Width(110)))
            {
                flow.GoIdle();
            }
            if (flow != null && GUILayout.Button("F4 센서 스킵", btnStyle, GUILayout.Height(30), GUILayout.Width(110)))
            {
                flow.SkipSensorStep();
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        static Texture2D MakeTex(int w, int h, Color col)
        {
            var pix = new Color[w * h];
            for (int i = 0; i < pix.Length; i++) pix[i] = col;
            var tex = new Texture2D(w, h);
            tex.SetPixels(pix);
            tex.Apply();
            return tex;
        }
    }
}
