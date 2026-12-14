using System.Collections;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// QA only (development builds started with -qaRecoveryDemo): drives the real password-recovery UI
/// for a recorded test. It presses the same buttons a player presses: ¿OLVIDASTE TU CONTRASEÑA? →
/// email → ENVIAR CÓDIGO → code + new password → CAMBIAR CONTRASEÑA → login with the new password.
/// Inputs (next to the exe): qa-recovery.txt (line 1 email, line 2 new password) and
/// qa-recovery-code.txt (the 6-digit code, written by the tester once the email arrives).
/// Never active in release builds.
/// </summary>
public sealed class TrucoQaRecoveryAutopilot : MonoBehaviour
{
    string _dir;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (!Debug.isDebugBuild || Application.isEditor) return;
        if (!System.Environment.GetCommandLineArgs().Contains("-qaRecoveryDemo")) return;
        var go = new GameObject("[QA Recovery Autopilot]");
        DontDestroyOnLoad(go);
        go.AddComponent<TrucoQaRecoveryAutopilot>()._dir = Path.GetDirectoryName(Application.dataPath) ?? ".";
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void InstallOtpPreview()
    {
        if (!Debug.isDebugBuild || Application.isEditor) return;
        if (!System.Environment.GetCommandLineArgs().Contains("-qaShowOtp")) return;
        var go = new GameObject("[QA OTP Preview]");
        DontDestroyOnLoad(go);
        go.AddComponent<TrucoQaRecoveryAutopilot>().StartCoroutine(ShowOtp());
    }

    static IEnumerator ShowOtp()
    {
        while (SceneManager.GetActiveScene().name != "LoginScreen") yield return null;
        yield return new WaitForSecondsRealtime(4f);
        string dir = Path.GetDirectoryName(Application.dataPath) ?? ".";
        foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
            if ((t.name == "LegalGate" || t.name == "Player Login Panel") && t.gameObject.scene.IsValid()) t.gameObject.SetActive(false);
        foreach (string panel in new[] { "Player Register Panel", "OtpVerificationPanel" })
        {
            Transform found = null;
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
                if (t.name == panel && t.gameObject.scene.IsValid()) found = t;
            if (found == null) continue;
            found.gameObject.SetActive(true);
            yield return new WaitForSecondsRealtime(1.5f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "qa-" + panel.Replace(" ", "") + ".png"));
            yield return new WaitForSecondsRealtime(1.5f);
            found.gameObject.SetActive(false);
        }
    }

    IEnumerator Start()
    {
        if (string.IsNullOrEmpty(_dir)) yield break;
        string input = Path.Combine(_dir, "qa-recovery.txt");
        string codeFile = Path.Combine(_dir, "qa-recovery-code.txt");
        if (File.Exists(codeFile)) File.Delete(codeFile);
        var lines = File.Exists(input) ? File.ReadAllLines(input) : new string[0];
        if (lines.Length < 2) { Debug.LogError("[QA Recovery] qa-recovery.txt missing"); yield break; }
        string email = lines[0].Trim(), newPassword = lines[1].Trim();

        while (SceneManager.GetActiveScene().name != "LoginScreen") yield return null;
        yield return new WaitForSecondsRealtime(4f);
        Log("1. Open ¿OLVIDASTE TU CONTRASEÑA?");
        Press("ForgotPasswordBtn");
        yield return new WaitForSecondsRealtime(2f);

        Log("2. Type the registered email (with a capital first letter, like an Android keyboard)");
        string typed = char.ToUpperInvariant(email[0]) + email.Substring(1);
        yield return TypeInto(Field("ForgotLoginEmailField"), typed);
        yield return new WaitForSecondsRealtime(1f);
        Log("3. Press ENVIAR CÓDIGO");
        Press("SendForgotEmailBtn");
        yield return WaitAndAccept(5f);
        File.WriteAllText(Path.Combine(_dir, "qa-recovery-sent.txt"), System.DateTime.UtcNow.ToString("o"));

        Log("4. Waiting for the 6-digit code from the email…");
        while (!File.Exists(codeFile)) yield return new WaitForSecondsRealtime(.5f);
        yield return new WaitForSecondsRealtime(.5f);
        string code = File.ReadAllText(codeFile).Trim();

        Log("5. Enter the code and the new password");
        yield return TypeInto(Field("RecoveryCodeField"), code);
        yield return TypeInto(Field("RecoveryNewPasswordField"), newPassword);
        yield return TypeInto(Field("RecoveryConfirmPasswordField"), newPassword);
        yield return new WaitForSecondsRealtime(1f);
        Log("6. Press CAMBIAR CONTRASEÑA");
        Press("RecoveryChangePasswordBtn");
        yield return WaitAndAccept(5f);

        Log("7. Log in with the new password");
        var login = GameObject.Find("Player Login Panel");
        var passwordField = login != null ? login.GetComponentsInChildren<TMP_InputField>(true).FirstOrDefault(f => f.name == "Password Field") : null;
        yield return TypeInto(passwordField, newPassword);
        yield return new WaitForSecondsRealtime(1f);
        var loginButton = login != null ? login.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "Login") : null;
        if (loginButton != null) loginButton.onClick.Invoke();
        float deadline = Time.realtimeSinceStartup + 30f;
        while (SceneManager.GetActiveScene().name == "LoginScreen" && Time.realtimeSinceStartup < deadline) yield return null;
        Log("8. Result: scene=" + SceneManager.GetActiveScene().name);
        File.WriteAllText(Path.Combine(_dir, "qa-recovery-result.txt"), SceneManager.GetActiveScene().name);
    }

    static void Log(string message) => Debug.Log("[QA Recovery] " + message);

    static Button FindButton(string name) =>
        Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(b => b.name == name);

    static void Press(string name)
    {
        var button = FindButton(name);
        if (button == null) { Debug.LogError("[QA Recovery] Button not found: " + name); return; }
        button.onClick.Invoke();
    }

    static TMP_InputField Field(string name) =>
        Object.FindObjectsByType<TMP_InputField>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(f => f.name == name);

    static IEnumerator TypeInto(TMP_InputField field, string text)
    {
        if (field == null) { Debug.LogError("[QA Recovery] Field not found"); yield break; }
        field.Select(); field.ActivateInputField();
        field.text = string.Empty;
        foreach (char c in text) { field.text += c; yield return new WaitForSecondsRealtime(.07f); }
        field.DeactivateInputField();
    }

    /// <summary>Waits for the notification popup, leaves it on screen so it can be read, then presses ACEPTAR.</summary>
    static IEnumerator WaitAndAccept(float readSeconds)
    {
        float deadline = Time.realtimeSinceStartup + 30f;
        Button accept = null;
        while (accept == null && Time.realtimeSinceStartup < deadline)
        {
            accept = Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .FirstOrDefault(b => b.GetComponentsInChildren<TMP_Text>(true).Any(t => t.text.Trim().ToUpperInvariant() == "ACEPTAR"));
            yield return new WaitForSecondsRealtime(.25f);
        }
        yield return new WaitForSecondsRealtime(readSeconds);
        if (accept != null) accept.onClick.Invoke(); else AppManager.Instance?.HideNotification();
        yield return new WaitForSecondsRealtime(1f);
    }
}
