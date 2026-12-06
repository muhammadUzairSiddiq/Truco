using System;
using System.IO;
using Photon.Pun;
using UnityEngine;

/// <summary>
/// QA only (development builds): simulates a phone losing its connection to the game server.
/// While "qa-drop-&lt;profile&gt;.flag" exists next to the exe, every Photon packet is dropped (the room
/// times this player out and reconnection fails); deleting the file restores the connection.
/// Never active in release builds.
/// </summary>
public sealed class TrucoQaNetworkDrop : MonoBehaviour
{
    string _flag;
    bool _dropping;
    float _nextCheck;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (!Debug.isDebugBuild || Application.isEditor) return;
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-trucoProfile");
        string profile = i >= 0 && i + 1 < args.Length ? args[i + 1] : "0";
        var go = new GameObject("[TrucoQaNetworkDrop]");
        DontDestroyOnLoad(go);
        go.AddComponent<TrucoQaNetworkDrop>()._flag =
            Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "qa-drop-" + profile + ".flag");
    }

    void Update()
    {
        if (Time.unscaledTime < _nextCheck) return;
        _nextCheck = Time.unscaledTime + 1f;
        bool drop = File.Exists(_flag);
        if (drop == _dropping || PhotonNetwork.NetworkingClient == null) return;
        _dropping = drop;
        PhotonNetwork.NetworkingClient.SimulateConnectionLoss(drop);
        Debug.Log("[TrucoQA] Simulated network loss " + (drop ? "ON" : "OFF"));
    }
}
