using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Production APK signed with the permanent TrucoPy release keystore.
/// Output: Builds/TrucoPy-{version}.apk. Every update must be signed with the same keystore,
/// so it installs over the existing app.
///
/// The keystore and its passwords are not in git. Put them in:
///   Keystore/trucopy-release.keystore
///   Keystore/keystore.properties   (storePassword=…, keyAlias=…, keyPassword=…)
/// or set TRUCOPY_KEYSTORE_PASS / TRUCOPY_KEY_PASS environment variables.
/// </summary>
public static class TrucoReleaseApkBuild
{
    const string KeystorePath = "Keystore/trucopy-release.keystore";
    const string PropertiesPath = "Keystore/keystore.properties";

    [MenuItem("Truco/Build/Production APK (signed)")]
    public static void Android()
    {
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string keystore = Path.Combine(projectRoot, KeystorePath);
        if (!File.Exists(keystore)) { Fail("Release keystore not found: " + keystore); return; }

        var props = ReadProperties(Path.Combine(projectRoot, PropertiesPath));
        string storePass = Environment.GetEnvironmentVariable("TRUCOPY_KEYSTORE_PASS") ?? Get(props, "storePassword");
        string keyPass = Environment.GetEnvironmentVariable("TRUCOPY_KEY_PASS") ?? Get(props, "keyPassword") ?? storePass;
        string alias = Get(props, "keyAlias") ?? "trucopy";
        if (string.IsNullOrEmpty(storePass)) { Fail("Keystore password missing (keystore.properties or TRUCOPY_KEYSTORE_PASS)."); return; }

        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

        // Signing (passwords stay in memory only; Unity never saves them to ProjectSettings).
        PlayerSettings.Android.useCustomKeystore = true;
        PlayerSettings.Android.keystoreName = KeystorePath;
        PlayerSettings.Android.keystorePass = storePass;
        PlayerSettings.Android.keyaliasName = alias;
        PlayerSettings.Android.keyaliasPass = keyPass;

        // Release build: no development player, no script debugging, no profiler.
        EditorUserBuildSettings.development = false;
        EditorUserBuildSettings.allowDebugging = false;
        EditorUserBuildSettings.connectProfiler = false;
        EditorUserBuildSettings.buildAppBundle = false;

        string directory = Path.Combine(projectRoot, "Builds");
        Directory.CreateDirectory(directory);
        string apk = Path.Combine(directory, "TrucoPy-" + PlayerSettings.bundleVersion + ".apk");

        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = apk,
            target = BuildTarget.Android,
            options = BuildOptions.None
        });

        Debug.Log("[RELEASE APK] " + report.summary.result + "; version=" + PlayerSettings.bundleVersion
            + " (" + PlayerSettings.Android.bundleVersionCode + "); errors=" + report.summary.totalErrors
            + "; size=" + (report.summary.totalSize / (1024f * 1024f)).ToString("0.0") + " MB; path=" + apk);
        if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    static void Fail(string message)
    {
        Debug.LogError("[RELEASE APK] " + message);
        if (Application.isBatchMode) EditorApplication.Exit(1);
    }

    static Dictionary<string, string> ReadProperties(string path)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(path)) return values;
        foreach (string line in File.ReadAllLines(path))
        {
            string trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith("#")) continue;
            int eq = trimmed.IndexOf('=');
            if (eq > 0) values[trimmed.Substring(0, eq).Trim()] = trimmed.Substring(eq + 1).Trim();
        }
        return values;
    }

    static string Get(Dictionary<string, string> values, string key) =>
        values.TryGetValue(key, out string value) && !string.IsNullOrEmpty(value) ? value : null;
}
