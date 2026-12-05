using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>Development APK build for remote/batch use. Output: Builds/Truco-Dev-yyyyMMdd-HHmm.apk</summary>
public static class TrucoDevApkBuild
{
    [MenuItem("Truco/Build/Development APK")]
    public static void Android()
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

        string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../Builds"));
        Directory.CreateDirectory(directory);
        string apk = Path.Combine(directory, "Truco-Dev-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".apk");

        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = apk,
            target = BuildTarget.Android,
            options = BuildOptions.Development
        });

        Debug.Log("[DEV APK] " + report.summary.result + "; errors=" + report.summary.totalErrors + "; path=" + apk);
        if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
