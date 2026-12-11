using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// In-game password recovery (Milestone 4A). The server emails a 6-digit code, not a link:
/// step 1 = email + "ENVIAR CÓDIGO"; step 2 = code + new password + confirm + "REENVIAR CÓDIGO".
/// Lives on the scene's ForgotPasswordPanel and reuses its email field / buttons for styling.
/// </summary>
public class TrucoPasswordRecoveryFlow : MonoBehaviour
{
    const float ResendCooldownSeconds = 60f;

    TMP_InputField _emailField;
    Button _sendButton;
    Transform _closeButton;
    Action<string> _onPasswordChanged;

    TextMeshProUGUI _info;
    TMP_InputField _codeField, _passwordField, _confirmField;
    Button _changeButton, _resendButton;
    TextMeshProUGUI _resendCaption;

    string _email;
    float _lastSentAt = -999f;
    bool _busy;

    static string L(string es, string en) => TrucoLocalization.IsEnglish ? en : es;

    public static TrucoPasswordRecoveryFlow Attach(GameObject panel, TMP_InputField emailField, Button sendButton,
        Action<string> onPasswordChanged)
    {
        if (panel == null) return null;
        var flow = panel.GetComponent<TrucoPasswordRecoveryFlow>() ?? panel.AddComponent<TrucoPasswordRecoveryFlow>();
        flow._emailField = emailField;
        flow._sendButton = sendButton;
        flow._closeButton = panel.transform.Find("Close");
        flow._onPasswordChanged = onPasswordChanged;
        if (emailField != null) ConfigureEmailField(emailField);
        return flow;
    }

    /// <summary>Email keyboard on Android: no auto-capital first letter, no autocorrect.</summary>
    public static void ConfigureEmailField(TMP_InputField field)
    {
        if (field == null) return;
        field.contentType = TMP_InputField.ContentType.EmailAddress;
        field.keyboardType = TouchScreenKeyboardType.EmailAddress;
        field.characterLimit = 120;
        field.ForceLabelUpdate();
    }

    void OnEnable() => ShowEmailStep();

    void Update()
    {
        if (_resendButton == null || !_resendButton.gameObject.activeSelf) return;
        float left = ResendCooldownSeconds - (Time.realtimeSinceStartup - _lastSentAt);
        bool ready = left <= 0f && !_busy;
        _resendButton.interactable = ready;
        if (_resendCaption != null)
            _resendCaption.text = ready ? L("REENVIAR CÓDIGO", "RESEND CODE")
                : L("REENVIAR CÓDIGO (", "RESEND CODE (") + Mathf.CeilToInt(left) + "s)";
    }

    // ───────────────────────── Step 1: request the code ─────────────────────────

    public void ShowEmailStep()
    {
        SetStepTwoVisible(false);
        if (_emailField != null) _emailField.gameObject.SetActive(true);
        if (_sendButton != null) { _sendButton.gameObject.SetActive(true); _sendButton.interactable = true; }
        Place(_closeButton, .12f, .13f, .88f, .20f);
        _busy = false;
    }

    public async void RequestCode()
    {
        if (_busy) return;
        string email = ApiController.NormalizeEmail(_emailField != null ? _emailField.text : "");
        if (!LooksLikeEmail(email))
        {
            AppManager.Instance.DisplayNotification(L("Ingresá un correo válido.", "Enter a valid email."));
            return;
        }

        _busy = true;
        if (_sendButton != null) _sendButton.interactable = false;
        AppManager.Instance.DisplayLoadingUI(L("Enviando código…", "Sending code…"));

        await ApiController.ForgotPassword(email, () =>
        {
            _busy = false;
            _email = email;
            _lastSentAt = Time.realtimeSinceStartup;
            ShowCodeStep();
            AppManager.Instance.DisplayNotification(L(
                "Si el correo está registrado, te enviamos un código de 6 dígitos. Revisá también la carpeta de spam. Vence en 15 minutos.",
                "If the email is registered, we sent you a 6-digit code. Also check your spam folder. It expires in 15 minutes."));
        }, code =>
        {
            _busy = false;
            if (_sendButton != null) _sendButton.interactable = true;
            AppManager.Instance.DisplayNotification(ErrorText(code));
        });
    }

    // ───────────────────────── Step 2: code + new password ─────────────────────────

    void ShowCodeStep()
    {
        EnsureStepTwoUi();
        if (_emailField != null) _emailField.gameObject.SetActive(false);
        if (_sendButton != null) _sendButton.gameObject.SetActive(false);
        SetStepTwoVisible(true);
        _codeField.text = _passwordField.text = _confirmField.text = string.Empty;
        _info.text = L("Ingresá el código que enviamos a ", "Enter the code we sent to ") + _email;
        _changeButton.interactable = true;
        Place(_closeButton, .12f, .105f, .88f, .165f);
    }

    async void SubmitNewPassword()
    {
        if (_busy) return;
        string code = _codeField.text.Trim();
        string password = _passwordField.text;
        string confirm = _confirmField.text;

        if (code.Length != 6 || !IsDigits(code)) { AppManager.Instance.DisplayNotification(L("El código tiene 6 números.", "The code has 6 digits.")); return; }
        if (!IsStrongPassword(password)) { AppManager.Instance.DisplayNotification(ErrorText("WEAK_PASSWORD")); return; }
        if (password != confirm) { AppManager.Instance.DisplayNotification(ErrorText("PASSWORD_MISMATCH")); return; }

        _busy = true;
        _changeButton.interactable = false;
        AppManager.Instance.DisplayLoadingUI(L("Cambiando contraseña…", "Changing password…"));

        await ApiController.ResetPassword(_email, code, password, confirm, () =>
        {
            _busy = false;
            string email = _email;
            gameObject.SetActive(false);
            _onPasswordChanged?.Invoke(email);
            AppManager.Instance.DisplayNotification(L(
                "Contraseña actualizada. Iniciá sesión con tu nueva contraseña.",
                "Password updated. Log in with your new password."));
        }, error =>
        {
            _busy = false;
            _changeButton.interactable = true;
            AppManager.Instance.DisplayNotification(ErrorText(error));
        });
    }

    async void ResendCode()
    {
        if (_busy || string.IsNullOrEmpty(_email)) return;
        _busy = true;
        AppManager.Instance.DisplayLoadingUI(L("Reenviando código…", "Resending code…"));
        await ApiController.ResendPasswordReset(_email, () =>
        {
            _busy = false;
            _lastSentAt = Time.realtimeSinceStartup;
            AppManager.Instance.DisplayNotification(L("Te enviamos un código nuevo.", "We sent you a new code."));
        }, code =>
        {
            _busy = false;
            AppManager.Instance.DisplayNotification(ErrorText(code));
        });
    }

    // ───────────────────────── UI building ─────────────────────────

    void EnsureStepTwoUi()
    {
        if (_codeField != null) return;
        var panel = transform;

        _info = TrucoClubUI.Text(panel, "", 28, TrucoMenuTheme.Ink, new Vector2(.10f, .58f), new Vector2(.90f, .635f),
            false, TextAlignmentOptions.Center);
        _info.name = "RecoveryInfo";
        _info.fontSizeMin = 18;

        _codeField = CloneField("RecoveryCodeField", L("Código de 6 dígitos", "6-digit code"), .505f, .57f);
        _codeField.contentType = TMP_InputField.ContentType.IntegerNumber;
        _codeField.keyboardType = TouchScreenKeyboardType.NumberPad;
        _codeField.characterLimit = 6;

        _passwordField = CloneField("RecoveryNewPasswordField", L("Nueva contraseña", "New password"), .425f, .49f);
        _passwordField.contentType = TMP_InputField.ContentType.Password;
        _passwordField.characterLimit = 64;

        _confirmField = CloneField("RecoveryConfirmPasswordField", L("Repetí la contraseña", "Repeat the password"), .345f, .41f);
        _confirmField.contentType = TMP_InputField.ContentType.Password;
        _confirmField.characterLimit = 64;

        _changeButton = TrucoClubUI.Button(panel, L("CAMBIAR CONTRASEÑA", "CHANGE PASSWORD"), SubmitNewPassword,
            new Vector2(.12f, .26f), new Vector2(.88f, .33f));
        _changeButton.name = "RecoveryChangePasswordBtn";

        _resendButton = TrucoClubUI.Button(panel, L("REENVIAR CÓDIGO", "RESEND CODE"), ResendCode,
            new Vector2(.12f, .185f), new Vector2(.88f, .245f), true);
        _resendButton.name = "RecoveryResendBtn";
        _resendCaption = _resendButton.GetComponentInChildren<TextMeshProUGUI>(true);
    }

    TMP_InputField CloneField(string name, string placeholder, float y0, float y1)
    {
        TMP_InputField field;
        if (_emailField != null)
        {
            field = Instantiate(_emailField, transform);
            field.onEndEdit.RemoveAllListeners();
            field.onValueChanged.RemoveAllListeners();
            field.onSubmit.RemoveAllListeners();
            field.keyboardType = TouchScreenKeyboardType.Default;
        }
        else field = TrucoClubUI.Input(transform, placeholder, Vector2.zero, Vector2.one);
        field.name = name;
        field.text = string.Empty;
        if (field.placeholder is TMP_Text hint) hint.text = placeholder;
        Place(field.transform, .12f, y0, .88f, y1);
        field.gameObject.SetActive(true);
        return field;
    }

    void SetStepTwoVisible(bool visible)
    {
        if (_codeField == null) return;
        _info.gameObject.SetActive(visible);
        _codeField.gameObject.SetActive(visible);
        _passwordField.gameObject.SetActive(visible);
        _confirmField.gameObject.SetActive(visible);
        _changeButton.gameObject.SetActive(visible);
        _resendButton.gameObject.SetActive(visible);
    }

    static void Place(Transform value, float x0, float y0, float x1, float y1)
    {
        if (value is not RectTransform rt) return;
        rt.anchorMin = new Vector2(x0, y0); rt.anchorMax = new Vector2(x1, y1);
        rt.offsetMin = rt.offsetMax = Vector2.zero; rt.localScale = Vector3.one;
    }

    // ───────────────────────── Validation / messages ─────────────────────────

    public static bool LooksLikeEmail(string email)
    {
        if (string.IsNullOrEmpty(email) || email.Contains(" ")) return false;
        int at = email.IndexOf('@');
        if (at <= 0 || at != email.LastIndexOf('@')) return false;
        int dot = email.LastIndexOf('.');
        return dot > at + 1 && dot < email.Length - 1;
    }

    /// <summary>Same rule as the server: at least 8 characters with an upper-case letter, a lower-case letter and a number.</summary>
    public static bool IsStrongPassword(string value)
    {
        if (string.IsNullOrEmpty(value) || value.Length < 8) return false;
        bool upper = false, lower = false, digit = false;
        foreach (char c in value) { upper |= char.IsUpper(c); lower |= char.IsLower(c); digit |= char.IsDigit(c); }
        return upper && lower && digit;
    }

    static bool IsDigits(string value) { foreach (char c in value) if (c < '0' || c > '9') return false; return true; }

    public static string ErrorText(string code)
    {
        switch (code)
        {
            case "INVALID_CODE": return L("El código no es correcto. Revisá el correo e intentá de nuevo.", "The code is not correct. Check the email and try again.");
            case "CODE_EXPIRED": return L("El código venció. Tocá REENVIAR CÓDIGO para recibir uno nuevo.", "The code expired. Tap RESEND CODE to get a new one.");
            case "WEAK_PASSWORD": return L("La contraseña debe tener al menos 8 caracteres, con una mayúscula, una minúscula y un número.", "The password needs at least 8 characters, with an upper-case letter, a lower-case letter and a number.");
            case "PASSWORD_MISMATCH": return L("Las contraseñas no coinciden.", "The passwords do not match.");
            case "RATE_LIMITED": return L("Demasiados intentos. Esperá un minuto y volvé a intentar.", "Too many attempts. Wait a minute and try again.");
            default: return L("No se pudo conectar con el servidor. Revisá tu conexión e intentá de nuevo.", "Could not reach the server. Check your connection and try again.");
        }
    }
}
