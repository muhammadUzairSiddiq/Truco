using UnityEngine;

/// <summary>
/// 1v1 house commission, configured by SuperAdmin on the server (5 %, 8 % or 10 %).
/// The client only uses it to preview the prize BEFORE a room exists. Once a room is created,
/// the room's own server <c>prize</c> is the authority (existing rooms keep their original prize).
/// Source: optional <c>oneVsOneCommissionPercent</c> in the public <c>/api/client/config</c> payload.
/// </summary>
public static class TrucoOneVsOneCommission
{
    public const int DefaultPercent = 10;
    public static readonly int[] AllowedPercents = { 5, 8, 10 };
    const string PrefsKey = "TrucoOneVsOneCommissionPercent";

    static int _percent = -1;

    public static int Percent
    {
        get
        {
            if (_percent < 0) _percent = Sanitize(PlayerPrefs.GetInt(PrefsKey, DefaultPercent));
            return _percent;
        }
    }

    public static event System.Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _percent = -1; Changed = null; }

    public static bool IsAllowed(int percent) => System.Array.IndexOf(AllowedPercents, percent) >= 0;

    public static int Sanitize(int percent) => IsAllowed(percent) ? percent : DefaultPercent;

    /// <summary>Apply the value sent by the server. 0 / missing = field not deployed yet → keep current value.</summary>
    public static void ApplyFromServer(int percent)
    {
        if (percent <= 0) return;
        if (!IsAllowed(percent))
        {
            TrucoDebugLog.Warn(TrucoDebugLog.Category.Api, "Ignoring unsupported 1v1 commission " + percent + "%");
            return;
        }
        if (percent == Percent) return;
        _percent = percent;
        PlayerPrefs.SetInt(PrefsKey, percent);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    /// <summary>Pot (entry × 2) minus commission, rounded down — same formula the server uses.</summary>
    public static int ComputePrize(int entryStake, int percent)
    {
        if (entryStake <= 0) return 0;
        return entryStake * 2 * (100 - Sanitize(percent)) / 100;
    }
}
