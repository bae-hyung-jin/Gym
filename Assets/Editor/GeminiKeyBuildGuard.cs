using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// 빌드에 Gemini API 키가 들어가지 않게 막는다.
// Assets/Resources, Assets/StreamingAssets에 키 파일이 있거나 GeminiClient의 Fallback Api Key 칸에 값이 있으면 빌드를 멈춘다.
// 빌드는 키 없이 중계 서버(Tools/server/nginx-gemini-relay.conf)로 Gemini를 부른다.
class GeminiKeyBuildGuard : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        foreach (var dir in new[] { "Assets/Resources", "Assets/StreamingAssets" })
        {
            if (!Directory.Exists(dir)) continue;
            foreach (var f in Directory.GetFiles(dir, "gemini_key*"))
            {
                if (f.EndsWith(".meta")) continue;
                throw new BuildFailedException(
                    $"[GeminiKeyBuildGuard] {f}가 빌드에 들어갑니다. 키는 {GeminiClient.EditorKeyPath}로 옮기세요.");
            }
        }

        foreach (var guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (!File.Exists(path)) continue;
            foreach (var line in File.ReadLines(path))
            {
                var t = line.Trim();
                if (t.StartsWith("fallbackApiKey:") && t.Length > "fallbackApiKey:".Length)
                    throw new BuildFailedException(
                        $"[GeminiKeyBuildGuard] {path}의 GeminiClient Fallback Api Key 칸에 키가 저장돼 있습니다. 비우고 씬을 저장하세요.");
            }
        }

        Debug.Log("[GeminiKeyBuildGuard] 빌드에 Gemini 키가 없습니다. Gemini는 중계 서버로 호출합니다.");
    }
}
