using System;
using UnityEngine;

/// <summary>
/// Production runtime settings for Android (Milestone 4D performance/stability):
/// - fixed 60 FPS cap (Android defaults to 30), vSync off so the cap is respected;
/// - on the OS low-memory warning, unload unused assets and collect garbage instead of being killed;
/// - unhandled C# exceptions are logged once per message and never crash the player.
/// </summary>
public sealed class TrucoRuntimeStability : MonoBehaviour
{
    public const int TargetFps = 60;
    static TrucoRuntimeStability _instance;
    static string _lastException;
    float _lastCleanup = -999f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        if (_instance != null) return;
        Apply();
        var go = new GameObject("[TrucoRuntimeStability]");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<TrucoRuntimeStability>();
        Application.lowMemory += _instance.OnLowMemory;
        Application.logMessageReceived += OnLog;
    }

    static void Apply()
    {
        // Device-only: the Editor keeps its own frame pacing (play-mode tests depend on it).
        if (Application.isEditor) return;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = TargetFps;
        // A 2D card game needs no shadows or MSAA; keep GPU and battery load minimal.
        QualitySettings.shadows = ShadowQuality.Disable;
        QualitySettings.antiAliasing = 0;
    }

    void OnApplicationFocus(bool focused)
    {
        // Some Android launchers reset the frame rate after returning from background.
        if (focused) Apply();
    }

    void OnLowMemory()
    {
        if (Time.realtimeSinceStartup - _lastCleanup < 10f) return;
        _lastCleanup = Time.realtimeSinceStartup;
        Debug.LogWarning("[Stability] Low memory warning: unloading unused assets.");
        Resources.UnloadUnusedAssets();
        GC.Collect();
    }

    static void OnLog(string condition, string stackTrace, LogType type)
    {
        if (type != LogType.Exception || condition == _lastException) return;
        _lastException = condition;
        TrucoDebugLog.Warn(TrucoDebugLog.Category.Api, "[Stability] Unhandled exception caught: " + condition);
    }

    void OnDestroy()
    {
        if (_instance != this) return;
        Application.lowMemory -= OnLowMemory;
        Application.logMessageReceived -= OnLog;
        _instance = null;
    }
}
