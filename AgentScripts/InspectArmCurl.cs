using System.Text;
using UnityEditor;
using UnityEngine;

public static class InspectArmCurl
{
    public static string Main()
    {
        var path = "Assets/Bomio_Exercises/Animations/Anim_Bomio_ArmCurl_WithMachine.fbx";
        var assets = AssetDatabase.LoadAllAssetsAtPath(path);
        GameObject prefab = null;
        AnimationClip clip = null;
        foreach (var a in assets)
        {
            if (a is GameObject g && AssetDatabase.IsMainAsset(g)) prefab = g;
            if (a is AnimationClip c && !c.name.StartsWith("__preview")) clip = c;
        }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        Transform Find(string n)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if (t.name == n || t.name.EndsWith(":" + n)) return t;
            return null;
        }
        var hips = Find("Hips");
        var ls = Find("LeftArm");
        var rs = Find("RightArm");
        var le = Find("LeftForeArm");
        var re = Find("RightForeArm");
        var lh = Find("LeftHand");
        var rh = Find("RightHand");
        var gl = Find("Grip_L");
        var gr = Find("Grip_R");
        var lf = Find("LeftFoot");
        var rf = Find("RightFoot");
        var lToe = Find("LeftToeBase");
        var samples = new System.Collections.Generic.List<Vector3[]>();
        var locals = new System.Collections.Generic.List<Transform>();
        var lpos = new System.Collections.Generic.List<Vector3>();
        var lrot = new System.Collections.Generic.List<Quaternion>();
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) locals.Add(t);
        AnimationMode.StartAnimationMode();
        AnimationMode.SampleAnimationClip(go, clip, 0f);
        var armL = Vector3.Distance(ls.position, le.position) + Vector3.Distance(le.position, lh.position);
        for (var i = 0; i <= 8; i++)
        {
            AnimationMode.SampleAnimationClip(go, clip, clip.length * (i / 8f));
            samples.Add(new[] { ls.position, gl.position, rs.position, gr.position, lf.position, rf.position, lToe.position });
        }
        AnimationMode.SampleAnimationClip(go, clip, 0f);
        foreach (var t in locals) { lpos.Add(t.localPosition); lrot.Add(t.localRotation); }
        AnimationMode.StopAnimationMode();
        for (var i = 0; i < locals.Count; i++)
        {
            locals[i].localPosition = lpos[i];
            locals[i].localRotation = lrot[i];
        }

        float Worst(Vector3 off)
        {
            var w = -999f;
            foreach (var s in samples)
            {
                var dl = Vector3.Distance(s[0] + off, s[1]) - armL;
                var dr = Vector3.Distance(s[2] + off, s[3]) - armL;
                if (dl > w) w = dl;
                if (dr > w) w = dr;
            }
            return w;
        }
        var best = Vector3.zero;
        var bestScore = 999f;
        for (var y = -0.05f; y <= 0.00f; y += 0.01f)
        for (var z = 0.00f; z <= 0.30f; z += 0.01f)
        for (var x = -0.06f; x <= 0.06f; x += 0.01f)
        {
            var o = new Vector3(x, y, z);
            var w = Worst(o);
            if (w > -0.035f) continue; // keep at least 3.5cm of bend
            var score = o.sqrMagnitude + Mathf.Abs(o.y) * 0.25f;
            if (score < bestScore) { bestScore = score; best = o; }
        }
        var sb = new StringBuilder();
        sb.AppendLine("armL " + armL.ToString("F3") + " slackOffset " + (bestScore < 900f ? best.ToString("F3") : "NONE") + " worst " + (bestScore < 900f ? Worst(best).ToString("F3") : "-"));
        var off = bestScore < 900f ? best : new Vector3(0f, -0.10f, 0.11f);
        hips.position += off;
        TrainerIK.Solve(ls, le, lh, gl.position, le.position);
        TrainerIK.Solve(rs, re, rh, gr.position, re.position);
        sb.AppendLine("t0 after wristL " + Vector3.Distance(lh.position, gl.position).ToString("F4")
            + " wristR " + Vector3.Distance(rh.position, gr.position).ToString("F4")
            + " footL " + lf.position.y.ToString("F3") + " footR " + rf.position.y.ToString("F3")
            + " toeL " + lToe.position.y.ToString("F3")
            + " elbowL " + le.position.ToString("F3"));
        Object.DestroyImmediate(go);
        return sb.ToString();
    }
}
