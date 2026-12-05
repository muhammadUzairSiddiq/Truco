using MH.Multiplayer;
using UnityEngine;

/// <summary>
/// Phones must not lock while a player waits for a tournament table: a locked/backgrounded app stays
/// inside its Photon room (the background keep-alive thread) but stops running game logic, so the table
/// never launches for that pair. Keeps the screen on and re-checks the table as soon as the app resumes.
/// </summary>
public sealed class TrucoKeepAwake : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        var go = new GameObject("[TrucoKeepAwake]");
        DontDestroyOnLoad(go);
        go.AddComponent<TrucoKeepAwake>();
    }

    void OnApplicationPause(bool paused)
    {
        if (paused) return;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        if (!MultiplayerController.IsTournamentActive) return;
        TrucoDebugLog.Log(TrucoDebugLog.Category.Photon, "App resumed: re-checking tournament table.");
        _ = MultiplayerController.RefreshAuthoritativeStateAsync();
        MultiplayerController.ValidateRoom();
    }
}
