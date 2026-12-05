using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Builds a Windows desktop client for local multi-player tournament QA (4 or 8 windows on one PC).
/// Each window is launched with "-trucoProfile N" so it remembers its own account.
/// Restores the previously active build target (Android) afterwards.
/// </summary>
public static class TrucoQaWindowsBuild
{
    public const string OutputDir = @"D:\TrucoQA\Win2";
    public const string ExePath = OutputDir + @"\Truco.exe";

    public const string ReleaseVersion = "1.1.9";

    /// <summary>Client APK for the next 4-player test, then the Windows QA client. Result in Builds/nightly-result.txt.</summary>
    [MenuItem("Truco/QA/Build Release APK")]
    public static void BuildAll()
    {
        string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../Builds"));
        Directory.CreateDirectory(directory);
        string resultFile = Path.Combine(directory, "nightly-result.txt");
        File.WriteAllText(resultFile, "started " + System.DateTime.Now + "\n");
        try
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            PlayerSettings.bundleVersion = ReleaseVersion;
            PlayerSettings.Android.bundleVersionCode = Mathf.Max(PlayerSettings.Android.bundleVersionCode, 119);
            AssetDatabase.SaveAssets();
            string apk = Path.Combine(directory, "Truco-" + ReleaseVersion + ".apk");
            var android = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = apk,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            });
            File.AppendAllText(resultFile, "apk " + android.summary.result + " errors=" + android.summary.totalErrors
                + " size=" + android.summary.totalSize + " path=" + apk + "\n");
        }
        catch (System.Exception exception)
        {
            File.AppendAllText(resultFile, "exception " + exception + "\n");
        }
        finally
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            File.AppendAllText(resultFile, "finished " + System.DateTime.Now + "\n");
        }
    }

    [MenuItem("Truco/QA/Build Windows QA Client")]
    public static void Build()
    {
        var previousTarget = EditorUserBuildSettings.activeBuildTarget;
        var previousGroup = BuildPipeline.GetBuildTargetGroup(previousTarget);
        Directory.CreateDirectory(OutputDir);
        var options = new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = ExePath,
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.Development,
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        File.WriteAllText(Path.Combine(OutputDir, "build-result.txt"),
            report.summary.result + " errors=" + report.summary.totalErrors + " time=" + report.summary.totalTime);
        Debug.Log("[TrucoQA] Windows QA client build: " + report.summary.result + " -> " + ExePath);
        if (EditorUserBuildSettings.activeBuildTarget != previousTarget)
            EditorUserBuildSettings.SwitchActiveBuildTarget(previousGroup, previousTarget);
    }
}
