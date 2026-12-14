using PlayFab;
using PlayFab.ClientModels;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PlayFabLogin : MonoBehaviour
{
    [SerializeField] private TMP_InputField loginEmailField;
    [SerializeField] private TMP_InputField loginPasswordField;
    [SerializeField] private TMP_InputField forgotLoginEmailField;
    [SerializeField] private TMP_InputField registerEmailField;
    [SerializeField] private TMP_InputField registerPasswordField;
    [SerializeField] private TMP_InputField registerUsernameField;
    [SerializeField] private Button sendForgotEmailBtn;
    [SerializeField] private GameObject registerPanel;
    [SerializeField] private GameObject loginPanel;
    [SerializeField] private GameObject forgotPasswordPanel;
    [SerializeField] private OtpVerificationPanel otpVerificationPanel;

    void Start()
    {
        //LoginWithCustomID();

        AppManager.Instance.HideLoadingUI();
        TrucoLocalization.EnsureSpanishDefaultUnlessUserPicked();
        TrucoLoginScreenUiPolish.Apply();
        ApplySavedCredentialsToLoginFields();
        AttachPasswordRecovery();
        _legalGate = TrucoLegalGate.AttachToLogin(this);
    }

    TrucoLegalGate _legalGate;
    TrucoPasswordRecoveryFlow _recoveryFlow;

    void AttachPasswordRecovery()
    {
        TrucoPasswordRecoveryFlow.ConfigureEmailField(loginEmailField);
        TrucoPasswordRecoveryFlow.ConfigureEmailField(registerEmailField);
        // The scene button had no onClick binding, so the request was never sent (client: "no email arrives").
        if (sendForgotEmailBtn != null)
        {
            sendForgotEmailBtn.onClick.RemoveListener(ForgotPassword);
            sendForgotEmailBtn.onClick.AddListener(ForgotPassword);
        }
        _recoveryFlow = TrucoPasswordRecoveryFlow.Attach(forgotPasswordPanel, forgotLoginEmailField, sendForgotEmailBtn,
            email =>
            {
                // The server logs out old sessions after a reset: send the player back to login.
                LoginCredentialsStore.Save(email, string.Empty);
                if (forgotLoginEmailField != null) forgotLoginEmailField.text = string.Empty;
                if (loginEmailField != null) loginEmailField.text = email;
                if (loginPasswordField != null) loginPasswordField.text = string.Empty;
                if (registerPanel != null) registerPanel.SetActive(false);
                if (loginPanel != null) loginPanel.SetActive(true);
            });
    }

    void ApplySavedCredentialsToLoginFields()
    {
        LoginCredentialsStore.Load(out var email, out var password);
        if (loginEmailField != null && !string.IsNullOrEmpty(email))
            loginEmailField.text = email;
        if (loginPasswordField != null)
            loginPasswordField.text = password;
    }

    public void Login()
    {
        if (!ValidEmailPassword(loginEmailField.text, loginPasswordField.text))
        {
            AppManager.Instance.DisplayNotification("Correo o contraseña inválidos.");

            return;
        }

        LoginRequest loginRequestData = new LoginRequest
        {
            email = loginEmailField.text.Trim(),
            password = loginPasswordField.text.Trim()
        };

        AppManager.Instance.DisplayLoadingUI("Iniciando sesión…");
     
        ApiController.Init(loginRequestData, () =>
        {
            User user = ApiController.GetSessionUser?.Data;
            if (user == null)
            {
                AppManager.Instance.DisplayNotification(
                    "Error al iniciar sesión: no se pudo cargar el perfil del usuario.");
                return;
            }

            if (user.emailVerified)
            {
                OnLoginSuccess();
            }
            else
            {
                AppManager.Instance.DisplayNotification("Verificá tu correo. Revisá tu bandeja de entrada.");

                otpVerificationPanel.gameObject.SetActive(true);
                otpVerificationPanel.SetRequestData(loginRequestData);
            }
        },
        (ERR) =>
        {
           AppManager.Instance.DisplayNotification("Error al iniciar sesión: " + ERR);
        });
    }

    /// <summary>Wired to SendForgotEmailBtn ("ENVIAR CÓDIGO"): asks the server for a 6-digit recovery code.</summary>
    public void ForgotPassword()
    {
        if (_recoveryFlow == null) AttachPasswordRecovery();
        _recoveryFlow?.RequestCode();
    }

    private bool ValidEmailPassword(string email, string password)
    {
        // Accept any valid domain (.com, .com.py, .net …), not only ".com".
        if (string.IsNullOrEmpty(password) || !TrucoPasswordRecoveryFlow.LooksLikeEmail((email ?? "").Trim()))
        {
            Debug.LogWarning("Email and password fields cannot be empty.");
            return false;
        }
        return true;
    }

    public async void Register()
    {
        if (!TrucoLegalGate.Accepted && _legalGate != null) { _legalGate.RequireAccepted(Register); return; }
        if (!ValidEmailPassword(registerEmailField.text, registerPasswordField.text))
        {
            AppManager.Instance.DisplayNotification("Correo o contraseña inválidos.");
            return;
        }
        if (!TrucoPasswordRecoveryFlow.IsStrongPassword(registerPasswordField.text.Trim()))
        {
            AppManager.Instance.DisplayNotification(TrucoPasswordRecoveryFlow.ErrorText("WEAK_PASSWORD"));
            return;
        }
        if (registerUsernameField.text.Trim().Length < 5)
        {
            AppManager.Instance.DisplayNotification("El nombre de usuario debe tener al menos 5 caracteres.");

            return;
        }

        RegisterRequest registerRequest = new RegisterRequest
        {
            email = registerEmailField.text.Trim(),
            name = registerUsernameField.text.Trim(),
            password = registerPasswordField.text.Trim(),
        };


        AppManager.Instance.DisplayLoadingUI("Validando datos…");


        await ApiController.RegisterAsync(registerRequest,
            () =>
            {
                LoginCredentialsStore.Save(registerRequest.email, registerRequest.password);
                OnRegisterSuccess();

                otpVerificationPanel.gameObject.SetActive(true);
                otpVerificationPanel.SetRequestData(new LoginRequest { email= registerRequest.email, password = registerRequest.password});
            },
            (ERR) =>
            {
                AppManager.Instance.DisplayNotification(ERR);
            });
    }
    
    void OnRegisterSuccess()
    {
        AppManager.Instance.DisplayNotification("Registro exitoso. Verificá tu correo electrónico.");



        //SetDisplayName(registerUsernameField.text);
        //PlayfabDataManager.Instance.SetInitialData();
        registerEmailField.text = string.Empty;
        registerPasswordField.text = string.Empty;
        registerUsernameField.text = string.Empty;
        registerPanel.SetActive(false);
        ApplySavedCredentialsToLoginFields();
        //loginPanel.SetActive(true);
    }
    
    void OnLoginSuccess()
    {
        if (loginEmailField != null && loginPasswordField != null)
            LoginCredentialsStore.Save(loginEmailField.text.Trim(), loginPasswordField.text);
        PostLoginSceneRouter.LoadSceneForCredentials(loginEmailField.text, loginPasswordField.text);
    }

    public void GetUserData()
    {
        //PlayfabDataManager.Instance.CheckIfAdmin(DataHandler.Instance.IngameData.playFabID, isAdmin =>
        //{
        //    if (isAdmin)
        //    {
        //        Debug.Log("User is admin");
        //        // Show admin dashboard
        //        SceneManager.LoadScene("AdminScene");
        //    }
        //    else
        //    {
        //        Debug.Log("User is not admin");
        //        // Show player dashboard
        //    }
        //});
    }
    
    void OnError(PlayFabError error)
    {
        Debug.LogError(error.GenerateErrorReport());
    }
    
    public void SetDisplayName(string displayName)
    {
        var request = new UpdateUserTitleDisplayNameRequest
        {
            DisplayName = displayName
        };

        PlayFabClientAPI.UpdateUserTitleDisplayName(request, result =>
            {
                Debug.Log("Display name updated to: " + result.DisplayName);
            },
            error =>
            {
                Debug.LogError("Failed to update display name: " + error.GenerateErrorReport());
            });
    }
    
}
