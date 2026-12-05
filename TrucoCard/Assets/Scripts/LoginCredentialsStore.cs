using UnityEngine;

/// <summary>Remember the login credentials on this device, as requested by the account owner.</summary>
public static class LoginCredentialsStore
{
    // Desktop QA: launching with "-trucoProfile N" keeps a separate remembered account per window,
    // so several local clients (4/8-player tournament tests) do not overwrite each other.
    // Without the argument (all mobile builds) the keys are unchanged.
    static string _profile;
    static string Profile
    {
        get
        {
            if (_profile != null) return _profile;
            _profile = "";
#if UNITY_STANDALONE || UNITY_EDITOR
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-trucoProfile" && !string.IsNullOrWhiteSpace(args[i + 1]))
                    _profile = "_qa" + args[i + 1].Trim();
#endif
            return _profile;
        }
    }
    static string KeyEmail => "truco_auth_saved_email" + Profile;
    static string KeyPassword => "truco_auth_saved_password" + Profile;

    public static void Save(string email, string password)
    {
        if (string.IsNullOrEmpty(email)) return;
        PlayerPrefs.SetString(KeyEmail, email.Trim());
        PlayerPrefs.SetString(KeyPassword, password ?? string.Empty);
        PlayerPrefs.Save();
    }

    public static void Load(out string email, out string password)
    {
        email = PlayerPrefs.GetString(KeyEmail, string.Empty);
        password = PlayerPrefs.GetString(KeyPassword, string.Empty);
    }

    public static bool HasEmailSaved() => !string.IsNullOrEmpty(PlayerPrefs.GetString(KeyEmail, string.Empty));

    public static void Clear()
    {
        PlayerPrefs.DeleteKey(KeyEmail);
        PlayerPrefs.DeleteKey(KeyPassword);
        PlayerPrefs.Save();
    }
}
