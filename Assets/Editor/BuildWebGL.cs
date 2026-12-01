using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// WebGL 빌드를 메뉴 한 번 또는 명령 한 줄로 만든다.
//
// 에디터:  Tools > Build WebGL
// 명령줄 (Windows, 프로젝트 폴더에서 Unity를 닫은 상태로):
//   "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Unity.exe" -batchmode -quit -projectPath . ^
//       -buildTarget WebGL -executeMethod BuildWebGL.Build -logFile Builds\webgl_build.log
//
// 선택 인자:
//   -buildPath <폴더>   출력 폴더 (기본: Builds/WebGL, .gitignore에 들어 있음)
//   -noOptimize         WebOptimizer 릴리스 설정(Brotli, 코드 크기 최적화 등)을 적용하지 않는다
//   -development        개발 빌드 (프로파일러 연결, 디버그 로그)
//
// 장면은 Build Profiles(EditorBuildSettings)에 켜져 있는 것을 순서대로 쓴다.
// 결과 폴더(index.html, Build/, StreamingAssets/ 등)를 라즈베리파이 ~/miriwabom_webgl 로 복사한다 (Tools/pi/README.md).
public static class BuildWebGL
{
    const string DefaultPath = "Builds/WebGL";

    [MenuItem("Tools/Build WebGL")]
    public static void BuildFromMenu()
    {
        var path = Run(DefaultPath, optimize: true, development: false);
        if (path != null) EditorUtility.RevealInFinder(path);
    }

    // -executeMethod BuildWebGL.Build 로 부른다. 실패하면 종료 코드 1로 끝나서 스크립트·CI가 알 수 있다.
    public static void Build()
    {
        var args = Environment.GetCommandLineArgs();
        string Arg(string name)
        {
            var i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        var path = Arg("-buildPath") ?? DefaultPath;
        var ok = Run(path, optimize: !args.Contains("-noOptimize"), development: args.Contains("-development")) != null;
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }

    static string Run(string outputPath, bool optimize, bool development)
    {
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0)
        {
            Debug.LogError("[BuildWebGL] Build Profiles에 켜진 장면이 없습니다.");
            return null;
        }

        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL &&
            !EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL))
        {
            Debug.LogError("[BuildWebGL] WebGL로 전환하지 못했습니다. Unity Hub에서 Web Build Support 모듈이 설치됐는지 확인하세요.");
            return null;
        }

        if (optimize) WebOptimizer.ApplyWebGLOptimization();

        var fullPath = Path.GetFullPath(outputPath);
        Debug.Log($"[BuildWebGL] 시작: {scenes.Length}개 장면 → {fullPath}\n  " + string.Join("\n  ", scenes));

        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = fullPath,
            target = BuildTarget.WebGL,
            options = development ? BuildOptions.Development : BuildOptions.None,
        });

        var s = report.summary;
        if (s.result != BuildResult.Succeeded)
        {
            Debug.LogError($"[BuildWebGL] 실패: {s.result}, 오류 {s.totalErrors}개. 위 로그를 확인하세요.");
            return null;
        }

        Debug.Log($"[BuildWebGL] 완료: {s.totalSize / (1024f * 1024f):F1} MB, {s.totalTime.TotalMinutes:F1}분, 경고 {s.totalWarnings}개 → {fullPath}");
        return fullPath;
    }
}
