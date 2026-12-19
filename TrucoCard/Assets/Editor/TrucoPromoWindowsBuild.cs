using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Clean (non-development, no watermark) Windows client used only to record promo / marketing footage.
/// Launched with "-trucoProfile N" like the QA client so it reuses the remembered tester logins.
/// </summary>
public static class TrucoPromoWindowsBuild
{
    public const string OutputDir = @"D:\TrucoQA\Promo";

    [MenuItem("Truco/QA/Build Windows Promo Client (clean)")]
    public static void Build()
    {
        var previousTarget = EditorUserBuildSettings.activeBuildTarget;
        var previousGroup = BuildPipeline.GetBuildTargetGroup(previousTarget);
        Directory.CreateDirectory(OutputDir);
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = Path.Combine(OutputDir, "Truco.exe"),
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None,
        });
        File.WriteAllText(Path.Combine(OutputDir, "build-result.txt"),
            report.summary.result + " errors=" + report.summary.totalErrors + " time=" + report.summary.totalTime);
        Debug.Log("[TrucoPromo] Windows promo client build: " + report.summary.result);
        if (EditorUserBuildSettings.activeBuildTarget != previousTarget)
            EditorUserBuildSettings.SwitchActiveBuildTarget(previousGroup, previousTarget);
    }
}
