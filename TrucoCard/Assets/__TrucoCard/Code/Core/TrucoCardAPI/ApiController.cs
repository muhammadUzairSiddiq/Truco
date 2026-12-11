using MH.Multiplayer;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

public static class ApiController
{
    #region Setters/Private Variables


    #endregion

    #region Getters/Public Variables

    public static SessionTournament GetActiveTournaments { private set; get; }
    public static SessionUser GetSessionUser { private set; get; }
    static bool _showingExpiredSession;

    public static void ShowExpiredSession()
    {
        if (_showingExpiredSession) return;
        _showingExpiredSession = true;
        TrucoConfirmDialog.Show("SESIÓN VENCIDA",
            "Tu sesión venció o no es válida. Iniciá sesión de nuevo. La inscripción guardada se recuperará sin volver a cobrar la entrada.",
            "VOLVER", "INICIAR SESIÓN", () =>
            {
                _showingExpiredSession = false;
                ClearClientSessionState();
                TrucoSceneTransition.Go("LoginScreen");
            }, () => _showingExpiredSession = false);
    }

    #endregion

    #region Initialization

    public static async void Init(LoginRequest loginRequest, Action onCompleteAction = null, Action<string> onErrorAction = null)
    {
        Debug.Log("[ApiController] - Initializing Api");

        try
        {
            bool loggedIn = await LoginAsync(loginRequest, null, onErrorAction);
            if (!loggedIn) return;

            // A 200 from /auth/login is not enough to enter the application.  The
            // rest of the client expects a live SessionUser, so never invoke the
            // success callback when /auth/me failed or returned an invalid shape.
            bool profileLoaded = await GetCurrentUserProfile();
            if (!profileLoaded || GetSessionUser?.Data == null)
            {
                const string message = "No se pudo cargar el perfil del usuario. Intentá iniciar sesión de nuevo.";
                Debug.LogError("[ApiController] - Login succeeded but profile initialization failed.");
                ClearClientSessionState();
                onErrorAction?.Invoke(message);
                return;
            }

            onCompleteAction?.Invoke();
        }
        catch (Exception ex)
        {
            Debug.LogError("[ApiController] - Initialization Failed: " + ex.GetType().Name);

            onErrorAction?.Invoke(ex.Message);
        }
    }

    #endregion

    #region Auth & User Profile

    public static async Task<bool> LoginAsync(LoginRequest loginRequestData, Action onCompleteAction = null, Action<string> onErrorAction = null)
    {
        try
        {
            // Do not let credentials from a previous attempt authenticate /auth/me.
            HttpApiClient.ClearAuthSession();
            string json = JsonUtility.ToJson(loginRequestData);

            string resp = await HttpApiClient.PostAsync(ApiConfig.Login, json);

            if (!HttpApiClient.AcceptAuthenticationResponse(resp))
                throw new Exception("El servidor no devolvió un token de sesión válido.");
            Debug.Log("[ApiController] - Token saved from Login Response.");

            onCompleteAction?.Invoke();
            return true;
        }
        catch (Exception ex)
        {
            HttpApiClient.ClearAuthSession();
            onErrorAction?.Invoke(ex.Message);
            Debug.Log("[ApiController] - Login failed: " + ex.GetType().Name);

            return false;
        }
    }

    [Serializable]
    public class LoginResponse
    {
        public bool success;
        public string accessToken; // Adjusted to common field name
        public string token;       // Fallback
        public User user;
    }
    public static async Task<bool> RegisterAsync(RegisterRequest registerData, Action onCompleteAction = null, Action<string> onErrorAction = null)
    {
        try
        {
            string json = JsonUtility.ToJson(registerData);

            string resp = await HttpApiClient.PostAsync(ApiConfig.Register, json);

            RegisterResponse registerResponse = JsonUtility.FromJson<RegisterResponse>(resp);

            Debug.Log("[ApiController] - User registration confirmed.");

            onCompleteAction?.Invoke();

            return true;
        }
        catch (Exception ex)
        {
            onErrorAction?.Invoke("Registration failed: " + ex.Message);

            Debug.Log("[ApiController] - Registration failed: " + ex.GetType().Name);
            return false;
        }
    }
    
    /// <summary>Local logout: clear HTTP session, destroy DDOL session holders. Call before loading the login scene.</summary>
    public static void ClearClientSessionState()
    {
        _showingExpiredSession = false;
        if (OneVsOnePhotonFlow.Instance != null) OneVsOnePhotonFlow.Instance.ResetPurpose();
        MH.Multiplayer.MultiplayerController.ClearLocalSession();
        TrucoPhotonAuthentication.ClearSession();
        if (GetSessionUser != null)
        {
            GetSessionUser.Logout();
            Object.Destroy(GetSessionUser.gameObject);
            GetSessionUser = null;
        }
        if (GetActiveTournaments != null)
        {
            Object.Destroy(GetActiveTournaments.gameObject);
            GetActiveTournaments = null;
        }
        HttpApiClient.ClearAuthSession();
    }

    public static async Task<bool> EnsureSessionUserLoadedAsync()
    {
        if (!string.IsNullOrEmpty(GetSessionUser?.Data?._id)) return true;
        return await GetCurrentUserProfile();
    }

    public static async Task<bool> GetCurrentUserProfile()
    {
        try
        {
            string profileResponse = await HttpApiClient.GetAsync(ApiConfig.GetCurrentUserProfile);
            if (TrucoProfileContract.TryParse(profileResponse, out User user))
            {
                if (GetSessionUser == null)
                {
                    GameObject sessionObj = new GameObject("[SessionUser]");
                    Object.DontDestroyOnLoad(sessionObj);
                    GetSessionUser = sessionObj.AddComponent<SessionUser>();
                }

                //userProfile._id += $"{Random.Range(1111, 9999)}";
                //userProfile.username += $"{Random.Range(1111, 9999)}";

                GetSessionUser.UpdateUserData(user);
                TrucoWalletHudRefresh.Apply();

                Debug.Log("[ApiController] - User profile fetched.");
                return true;
            }
            else
            {
                Debug.LogError("[ApiController] - User Profile response invalid.");
                return false;
            }
        }
        catch (Exception ex)
        {
            Debug.Log("[ApiController] - Fetching User Profile failed: " + ex.GetType().Name);
            return false;
        }
    }
    public static async Task<bool> CheckUserAdmin()
    {
        try
        {
            string response = await HttpApiClient.GetAsync(ApiConfig.CheckAdmin);
            Debug.Log("[ApiController] - Admin check response received.");

            var result = JsonUtility.FromJson<AdminCheckResponse>(response);
            return result.ok && result.role == "admin";
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[ApiController] - Admin Check Failed: " + ex.GetType().Name);
            return false;
        }
    }

    /// <summary>Normalizes an email the way the server stores it (Android keyboards often capitalize the first letter).</summary>
    public static string NormalizeEmail(string email) => (email ?? "").Trim().ToLowerInvariant();

    [Serializable] class ForgotPasswordBody { public string email; public string language; }
    [Serializable] class ResetPasswordBody { public string email; public string code; public string newPassword; public string confirmPassword; }

    /// <summary>POST /auth/forgot-password: the server emails a 6-digit code (15 min, 5 attempts).
    /// onErrorAction receives the server error code (e.g. RATE_LIMITED) or "NETWORK".</summary>
    public static async Task<bool> ForgotPassword(string email, Action onCompleteAction = null, Action<string> onErrorAction = null)
    {
        try
        {
            var body = new ForgotPasswordBody
            {
                email = NormalizeEmail(email),
                language = TrucoLocalization.IsEnglish ? "en" : "es"
            };
            await HttpApiClient.PostAsync(ApiConfig.ForgotPassword, JsonUtility.ToJson(body));
            onCompleteAction?.Invoke();
            Debug.Log("[ApiController] - Password recovery code requested.");
            return true;
        }
        catch (Exception ex)
        {
            onErrorAction?.Invoke((ex as HttpApiClient.RequestException)?.Code ?? "NETWORK");
            Debug.Log("[ApiController] - Password recovery failed: " + ex.GetType().Name);
            return false;
        }
    }

    /// <summary>POST /auth/resend-password-reset (60 s cooldown on the server).</summary>
    public static async Task<bool> ResendPasswordReset(string email, Action onCompleteAction = null, Action<string> onErrorAction = null)
    {
        try
        {
            var body = new ForgotPasswordBody { email = NormalizeEmail(email), language = TrucoLocalization.IsEnglish ? "en" : "es" };
            await HttpApiClient.PostAsync(ApiConfig.ResendPasswordReset, JsonUtility.ToJson(body));
            onCompleteAction?.Invoke();
            return true;
        }
        catch (Exception ex)
        {
            onErrorAction?.Invoke((ex as HttpApiClient.RequestException)?.Code ?? "NETWORK");
            Debug.Log("[ApiController] - Password reset resend failed: " + ex.GetType().Name);
            return false;
        }
    }

    /// <summary>POST /auth/reset-password. Errors: INVALID_CODE, CODE_EXPIRED, WEAK_PASSWORD, PASSWORD_MISMATCH, RATE_LIMITED.</summary>
    public static async Task<bool> ResetPassword(string email, string code, string newPassword, string confirmPassword,
        Action onCompleteAction = null, Action<string> onErrorAction = null)
    {
        try
        {
            var body = new ResetPasswordBody
            {
                email = NormalizeEmail(email),
                code = (code ?? "").Trim(),
                newPassword = newPassword ?? "",
                confirmPassword = confirmPassword ?? ""
            };
            await HttpApiClient.PostAsync(ApiConfig.ResetPassword, JsonUtility.ToJson(body));
            onCompleteAction?.Invoke();
            Debug.Log("[ApiController] - Password reset completed.");
            return true;
        }
        catch (Exception ex)
        {
            onErrorAction?.Invoke((ex as HttpApiClient.RequestException)?.Code ?? "NETWORK");
            Debug.Log("[ApiController] - Password reset failed: " + ex.GetType().Name);
            return false;
        }
    }
    public static async Task<bool> SendVerificationOTP(string email, Action onCompleteAction = null, Action<string> onErrorAction = null)
    {
        try
        {
            var body = new EmailBodyRequest
            {
                email = email
            };

            string json = JsonUtility.ToJson(body);
            string resp = await HttpApiClient.PostAsync(ApiConfig.ResendVerification, json);

            onCompleteAction?.Invoke();

            Debug.Log("[ApiController] - Verification OTP Sent.");
            return true;
        }
        catch (Exception ex)
        {
            onErrorAction?.Invoke("Error Sending OTP: " + ex.Message);
            Debug.Log("[ApiController] - Error Sending OTP: " + ex.GetType().Name);
            return false;
        }

    }

    public static async Task<bool> VerifyOTP(string email, string otpCode, Action onCompleteAction = null, Action<string> onErrorAction = null)
    {
        try
        {

            var body = new OTPRequest
            {
                email = email,
                otp = otpCode
            };

            string json = JsonUtility.ToJson(body);
            string resp = await HttpApiClient.PostAsync(ApiConfig.VerifyEmail, json);

            onCompleteAction?.Invoke();

            Debug.Log("[ApiController] - Email Verified.");
            return true;
        }
        catch (Exception ex)
        {
            onErrorAction?.Invoke("Error Verifying OTP: " + ex.Message);
            Debug.Log("[ApiController] - OTP Verification Failed: " + ex.GetType().Name);
            return false;
        }
    }

    #endregion

    #region Tournaments

    public static async Task<bool> RequestLatestTournaments()
    {
        try
        {
            string response = await HttpApiClient.GetAsync(ApiConfig.ListTournaments);
            Debug.Log("[ApiController] - Tournament list response received.");

            var tournaments = TryParseTournamentListJson(response);
            if (tournaments == null)
            {
                TrucoDebugLog.Warn(TrucoDebugLog.Category.Api, "Tournament list response did not contain a valid list.");
                return false;
            }
            if (GetActiveTournaments == null)
            {
                GameObject sessionObj = new GameObject("[SessionTournaments]");
                Object.DontDestroyOnLoad(sessionObj);
                GetActiveTournaments = sessionObj.AddComponent<SessionTournament>();
            }
            var current = MultiplayerController.CurrentSnapshot;
            if (current != null && TrucoTournamentService.HasConfirmedEntry(current, GetSessionUser?.Data?._id))
            {
                var confirmed = TrucoTournamentService.ToLegacyTournament(current);
                int index = tournaments.FindIndex(t => t._id == current.tournamentId);
                if (index < 0) tournaments.Insert(0, confirmed);
                else
                {
                    confirmed.passwordRequired = tournaments[index].IsPrivateTournament();
                    tournaments[index] = confirmed;
                }
            }
            GetActiveTournaments.UpdateTournaments(tournaments);
            Debug.Log("[ApiController] - Active tournaments: " + tournaments.Count);
            return true;

        }
        catch (Exception ex)
        {
            Debug.Log("[ApiController] - Initialization Failed: " + ex.GetType().Name);

            return false;
        }
    }
    
    public static async Task<bool> EnterTournament(string tournamentId, Action onCompleteAction = null, Action<string> onErrorAction= null)
    {
        // Implement retry logic for transient write conflicts
        const int maxRetries = 3;
        int attempt = 0;

        string playerId = GetSessionUser?.Data?._id;
        if (string.IsNullOrEmpty(playerId) || string.IsNullOrEmpty(tournamentId)) return false;
        var playerIdBody = Newtonsoft.Json.JsonConvert.SerializeObject(new { playerId });

        while (attempt < maxRetries)
        {
            attempt++;
            try
            {
                string response = await HttpApiClient.PostAsync(ApiConfig.EnterTournament(tournamentId), playerIdBody);

                // If the API returns a response string with error details, check it first
                if (!string.IsNullOrEmpty(response) &&
                    response.IndexOf("already entered", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    // Text alone (e.g. "already full") is not proof of this player's registration.
                    if (await IsPlayerInTournamentAsync(tournamentId, playerId))
                    {
                        Debug.Log("[ApiController] - Already entered tournament (response).");
                        onCompleteAction?.Invoke();
                        return true;
                    }
                }

                // Parse and validate the response
                var result = JsonUtility.FromJson<EnterTournamentResponse>(response);
                if (result != null && result.ok)
                {
                    onCompleteAction?.Invoke();

                    Debug.Log($"[ApiController] - Successfully entered tournament. Coins: {result.coins}");
                    return true;
                }

                // If server returned a non-ok result but gave a message about write conflict, retry
                if (response != null && response.IndexOf("write conflict", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Debug.LogWarning($"[ApiController] - Write conflict detected in response, attempt {attempt}/{maxRetries}. Retrying...");
                    // exponential backoff
                    await Task.Delay(200 * attempt);
                    continue;
                }

                onErrorAction?.Invoke("No se pudo entrar al torneo (respuesta inválida del servidor).");

                Debug.Log("[ApiController] - Tournament entry failed: Invalid response");
                return false;
            }
            catch (Exception ex)
            {
                // If exception message suggests a write conflict, retry a few times
                if (!string.IsNullOrEmpty(ex.Message) && ex.Message.IndexOf("write conflict", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Debug.LogWarning($"[ApiController] - Write conflict during EnterTournament (attempt {attempt}/{maxRetries}): {ex.GetType().Name}");

                    if (attempt < maxRetries)
                    {
                        await Task.Delay(200 * attempt); // small backoff
                        continue; // retry
                    }
                    else
                    {
                        onErrorAction?.Invoke("No se pudo entrar al torneo: " + ex.Message);
                        Debug.Log("[ApiController] - Enter Tournament Failed after retries: " + ex.GetType().Name);
                        return false;
                    }
                }

                // If exception indicates already entered, treat as success
                if (!string.IsNullOrEmpty(ex.Message)
                    && ex.Message.IndexOf("already entered", StringComparison.OrdinalIgnoreCase) >= 0
                    && await IsPlayerInTournamentAsync(tournamentId, playerId))
                {
                    Debug.Log("[ApiController] - Already entered tournament.");
                    onCompleteAction?.Invoke();
                    return true;
                }

                onErrorAction?.Invoke("No se pudo entrar al torneo: " + ex.Message);

                Debug.Log("[ApiController] - Enter Tournament Failed: " + ex.GetType().Name);
                return false;
            }
        }

        // If we exhausted retries
        onErrorAction?.Invoke("No se pudo entrar al torneo: demasiados intentos. Probá de nuevo.");
        Debug.Log("[ApiController] - Enter Tournament Failed: Maximum retry attempts reached.");
        return false;
    }
    public static async Task<bool> ValidatePrivateTournament(string tournamentId, string password)
    {
        try
        {
            ValidatePrivateTournamentRequest validateData = new ValidatePrivateTournamentRequest
            {
                password = password
            };
            string json = JsonUtility.ToJson(validateData);
            string response = await HttpApiClient.PostAsync(ApiConfig.ValidatePrivateTournament(tournamentId), json);
            ValidatePrivateTournamentResponse result = JsonUtility.FromJson<ValidatePrivateTournamentResponse>(response);

            Debug.Log("[ApiController] - Private tournament validation response received.");
            return result.valid;
        }
        catch (Exception ex)
        {
            Debug.Log($"[ApiController] - Validate private tournament failed: {ex.GetType().Name}");
            return false;
        }
    }

    public static string LastTournamentMatchError { get; private set; }

    public static async Task<match> CreateTournamentMatch(string tournamentId, List<string> playerIds)
    {
        LastTournamentMatchError = null;
        try
        {
            TournamentRequest tournament = MultiplayerController.CurrentTournamentRequest;
            // Entry is paid by EnterTournament once, never again for each bracket table.
            int entryFee = 0;

            CreateTournamentMatchRequest requestPayload = new CreateTournamentMatchRequest
            {
                participants = playerIds,
                entryFee = entryFee,
                gameType = "truco"
            };

            // Convert to JSON
            string json = JsonUtility.ToJson(requestPayload);

            Debug.Log("[ApiController] - Tournament match creation requested for " + (playerIds?.Count ?? 0) + " players.");

            // Make the API call
            string response = await HttpApiClient.PostAsync(ApiConfig.CreateTournamentMatch(tournamentId), json);
            match result = TrucoServerAcknowledgement.TournamentMatch(response);

            if (result != null)
            {
                Debug.Log($"[ApiController] - Tournament match created: {result._id}");
                return result;
            }

            LastTournamentMatchError = "El servidor no confirmó el identificador de la partida.";
            Debug.Log("[ApiController] - Create tournament match was not confirmed.");
            return null;
        }
        catch (Exception ex)
        {
            LastTournamentMatchError = ex.Message;
            Debug.Log($"[ApiController] - Create tournament match failed: {ex.GetType().Name}");
            return null;
        }
    }

    public static async Task<bool> FinalizeTournamentMatch(string tournamentId, string matchId, string winnerId)
    {
        if (TournamentFinalizeGuard.AlreadyDone(tournamentId, matchId, winnerId))
        {
            Debug.Log("[ApiController] - Finalize match skipped (already done): " + matchId);
            return true;
        }
        try
        {
            var finalizeData = new FinalizeMatchRequest
            {
                matchId = matchId,
                winnerId = winnerId
            };

            string json = JsonUtility.ToJson(finalizeData);
            string response = await HttpApiClient.PostAsync(ApiConfig.FinalizeMatch(tournamentId), json);
            if (!TrucoServerAcknowledgement.Accepted(response)) return false;
            Debug.Log("[ApiController] - Match finalization response received.");
            TournamentFinalizeGuard.MarkDone(tournamentId, matchId, winnerId);
            return true;
        }
        catch (Exception ex)
        {
            Debug.Log($"[ApiController] - Finalize match failed: {ex.GetType().Name}");
            return false;
        }
    }
    public static async Task<bool> FinalizeTournament(string tournamentId, string championIdStr)
    {
        // This helper is called by the exceptional admin UIs; player finalization uses TrucoTournamentService.
        return await TrucoAdminOperationService.SetChampion(tournamentId, championIdStr);

    }

    public static async Task<Tournament> GetTournamentDetails(string tournamentId)
    {
        try
        {
            var snapshot = await TrucoTournamentService.Get(tournamentId);
            Tournament tournament = TrucoTournamentService.ToLegacyTournament(snapshot);
            Debug.Log($"[ApiController] - Tournament details fetched: {tournament.name}");
            return tournament;
        }
        catch (Exception ex)
        {
            Debug.Log($"[ApiController] - Get tournament details failed: {ex.GetType().Name}");
            return null;
        }
    }
    public static async Task<List<User>> GetTournamentPlayers(string tournamentId)
    {
        try
        {
            string response = await HttpApiClient.GetAsync(ApiConfig.GetTournamentPlayers(tournamentId));
            User[] players = JsonHelper.FromJson<User>(response);
            Debug.Log($"[ApiController] - Tournament players fetched: {players.Length}");
            return players.ToList();
        }
        catch (Exception ex)
        {
            Debug.Log($"[ApiController] - Get tournament players failed: {ex.GetType().Name}");
            return new List<User>();
        }
    }
    public static async Task<bool> IsPlayerInTournamentAsync(string tournamentId, string playerId)
    {
        try
        {
            List<User> players = await GetTournamentPlayers(tournamentId);
            return players.Any(p => p._id == playerId);
        }
        catch (Exception ex)
        {
            Debug.Log($"[ApiController] - Player validation failed: {ex.GetType().Name}");
            return false;
        }
    }


    #endregion

    #region Admin

    public static async Task<List<Tournament>> GetAllTournamentsAdmin()
    {
        try
        {
            string response = await HttpApiClient.GetAsync(ApiConfig.AdminListTournaments);

            Tournament[] allTournaments = JsonHelper.FromJson<Tournament>(response);

            return allTournaments.ToList();

        }
        catch (Exception ex)
        {
            Debug.Log("[ApiController] - Initialization Failed: " + ex.GetType().Name);

            return null;
        }

    }

    public static async Task<bool> CreateTournamentByAdmin(CreateTournamentRequestAdmin tournamentRequestAdmin, Action onSuccessAction = null, Action<string> onErrorAction = null)
    {
        try
        {
            string json = JsonUtility.ToJson(tournamentRequestAdmin);
            string response = await HttpApiClient.PostAsync(ApiConfig.CreateTournament, json);
            Debug.Log("[ApiController] - Tournament creation response received.");

            onSuccessAction?.Invoke();
            return true;
        }
        catch (Exception ex)
        {
            Debug.Log("[ApiController] - Create Tournament Failed: " + ex.GetType().Name);
            onErrorAction?.Invoke(ex.Message);
            return false;
        }
    }

    public static async Task<bool> AdminForceCloseTournament(string tournamentId, string reason = "admin-force-close")
    {
        return await TrucoAdminOperationService.ForceClose(tournamentId, reason);
    }

    public static async Task<bool> AdminCreditUserCoins(string userId, int amount, string reason)
    {
        return await TrucoAdminOperationService.Credit(userId, amount, reason);
    }

    public static async Task<string> FetchDashboardOnlinePlayersRaw()
    {
        try { return await HttpApiClient.GetAsync(ApiConfig.DashboardRealtimeOnlinePlayers); }
        catch (Exception ex) { return "Error: " + ex.Message; }
    }

    public static async Task<string> FetchReconnectAlertsRaw()
    {
        try { return await HttpApiClient.GetAsync(ApiConfig.DashboardRealtimeReconnectAlerts); }
        catch (Exception ex) { return "Error: " + ex.Message; }
    }

    #endregion

    #region OneVsOne (player rooms, backend authority)

    /// <summary>Parses POST join responses: flat <c>match</c>, <c>data.match</c>, or <c>data</c> as match; falls back to list row only after those shapes are tried.</summary>
    public static Player1v1Match TryParsePlayerJoinMatchJson(string response, Player1v1Match listRowHint, out string apiErrorOrMessage)
    {
        apiErrorOrMessage = null;
        if (string.IsNullOrEmpty(response) || !response.TrimStart().StartsWith("{"))
            return null;

        bool flatOk = false, wrappedOk = false, flatDataOk = false;

        try
        {
            var flat = JsonUtility.FromJson<PlayerJoinMatchResponse>(response);
            if (flat?.match != null && !string.IsNullOrEmpty(flat.match._id))
                return flat.match;
            flatOk = flat != null && (flat.ok || flat.success);
            if (flat != null)
            {
                if (!string.IsNullOrEmpty(flat.error)) apiErrorOrMessage = flat.error;
                else if (!string.IsNullOrEmpty(flat.message)) apiErrorOrMessage = flat.message;
            }
        }
        catch (Exception e) { Debug.LogWarning("[ApiController] join parse (flat): " + e.Message); }

        try
        {
            var wrapped = JsonUtility.FromJson<PlayerJoinMatchWrappedRoot>(response);
            if (wrapped?.data?.match != null && !string.IsNullOrEmpty(wrapped.data.match._id))
                return wrapped.data.match;
            wrappedOk = wrapped != null && (wrapped.ok || wrapped.success);
            if (wrapped != null)
            {
                if (!string.IsNullOrEmpty(wrapped.error)) apiErrorOrMessage = wrapped.error;
                else if (!string.IsNullOrEmpty(wrapped.message)) apiErrorOrMessage = wrapped.message;
            }
        }
        catch (Exception e) { Debug.LogWarning("[ApiController] join parse (wrapped): " + e.Message); }

        try
        {
            var flatData = JsonUtility.FromJson<PlayerJoinMatchFlattenedDataRoot>(response);
            if (flatData?.data != null && !string.IsNullOrEmpty(flatData.data._id))
                return flatData.data;
            flatDataOk = flatData != null && (flatData.ok || flatData.success);
            if (flatData != null)
            {
                if (!string.IsNullOrEmpty(flatData.error)) apiErrorOrMessage = flatData.error;
                else if (!string.IsNullOrEmpty(flatData.message)) apiErrorOrMessage = flatData.message;
            }
        }
        catch (Exception e) { Debug.LogWarning("[ApiController] join parse (flat data): " + e.Message); }

        if (listRowHint != null && (flatOk || wrappedOk || flatDataOk))
        {
            if (string.IsNullOrEmpty(listRowHint.photonRoomName) && string.IsNullOrEmpty(listRowHint.photonRoom))
                listRowHint.photonRoomName = listRowHint.ResolvePhotonRoomNameOrDefault(listRowHint._id);
            return listRowHint;
        }

        return null;
    }

    public static List<Player1v1Match> TryParsePlayerMatchListJson(string response)
    {
        var list = ReadMatchmakingArray(response, "matches");
        if (list == null || !list.All(item => item is JObject)) return null;
        try { return JsonHelper.FromJson<Player1v1Match>(list.ToString(Formatting.None))?.ToList(); }
        catch (Exception exception) when (exception is JsonException || exception is ArgumentException) { return null; }
    }

    public static List<Tournament> TryParseTournamentListJson(string response)
    {
        var list = ReadMatchmakingArray(response, "tournaments");
        if (list == null) return null;

        var tournaments = new List<Tournament>(list.Count);
        foreach (var row in list.OfType<JObject>())
        {
            if (string.IsNullOrWhiteSpace(ReadListString(row["_id"]))) continue;
            try { tournaments.Add(ReadTournamentListRow(row)); }
            // A malformed card must not hide all valid tournaments in the response.
            catch (Exception exception) when (exception is JsonException || exception is ArgumentException || exception is OverflowException) { }
        }
        return list.Count == 0 || tournaments.Count > 0 ? tournaments : null;
    }

    static JArray ReadMatchmakingArray(string response, string listKey)
    {
        if (string.IsNullOrWhiteSpace(response)) return null;
        try
        {
            var raw = JsonConvert.DeserializeObject<JToken>(response, new JsonSerializerSettings { DateParseHandling = DateParseHandling.None });
            if (raw is JObject envelope)
            {
                var data = envelope["data"] as JObject;
                if (TrucoServerAcknowledgement.Rejected(envelope) || TrucoServerAcknowledgement.Rejected(data)) return null;
                raw = envelope[listKey] ?? data?[listKey] ?? envelope["data"];
            }
            return raw as JArray;
        }
        catch (Exception exception) when (exception is JsonException || exception is ArgumentException) { return null; }
    }

    static Tournament ReadTournamentListRow(JObject row)
    {
        var dto = (JObject)row.DeepClone();
        // The list may carry bare IDs or full account objects. Keep only the public fields in either case.
        dto.Remove("participants");
        dto.Remove("players");
        dto.Remove("champion");
        dto.Remove("matches");
        bool hasRules = row["withFlor"]?.Type == JTokenType.Boolean
            && row["targetScore"]?.Type == JTokenType.Integer
            && (JToken.DeepEquals(row["targetScore"], new JValue(15))
                || JToken.DeepEquals(row["targetScore"], new JValue(30)));
        if (!hasRules)
        {
            dto.Remove("withFlor");
            dto.Remove("targetScore");
        }
        dto.Remove("registeredPlayerCount");
        var tournament = dto.ToObject<Tournament>();
        tournament.rulesConfirmed = hasRules;
        if ((row["participants"] as JArray ?? row["players"] as JArray) is JArray players)
            // Withdrawn players must not occupy a lobby slot (they were refunded and left).
            tournament.participants = ReadTournamentListPlayers(new JArray(players.Where(player =>
                !(player is JObject entry && string.Equals(ReadListString(entry["status"]), "withdrawn", StringComparison.OrdinalIgnoreCase)))));
        var count = row["registeredPlayerCount"];
        tournament.registeredPlayerCount = count?.Type == JTokenType.Integer ? Math.Max(0, count.Value<int>()) : -1;
        var champion = row["champion"];
        if (champion is JArray champions)
            tournament.champion = ReadTournamentListPlayers(champions);
        else if (ReadTournamentListPlayer(champion) is User winner)
            tournament.champion = new List<User> { winner };
        if (row["matches"] is JArray matches)
            tournament.matches = matches.Select(ReadTournamentListMatch).Where(value => value != null).ToList();
        return tournament;
    }

    static List<User> ReadTournamentListPlayers(JArray rows)
    {
        var players = new List<User>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            var player = ReadTournamentListPlayer(row);
            if (player != null && seen.Add(player._id)) players.Add(player);
        }
        return players;
    }

    static User ReadTournamentListPlayer(JToken row)
    {
        var player = row as JObject;
        string id = ReadListString(player?["playerId"]) ?? ReadListString(player?["_id"])
            ?? ReadListString(player?["id"]) ?? ReadListString(row);
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new User { _id = id, username = ReadListString(player?["username"]) ?? ReadListString(player?["name"]) };
    }

    static match ReadTournamentListMatch(JToken row)
    {
        var dto = row as JObject;
        string id = ReadListString(dto?["_id"]) ?? ReadListString(dto?["id"]) ?? ReadListString(row);
        if (string.IsNullOrWhiteSpace(id)) return null;

        var tournament = dto?["tournament"] as JObject;
        string tournamentId = ReadListString(tournament?["_id"]) ?? ReadListString(tournament?["id"])
            ?? ReadListString(dto?["tournament"]);
        return new match
        {
            _id = id,
            tournament = tournamentId == null ? null : new MatchTournamentRef { _id = tournamentId, name = ReadListString(tournament?["name"]) },
            players = dto?["players"] is JArray players ? ReadTournamentListPlayers(players) : null,
            status = ReadListString(dto?["status"]),
            winner = ReadTournamentListPlayer(dto?["winner"]),
            finishedAt = ReadListString(dto?["finishedAt"]),
            createdAt = ReadListString(dto?["createdAt"]),
        };
    }

    static string ReadListString(JToken value) => value?.Type == JTokenType.String ? value.Value<string>() : null;

    /// <summary>
    /// False when the last <see cref="FetchPlayer1v1MatchList"/> could not reach the backend. The list is
    /// empty in that case too, so callers that treat "not listed" as proof must check this first.
    /// </summary>
    public static bool LastMatchListFetchSucceeded { get; private set; }

    public static async Task<List<Player1v1Match>> FetchPlayer1v1MatchList()
    {
        var result = new List<Player1v1Match>();
        LastMatchListFetchSucceeded = false;
        try
        {
            string response = await HttpApiClient.GetAsync(ApiConfig.ListMatches);
            var parsed = TryParsePlayerMatchListJson(response);
            int raw = parsed?.Count ?? 0;
            if (parsed != null)
            {
                for (int i = 0; i < parsed.Count; i++)
                {
                    var m = parsed[i];
                    if (m != null && m.IsLobbyLikeStatus())
                        result.Add(m);
                }
            }
            LastMatchListFetchSucceeded = parsed != null;
            TrucoDebugLog.Log(TrucoDebugLog.Category.Api,
                "GET /matches raw=" + raw + " lobby-like=" + result.Count +
                " (backend also returns cancelled/completed rows — filtered client-side)");
        }
        catch (Exception ex)
        {
            Debug.Log("[ApiController] - FetchPlayer1v1MatchList: " + ex.GetType().Name);
        }
        return result;
    }

    /// <summary>403 WALLET_FROZEN → the code itself (mapped to localized text by TrucoUserFacingErrors); otherwise the message.</summary>
    static string WalletErrorOr(Exception ex) =>
        ex is HttpApiClient.RequestException request && request.Code == TrucoUserFacingErrors.WalletFrozenCode
            ? TrucoUserFacingErrors.WalletFrozenCode
            : ex.Message;

    public static async Task<Player1v1Match> PlayerCreate1v1Match(PlayerCreateMatchRequest body, Action<string> onError = null)
    {
        try
        {
            string json = JsonUtility.ToJson(body);
            string response = await HttpApiClient.PostAsync(ApiConfig.PlayerCreateMatch, json);
            TrucoDebugLog.Log(TrucoDebugLog.Category.Api, "player-create response received.");
            if (string.IsNullOrEmpty(response) || !response.Contains("{"))
            {
                onError?.Invoke(response ?? "Error al crear la sala (backend).");
                return null;
            }
            var match = TryParseSingleMatchJson(response);
            if (match != null)
            {
                await GetCurrentUserProfile();
                return match;
            }
            TrucoDebugLog.Warn(TrucoDebugLog.Category.Api, "1v1 create response did not confirm a match ID.");
            onError?.Invoke("No se pudo crear la sala. Revisá el backend y el formato de respuesta.");
            return null;
        }
        catch (Exception ex)
        {
            onError?.Invoke(WalletErrorOr(ex));
            Debug.Log("[ApiController] - PlayerCreate1v1Match: " + ex.GetType().Name);
            return null;
        }
    }

    public static async Task<bool> RegisterPhotonRoomName(string matchId, string photonRoomName, Action<string> onError = null)
    {
        if (string.IsNullOrEmpty(matchId) || string.IsNullOrEmpty(photonRoomName)) return false;
        try
        {
            var body = new RegisterPhotonRoomRequest { photonRoomName = photonRoomName, roomName = photonRoomName };
            string json = JsonUtility.ToJson(body);
            string response = await HttpApiClient.PostAsync(ApiConfig.MatchRegisterPhotonRoom(matchId), json);
            TrucoDebugLog.Log(TrucoDebugLog.Category.Api, "photon-room response received.");
            return true;
        }
        catch (Exception ex)
        {
            onError?.Invoke(ex.Message);
            return false;
        }
    }

    public static async Task<Player1v1Match> PlayerJoin1v1Match(string matchId, string password, Player1v1Match listRowHint, Action<string> onError = null)
    {
        try
        {
            string body = string.IsNullOrEmpty(password) ? "{}" : JsonUtility.ToJson(new PlayerMatchJoinRequest { password = password });
            string response = await HttpApiClient.PostAsync(ApiConfig.PlayerJoinMatch(matchId), body);
            TrucoDebugLog.Always(TrucoDebugLog.Category.Api, "POST /join response received.");
            if (string.IsNullOrEmpty(response) || !response.Contains("{"))
            {
                onError?.Invoke(response ?? "Error al unirse.");
                return null;
            }
            var match = TryParsePlayerJoinMatchJson(response, listRowHint, out string apiMsg);
            if (match != null)
            {
                if (string.IsNullOrEmpty(match._id) && listRowHint != null)
                    match._id = listRowHint._id;
                await GetCurrentUserProfile();
                return match;
            }

            // Backend sometimes returns success + message without a match object.
            if (IsJoinSuccessMessage(apiMsg) || IsJoinSuccessPayload(response))
            {
                TrucoDebugLog.Always(TrucoDebugLog.Category.Api,
                    "POST /join success without match object — using list row / GET hydrate");
                var hydrated = await GetMatch1v1(matchId);
                if (hydrated != null)
                {
                    await GetCurrentUserProfile();
                    return hydrated;
                }
                if (listRowHint != null)
                {
                    await GetCurrentUserProfile();
                    return listRowHint;
                }
            }

            if (!string.IsNullOrEmpty(apiMsg))
                onError?.Invoke(apiMsg);
            else
                onError?.Invoke("No se pudo unir a la sala.");
            return null;
        }
        catch (Exception ex)
        {
            TrucoDebugLog.Error(TrucoDebugLog.Category.Api, "POST /join exception: " + ex.GetType().Name);
            if (OneVsOneLobbyFlowRules.IsMatchFullApiError(ex.Message))
            {
                var verify = await GetMatch1v1(matchId);
                if (verify != null && verify.IsAlreadyRegisteredGuest())
                {
                    await GetCurrentUserProfile();
                    return verify;
                }
            }
            onError?.Invoke(WalletErrorOr(ex));
            return null;
        }
    }

    static bool IsJoinSuccessMessage(string message)
    {
        if (string.IsNullOrEmpty(message)) return false;
        return message.IndexOf("joined", StringComparison.OrdinalIgnoreCase) >= 0
               || message.IndexOf("unido", StringComparison.OrdinalIgnoreCase) >= 0
               || message.IndexOf("Successfully joined", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static bool IsJoinSuccessPayload(string response)
    {
        if (string.IsNullOrEmpty(response)) return false;
        return response.IndexOf("\"success\":true", StringComparison.OrdinalIgnoreCase) >= 0
               || response.IndexOf("\"ok\":true", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    public static Player1v1Match TryParseSingleMatchJson(string response)
    {
        if (string.IsNullOrWhiteSpace(response)) return null;
        try
        {
            var root = JsonConvert.DeserializeObject<JObject>(response, new JsonSerializerSettings { DateParseHandling = DateParseHandling.None });
            if (root == null || TrucoServerAcknowledgement.Rejected(root)) return null;
            var data = root["data"] as JObject;
            var payload = root["match"] as JObject ?? data?["match"] as JObject ?? data ?? root;
            if (TrucoServerAcknowledgement.Rejected(data) || TrucoServerAcknowledgement.Rejected(payload)
                || payload["_id"]?.Type != JTokenType.String || string.IsNullOrWhiteSpace((string)payload["_id"])) return null;
            return JsonUtility.FromJson<Player1v1Match>(payload.ToString(Formatting.None));
        }
        catch (Exception exception) when (exception is JsonException || exception is ArgumentException) { return null; }
    }

    public static async Task<Player1v1Match> GetMatch1v1(string matchId)
    {
        if (string.IsNullOrEmpty(matchId)) return null;
        try
        {
            string response = await HttpApiClient.GetAsync(ApiConfig.GetMatch(matchId));
            TrucoDebugLog.Log(TrucoDebugLog.Category.Api, "GET match id=" + matchId);
            var match = TryParseSingleMatchJson(response);
            if (match?._id == matchId) return match;
            TrucoDebugLog.Warn(TrucoDebugLog.Category.Api, "1v1 details response did not confirm the requested match ID.");
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[ApiController] - GetMatch1v1: " + ex.GetType().Name);
        }
        return null;
    }

    /// <summary>
    /// Settle 1v1: POST /result (prize) with retries, then leave+end, then refresh wallet.
    /// Both clients may call this with the same winnerId — server should treat duplicate as OK.
    /// </summary>
    public static async System.Threading.Tasks.Task<bool> Finalize1v1MatchAsMaster(string matchId, string winnerUserId, System.Action onSettled = null)
        => await Finalize1v1MatchSettlement(matchId, winnerUserId, submitResult: true, onSettled);

    /// <summary>Guest also submits /result when it knows the winner (master alone was unreliable after mano master rotate).</summary>
    public static async System.Threading.Tasks.Task<bool> Finalize1v1MatchAsGuest(string matchId, string winnerUserId = null, System.Action onSettled = null)
        => await Finalize1v1MatchSettlement(matchId, winnerUserId, submitResult: !string.IsNullOrEmpty(winnerUserId), onSettled);

    /// <returns>True when POST /result succeeded or was already settled; false when skipped or failed.</returns>
    public static async System.Threading.Tasks.Task<bool> Finalize1v1MatchSettlement(
        string matchId,
        string winnerUserId,
        bool submitResult,
        System.Action onSettled = null,
        string loserUserId = null)
    {
        if (string.IsNullOrEmpty(matchId)) return false;

        int balBefore = GetSessionUser?.Data?.wallet?.balance ?? -1;
        bool secretOk = HttpApiClient.HasGameSecretConfigured();
        TrucoRulesScenarioLog.Backend("SETTLE start",
            "match=" + matchId
            + " winner=" + (winnerUserId ?? "null")
            + " submitResult=" + submitResult
            + " secretConfigured=" + secretOk
            + " balBefore=" + balBefore);

        bool resultOk = !submitResult;
        string lastErr = null;
        if (submitResult)
        {
            if (string.IsNullOrEmpty(winnerUserId))
            {
                lastErr = "winnerUserId empty — cannot POST /result";
                TrucoRulesScenarioLog.BackendFail("POST /result skipped", lastErr);
            }
            else if (!secretOk)
            {
                lastErr = "x-game-secret missing on client (TrucoClientSettings.gameSecret)";
                TrucoRulesScenarioLog.BackendFail("POST /result blocked", lastErr);
            }
            else
            {
                const int maxAttempts = 5;
                for (int attempt = 1; attempt <= maxAttempts; attempt++)
                {
                    resultOk = await SubmitMatchResult1v1(matchId, winnerUserId, loserUserId, msg =>
                    {
                        lastErr = msg;
                        Debug.LogWarning("[ApiController] - match result failed (attempt " + attempt + "): " + msg);
                    });
                    if (resultOk) break;
                    if (IsAlreadySettledError(lastErr))
                    {
                        resultOk = true;
                        TrucoRulesScenarioLog.Backend("POST /result already settled → treat OK",
                            "match=" + matchId + " msg=" + lastErr);
                        break;
                    }
                    if (attempt < maxAttempts)
                        await System.Threading.Tasks.Task.Delay(400 * attempt);
                }

                // /result kept failing: ask the server what it actually recorded before anyone sees an error.
                // The rival's forfeit / leave path (or a Photon webhook) may have settled this match already.
                if (!resultOk)
                {
                    var probe = await ProbeMatchSettlement1v1(matchId);
                    if (probe.SettledFor(winnerUserId))
                    {
                        resultOk = true;
                        TrucoRulesScenarioLog.Backend("POST /result failed but server shows winner → treat OK",
                            "match=" + matchId + " status=" + (probe.status ?? "?") + " winner=" + (probe.winnerUserId ?? "?"));
                    }
                    else
                    {
                        TrucoRulesScenarioLog.BackendFail("POST /result unresolved",
                            "match=" + matchId + " status=" + (probe.status ?? "?")
                            + " serverWinner=" + (probe.winnerUserId ?? "null") + " lastErr=" + (lastErr ?? "?"));
                    }
                }
            }
        }

        // Winner closes the row (/end only). Loser only refreshes wallet — never POST /leave post-game.
        if (submitResult)
            await CloseCompletedMatchRowAsync(matchId);
        TrucoActiveHostMatchStore.Clear();
        await GetCurrentUserProfile();
        int balAfter = GetSessionUser?.Data?.wallet?.balance ?? -1;
        TrucoRulesScenarioLog.Backend("SETTLE done",
            "match=" + matchId
            + " resultOk=" + resultOk
            + " balBefore=" + balBefore
            + " balAfter=" + balAfter
            + " delta=" + (balBefore >= 0 && balAfter >= 0 ? (balAfter - balBefore).ToString() : "?"));
        onSettled?.Invoke();

        // Never show prize/support popups here — win/lose panels + balance refresh own the UX.
        // Failed /result is logged only (server may already have settled via walkover).
        if (submitResult && !resultOk)
        {
            TrucoDebugLog.Warn(TrucoDebugLog.Category.Api,
                "SETTLE /result failed. winner=" + (winnerUserId ?? "?")
                + " local=" + (GetSessionUser?.Data?._id ?? "?")
                + " err=" + (lastErr ?? "?"));
        }

        return resultOk;
    }

    /// <summary>What the backend currently records for a match (GET /matches/:id), used to confirm settlement.</summary>
    public struct MatchSettlementProbe
    {
        public bool found;
        public string status;
        public string winnerUserId;

        public bool IsTerminal => found && IsTerminalMatchStatus(status);
        public bool IsCancelled => found && IsCancelledMatchStatus(status);

        /// <summary>True when the server shows this match finished with <paramref name="userId"/> as winner.</summary>
        public bool SettledFor(string userId)
            => found && !string.IsNullOrEmpty(userId) && !IsCancelled
               && !string.IsNullOrEmpty(winnerUserId) && winnerUserId == userId;
    }

    public static async System.Threading.Tasks.Task<MatchSettlementProbe> ProbeMatchSettlement1v1(string matchId)
    {
        var probe = new MatchSettlementProbe();
        if (string.IsNullOrEmpty(matchId)) return probe;
        try
        {
            var m = await GetMatch1v1(matchId);
            if (m == null || string.IsNullOrEmpty(m._id)) return probe;
            probe.found = true;
            probe.status = m.status;
            probe.winnerUserId = m.ResolveWinnerUserId();
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[ApiController] ProbeMatchSettlement1v1: " + ex.GetType().Name);
        }
        return probe;
    }

    static bool IsTerminalMatchStatus(string status)
    {
        if (string.IsNullOrEmpty(status)) return false;
        string s = status.ToLowerInvariant();
        return s.Contains("complet") || s.Contains("finish") || s.Contains("ended")
               || s.Contains("closed") || s.Contains("finaliz") || s.Contains("cerrad")
               || IsCancelledMatchStatus(s);
    }

    static bool IsCancelledMatchStatus(string status)
    {
        if (string.IsNullOrEmpty(status)) return false;
        string s = status.ToLowerInvariant();
        return s.Contains("cancel") || s.Contains("abandon") || s.Contains("refund") || s.Contains("anulad");
    }

    /// <summary>
    /// Reconnect failed on THIS client. The rival may still be in the room and about to win (by score or by
    /// walkover after their 60 s window), so cancelling the row right away would tear the prize out from under
    /// them and surface "problema al acreditar el premio" on a legitimate winner. Wait past the stayer's
    /// walkover window, then only cancel+refund when the server still shows the match unsettled.
    /// </summary>
    public static async System.Threading.Tasks.Task CancelMutualDisconnectIfUnsettled1v1(string matchId, float waitSeconds)
    {
        if (string.IsNullOrEmpty(matchId)) return;
        try
        {
            var first = await ProbeMatchSettlement1v1(matchId);
            if (first.IsTerminal)
            {
                TrucoRulesScenarioLog.Backend("MutualDisconnect skipped — match already settled",
                    "match=" + matchId + " status=" + first.status + " winner=" + (first.winnerUserId ?? "null"));
                await GetCurrentUserProfile();
                TrucoWalletHudRefresh.Apply();
                return;
            }

            int waitMs = Mathf.Clamp(Mathf.RoundToInt(waitSeconds * 1000f), 0, 180000);
            TrucoRulesScenarioLog.Backend("MutualDisconnect deferred — give the stayer time to claim",
                "match=" + matchId + " waitMs=" + waitMs);
            if (waitMs > 0)
                await System.Threading.Tasks.Task.Delay(waitMs);

            var second = await ProbeMatchSettlement1v1(matchId);
            if (second.IsTerminal || !string.IsNullOrEmpty(second.winnerUserId))
            {
                TrucoRulesScenarioLog.Backend("MutualDisconnect skipped — rival settled the match",
                    "match=" + matchId + " status=" + (second.status ?? "?") + " winner=" + (second.winnerUserId ?? "null"));
                await GetCurrentUserProfile();
                TrucoWalletHudRefresh.Apply();
                return;
            }
        }
        catch (Exception ex)
        {
            TrucoRulesScenarioLog.BackendFail("CancelMutualDisconnectIfUnsettled1v1 probe", ex.GetType().Name);
        }

        // Nobody settled it: both seats really dropped — same cancel+refund as before.
        await CancelMutualDisconnect1v1(matchId);
        TrucoWalletHudRefresh.Apply();
    }

    static bool IsAlreadySettledError(string msg)
    {
        if (string.IsNullOrEmpty(msg)) return false;
        string m = msg.ToLowerInvariant();
        return m.Contains("already") || m.Contains("completed") || m.Contains("finished")
               || m.Contains("settled") || m.Contains("duplicate")
               || m.Contains("walkover") || m.Contains("closed") || m.Contains("ended")
               || m.Contains("ya ") || m.Contains("acredit") || m.Contains("finaliz")
               || m.Contains("cerrad") || m.Contains("duplicad") || m.Contains("procesad");
    }

    /// <summary>Pre-game cancel: POST /leave (refund) then /end so the lobby row disappears.</summary>
    public static async Task<bool> DeletePreGameRoom1v1(string matchId, int expectedRefund)
    {
        if (string.IsNullOrEmpty(matchId)) return false;
        // Cancellation and financial settlement are separate outcomes. Keep any
        // missing refund receipt in the recovery ledger, even after the room closes.
        await CancelPreGameMatch1v1(matchId, expectedRefund);
        await TryEndMatch1v1(matchId);
        return !await IsLobbyMatchStillMineAsync(matchId);
    }

    public static async System.Threading.Tasks.Task<bool> CancelPreGameMatch1v1(string matchId, int expectedRefund = 0)
    {
        if (string.IsNullOrEmpty(matchId)) return false;
        int fee = expectedRefund > 0 ? expectedRefund : ResolveRememberedEntryFee(matchId);
        // Ledger the debt before touching the network: if the app dies mid-cancel (or the user
        // never comes back to this screen) the next launch retries this exact room.
        TrucoPendingRefundStore.Remember(matchId, fee);
        int balBefore = GetSessionUser?.Data?.wallet?.balance ?? -1;
        TrucoDebugLog.Log(TrucoDebugLog.Category.Api,
            "CancelPreGameMatch1v1 match=" + matchId + " balBefore=" + balBefore + " expectRefund=" + fee);
        // A missing/closed row is NOT evidence of a refund.  The normal leave helper accepts
        // "already gone" responses for ordinary cleanup, but the recovery ledger must be
        // stricter: only a server acknowledgement of this refund operation (and then the
        // wallet check below) may settle the debt.
        bool refundEndpointConfirmed = await TrySettlePreGameRefundAsync(matchId);
        if (refundEndpointConfirmed)
        {
            // A successful response from the dedicated endpoint means the server's transaction
            // and its unique ledger row have settled this exact match.  Refresh for the HUD, but
            // do not require a client-side before/after delta: this may be a retry after a prior
            // successful response was lost while the app was closing.
            await GetCurrentUserProfile();
            SettleEntryRefund(matchId);
            return true;
        }

        // Compatibility fallback for servers that have not yet deployed the dedicated endpoint.
        // It deliberately rejects a missing/closed row as proof of settlement.
        bool leaveOk = await CloseLobbyMatchForRefundAsync(matchId, acceptAlreadyClosed: false);
        if (!TrucoPendingRefundStore.IsPending(matchId)) return true;

        for (int i = 0; i < 3; i++)
        {
            await GetCurrentUserProfile();
            int balAfter = GetSessionUser?.Data?.wallet?.balance ?? -1;
            bool balanceRefunded = WalletGainedAtLeast(balBefore, balAfter, fee);
            TrucoRulesScenarioLog.Backend("CancelPreGame done",
                "match=" + matchId + " leaveOk=" + leaveOk
                + " balBefore=" + balBefore + " balAfter=" + balAfter
                + " expectRefund=" + fee
                + " delta=" + (balBefore >= 0 && balAfter >= 0 ? (balAfter - balBefore).ToString() : "?"));
            // Never drop the remembered match id until the wallet actually came back
            // (or there was no stake to refund). Photon webhooks can close the row
            // without refunding; clearing early made login-reclaim impossible.
            // A balance delta can belong to an unrelated credit. Keep paid-entry recovery
            // pending until the dedicated route supplies a receipt for this operation.
            bool confirmed = fee == 0 && leaveOk;
            if (confirmed)
            {
                SettleEntryRefund(matchId);
                return true;
            }
            if (i < 2)
                await System.Threading.Tasks.Task.Delay(400 * (i + 1));
        }

        // /leave went through and the backend no longer lists the room for this user: the row is
        // closed and re-posting /leave forever cannot recover anything else.
        if (fee == 0 && leaveOk && !await IsLobbyMatchStillMineAsync(matchId))
        {
            TrucoRulesScenarioLog.Backend("CancelPreGame settled (row gone)", "match=" + matchId);
            SettleEntryRefund(matchId);
            return true;
        }

        TrucoWalletHudRefresh.Apply();
        return false;
    }

    static void SettleEntryRefund(string matchId)
    {
        TrucoPendingRefundStore.Forget(matchId);
        if (TrucoActiveHostMatchStore.IsRememberedHost(matchId))
            TrucoActiveHostMatchStore.Clear();
        OneVsOneMatchSession.ClearSavedRoomPersistence();
        TrucoWalletHudRefresh.Apply();
    }

    /// <summary>
    /// Calls the backend's idempotent pre-game financial settlement route.  It is intentionally
    /// separate from <c>/leave</c>: a room janitor may have removed the active match row after an
    /// app disconnect, while the retained backend settlement tombstone still knows whether this
    /// exact entry fee is owed.  A HTTP success is the server's authoritative confirmation that
    /// it was credited once (or was already credited by the same operation).
    /// </summary>
    static async System.Threading.Tasks.Task<bool> TrySettlePreGameRefundAsync(string matchId)
    {
        if (string.IsNullOrEmpty(matchId)) return false;
        try
        {
            string receipt = await HttpApiClient.PostAsync(ApiConfig.MatchCancelLobbyRefund(matchId), "{}");
            if (!TrucoServerAcknowledgement.RefundConfirmed(receipt, matchId)) return false;
            TrucoRulesScenarioLog.Backend("POST /cancel-lobby-refund OK", "match=" + matchId);
            return true;
        }
        catch (Exception ex)
        {
            // Older deployments do not have this route yet.  Preserve the recovery record and
            // use legacy /leave only while the match is still present; never convert a 404 into
            // a successful refund.
            TrucoDebugLog.Log(TrucoDebugLog.Category.Api,
                "Pre-game refund endpoint not confirmed match=" + matchId + " — " + ex.Message);
            return false;
        }
    }

    static int ResolveRememberedEntryFee(string matchId)
    {
        int fee = TrucoPendingRefundStore.GetFee(matchId);
        if (fee > 0) return fee;
        if (OneVsOneMatchSession.CurrentMatchId == matchId && OneVsOneMatchSession.EntryFee > 0)
            return OneVsOneMatchSession.EntryFee;
        return TrucoActiveHostMatchStore.GetRememberedEntryFee();
    }

    static async System.Threading.Tasks.Task<bool> IsLobbyMatchStillMineAsync(string matchId)
    {
        var list = await FetchPlayer1v1MatchList();
        // Unreachable backend — keep the debt so the next attempt tries again.
        if (!LastMatchListFetchSucceeded) return true;
        for (int i = 0; i < list.Count; i++)
        {
            var m = list[i];
            if (m == null || m._id != matchId) continue;
            return m.IsLobbyLikeStatus();
        }
        return false;
    }

    /// <summary>
    /// Retries every room whose entry Trucoins are still owed back to this player. Covers the creator
    /// disconnecting, a failed reconnect, a room that cannot be deleted manually, and rows the backend
    /// removed on its own after the fact.
    /// </summary>
    public static async System.Threading.Tasks.Task<int> DrainPendingEntryRefundsAsync(string exceptMatchId = null)
    {
        AdoptLegacyRememberedHostRoom();
        var pending = TrucoPendingRefundStore.All();
        if (pending.Count == 0) return 0;
        if (!await EnsureSessionUserLoadedAsync()) return 0;

        // Inspect the backend list before retrying.  A missing row is deliberately NOT treated as
        // a settled refund: a websocket/cleanup worker can delete an abandoned lobby before its
        // reserved entry has been returned.  Only the backend's idempotent refund operation plus
        // a wallet confirmation can remove this local recovery record.
        var openLobbies = await FetchPlayer1v1MatchList();
        if (!LastMatchListFetchSucceeded) return 0;

        int refunded = 0;
        for (int i = 0; i < pending.Count; i++)
        {
            string matchId = pending[i].matchId;
            if (string.IsNullOrEmpty(matchId) || matchId == exceptMatchId) continue;
            // The room this player is actually sitting in / playing is not abandoned.
            if (matchId == OneVsOneMatchSession.CurrentMatchId
                && OneVsOneMatchLifecycle.IsLivePhotonPreGameLobby())
                continue;

            if (!IsListedAsOpenLobby(openLobbies, matchId))
            {
                // The active row may have been removed by a lobby janitor, but the server's
                // settlement tombstone can still perform (or report) the one permitted credit.
                // Do not fall back to /leave here: that legacy endpoint cannot distinguish a
                // cleaned-up pre-game room from any other absent row.
                if (await TrySettlePreGameRefundAsync(matchId))
                {
                    await GetCurrentUserProfile();
                    SettleEntryRefund(matchId);
                    refunded++;
                }
                else
                {
                    // Do not discard this record.  It is the only durable evidence on the device
                    // that this player paid for a room that never started.  Until the backend
                    // settlement/tombstone endpoint confirms it, retaining it is safer than
                    // silently losing Trucoins.
                    TrucoDebugLog.Warn(TrucoDebugLog.Category.Api,
                        "Pending entry refund retained; backend row is gone without settlement confirmation match=" + matchId);
                }
                continue;
            }

            TrucoDebugLog.Log(TrucoDebugLog.Category.Api,
                "Retry pending entry refund match=" + matchId + " fee=" + pending[i].entryFee);
            if (await CancelPreGameMatch1v1(matchId, pending[i].entryFee))
                refunded++;
        }
        if (refunded > 0) TrucoWalletHudRefresh.Apply();
        return refunded;
    }

    static bool IsListedAsOpenLobby(List<Player1v1Match> lobbyMatches, string matchId)
    {
        if (lobbyMatches == null) return false;
        for (int i = 0; i < lobbyMatches.Count; i++)
        {
            var m = lobbyMatches[i];
            if (m != null && m._id == matchId) return true;
        }
        return false;
    }

    /// <summary>Builds from a previous app version that only tracked the last hosted room.</summary>
    static void AdoptLegacyRememberedHostRoom()
    {
        string remembered = TrucoActiveHostMatchStore.GetRememberedMatchId();
        if (string.IsNullOrEmpty(remembered)) return;
        if (OneVsOneMatchSession.GameStarted && remembered == OneVsOneMatchSession.CurrentMatchId) return;
        TrucoPendingRefundStore.Remember(remembered, TrucoActiveHostMatchStore.GetRememberedEntryFee());
    }

    /// <summary>
    /// Both players failed reconnect (or local reconnect failed with no stayer walkover yet).
    /// Closes the match row via leave+end and logs — backend should refund locked entry when no winner was posted.
    /// </summary>
    public static async System.Threading.Tasks.Task CancelMutualDisconnect1v1(string matchId)
    {
        if (string.IsNullOrEmpty(matchId)) return;
        TrucoRulesScenarioLog.Backend("CancelMutualDisconnect1v1", "match=" + matchId);
        TrucoDebugLog.Warn(TrucoDebugLog.Category.Api,
            "MUTUAL_DISCONNECT cancel+refund attempt match=" + matchId);
        try
        {
            await CloseLobbyMatchForRefundAsync(matchId);
            await GetCurrentUserProfile();
        }
        catch (Exception ex)
        {
            TrucoRulesScenarioLog.BackendFail("CancelMutualDisconnect1v1", ex.GetType().Name);
            Debug.LogWarning("[ApiController] CancelMutualDisconnect1v1: " + ex.GetType().Name);
        }
    }

    /// <summary>
    /// Opponent abandoned: POST /walkover with claimerId, then close the match row.
    /// Requires x-game-secret (same as /result).
    /// </summary>
    public static async System.Threading.Tasks.Task<bool> ClaimWalkover1v1(string matchId, string claimerUserId, Action<string> onError = null)
    {
        if (string.IsNullOrEmpty(matchId) || string.IsNullOrEmpty(claimerUserId)) return false;
        try
        {
            string matchToken = await RequestMatchToken1v1(matchId, onError);
            var body = new MatchWalkoverRequest { claimerId = claimerUserId };
            string json = JsonUtility.ToJson(body);
            TrucoRulesScenarioLog.Backend("POST /walkover attempt",
                "match=" + matchId + " claimer=" + claimerUserId + " hasToken=" + !string.IsNullOrEmpty(matchToken));
            await HttpApiClient.PostAsync(ApiConfig.MatchWalkover(matchId), json, requireGameSecret: true, matchToken: matchToken);
            TrucoRulesScenarioLog.Backend("POST /walkover OK", "match=" + matchId + " claimer=" + claimerUserId);
            TrucoDebugLog.Log(TrucoDebugLog.Category.Api, "walkover claimed match=" + matchId + " claimer=" + claimerUserId);
            await CloseCompletedMatchRowAsync(matchId);
            await GetCurrentUserProfile();
            return true;
        }
        catch (Exception ex)
        {
            onError?.Invoke(ex.Message);
            TrucoRulesScenarioLog.BackendFail("POST /walkover", ex.GetType().Name);
            Debug.LogWarning("[ApiController] - ClaimWalkover1v1: " + ex.GetType().Name);
            return false;
        }
    }

    /// <summary>Pre-game: /leave refunds entry, then /end closes the row. Returns true when /leave succeeded.</summary>
    public static async System.Threading.Tasks.Task<bool> CloseLobbyMatchForRefundAsync(
        string matchId, bool acceptAlreadyClosed = true)
    {
        if (string.IsNullOrEmpty(matchId)) return false;
        bool left = false;
        const int maxAttempts = 5;
        for (int attempt = 1; attempt <= maxAttempts && !left; attempt++)
        {
            left = await TryNotifyPlayerLeftMatch1v1(matchId, acceptAlreadyClosed);
            if (!left && attempt < maxAttempts)
                await System.Threading.Tasks.Task.Delay(350 * attempt);
        }
        if (!left)
        {
            TrucoRulesScenarioLog.BackendFail("CloseLobbyMatchForRefund",
                "POST /leave failed after retries match=" + matchId);
            TrucoDebugLog.Warn(TrucoDebugLog.Category.Api,
                "CloseLobbyMatchForRefund: POST /leave failed after retries match=" + matchId);
            return false;
        }

        await System.Threading.Tasks.Task.Delay(200);
        await TryEndMatch1v1(matchId);
        return true;
    }

    /// <summary>After /result or /walkover: close row only — do NOT POST /leave (re-deducts winner).</summary>
    public static async System.Threading.Tasks.Task CloseCompletedMatchRowAsync(string matchId)
    {
        if (string.IsNullOrEmpty(matchId)) return;
        await TryEndMatch1v1(matchId);
    }

    /// <summary>Leave + end so GET /matches drops the row (backend + Photon webhooks also clean zombies).</summary>
    public static async System.Threading.Tasks.Task CloseMatchRowAfterGameAsync(string matchId)
    {
        if (string.IsNullOrEmpty(matchId)) return;
        await CloseLobbyMatchForRefundAsync(matchId);
    }

    /// <summary>Backward-compatible alias — prefer <see cref="Finalize1v1MatchAsMaster"/>.</summary>
    public static System.Threading.Tasks.Task Finalize1v1MatchClient(string matchId, string winnerUserId)
        => Finalize1v1MatchAsMaster(matchId, winnerUserId);

    public static async System.Threading.Tasks.Task TryStartMatchGame1v1(string matchId)
    {
        if (string.IsNullOrEmpty(matchId)) return;
        try
        {
            await HttpApiClient.PostAsync(ApiConfig.MatchStartGame(matchId), "{}");
            Debug.Log("[ApiController] - start-game: " + matchId);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[ApiController] - TryStartMatchGame1v1: " + ex.GetType().Name);
        }
    }

    public static async Task<List<Player1v1Match>> FetchLiveActiveMatchesForDashboard()
    {
        var merged = new List<Player1v1Match>();
        try
        {
            string live = await HttpApiClient.GetAsync(ApiConfig.DashboardRealtimeActiveMatches);
            Debug.Log("[ApiController] - Dashboard active-match response received.");
            var fromDash = TryParsePlayerMatchListJson(live);
            if (fromDash != null) merged.AddRange(fromDash);
        }
        catch (Exception ex) { Debug.LogWarning("[ApiController] - dashboard: " + ex.GetType().Name); }
        if (merged.Count == 0)
        {
            try
            {
                string m = await HttpApiClient.GetAsync(ApiConfig.ListMatches);
                var list = TryParsePlayerMatchListJson(m);
                if (list != null) merged = list;
            }
            catch (Exception ex) { Debug.LogWarning("[ApiController] - GET /matches: " + ex.GetType().Name); }
        }
        if (merged.Count == 0)
        {
            try
            {
                string admin = await HttpApiClient.GetAsync(ApiConfig.AdminListMatches);
                var list = TryParsePlayerMatchListJson(admin);
                if (list != null) merged = list;
            }
            catch (Exception ex) { Debug.LogWarning("[ApiController] - admin/matches: " + ex.GetType().Name); }
        }
        return merged;
    }

    public static async Task<string> FetchFraudAlertsSummaryRaw()
    {
        try
        {
            return await HttpApiClient.GetAsync(ApiConfig.DashboardRealtimeFraudAlerts);
        }
        catch (Exception ex)
        {
            return "Error: " + ex.Message;
        }
    }

    /// <summary>
    /// Anti-cheat: short-lived token from POST /match-token — required for /result and /walkover.
    /// </summary>
    public static async Task<string> RequestMatchToken1v1(string matchId, Action<string> onError = null)
    {
        if (string.IsNullOrEmpty(matchId)) return null;
        try
        {
            string response = await HttpApiClient.PostAsync(ApiConfig.MatchRequestToken(matchId), "{}");
            string token = ParseMatchTokenFromJson(response);
            TrucoRulesScenarioLog.Backend("POST /match-token OK",
                "match=" + matchId + " hasToken=" + !string.IsNullOrEmpty(token));
            if (string.IsNullOrEmpty(token))
            {
                string msg = "match-token response missing token field";
                onError?.Invoke(msg);
                TrucoRulesScenarioLog.BackendFail("POST /match-token", msg + "; response body omitted");
            }
            return token;
        }
        catch (Exception ex)
        {
            onError?.Invoke(ex.Message);
            TrucoRulesScenarioLog.BackendFail("POST /match-token", "match=" + matchId + " err=" + ex.GetType().Name);
            return null;
        }
    }

    static string ParseMatchTokenFromJson(string response)
    {
        if (string.IsNullOrEmpty(response)) return null;
        try
        {
            var flat = JsonUtility.FromJson<MatchTokenResponse>(response);
            if (!string.IsNullOrEmpty(flat?.matchToken)) return flat.matchToken.Trim();
            if (!string.IsNullOrEmpty(flat?.token)) return flat.token.Trim();
            if (!string.IsNullOrEmpty(flat?.data?.matchToken)) return flat.data.matchToken.Trim();
            if (!string.IsNullOrEmpty(flat?.data?.token)) return flat.data.token.Trim();
        }
        catch { }

        string lower = response.ToLowerInvariant();
        foreach (string key in new[] { "matchtoken", "match_token", "token" })
        {
            int idx = lower.IndexOf("\"" + key + "\"", StringComparison.Ordinal);
            if (idx < 0) continue;
            int colon = response.IndexOf(':', idx);
            if (colon < 0) continue;
            int q1 = response.IndexOf('"', colon + 1);
            if (q1 < 0) continue;
            int q2 = response.IndexOf('"', q1 + 1);
            if (q2 <= q1) continue;
            string val = response.Substring(q1 + 1, q2 - q1 - 1).Trim();
            if (!string.IsNullOrEmpty(val)) return val;
        }
        return null;
    }

    /// <summary>
    /// Reports winner; backend should mark match finished, settle coins, and remove both players from the joinable lobby
    /// (e.g. empty <c>players</c> or status <c>completed</c>) so new joins are not blocked by "Match is full".
    /// </summary>
    public static async Task<bool> SubmitMatchResult1v1(
        string matchId,
        string winnerUserId,
        string loserUserId = null,
        Action<string> onError = null)
    {
        if (string.IsNullOrEmpty(matchId) || string.IsNullOrEmpty(winnerUserId)) return false;
        string url = ApiConfig.MatchSubmitResult(matchId);
        try
        {
            string matchToken = await RequestMatchToken1v1(matchId, onError);
            var body = new MatchResultSubmitRequest
            {
                winnerId = winnerUserId,
                loserId = loserUserId,
                status = "completed",
                matchToken = matchToken
            };
            string json = JsonUtility.ToJson(body);
            TrucoRulesScenarioLog.Backend("POST /result attempt",
                "url=" + url + " body=" + json
                + " secret=" + HttpApiClient.HasGameSecretConfigured()
                + " hasToken=" + !string.IsNullOrEmpty(matchToken));
            string response = await HttpApiClient.PostAsync(url, json, requireGameSecret: true, matchToken: matchToken);
            TrucoRulesScenarioLog.Backend("POST /result OK",
                "match=" + matchId + " winner=" + winnerUserId + "; response received");
            Debug.Log("[ApiController] - match result reported: " + matchId);
            return true;
        }
        catch (Exception ex)
        {
            onError?.Invoke(ex.Message);
            TrucoRulesScenarioLog.BackendFail("POST /result",
                "match=" + matchId + " winner=" + winnerUserId + " err=" + ex.Message);
            Debug.LogWarning("[ApiController] - SubmitMatchResult1v1: " + ex.GetType().Name);
            return false;
        }
    }

    /// <summary>
    /// Notifies server this user left the match (early quit, scene unload, etc.). Requires <c>POST …/matches/:id/leave</c> on API.
    /// Fails quietly if route is missing so older servers keep working.
    /// </summary>
    public static async System.Threading.Tasks.Task<bool> TryNotifyPlayerLeftMatch1v1(
        string matchId, bool acceptAlreadyClosed = true)
    {
        if (string.IsNullOrEmpty(matchId)) return false;
        try
        {
            string receipt = await HttpApiClient.PostAsync(ApiConfig.MatchPlayerLeave(matchId), "{}");
            if (TrucoServerAcknowledgement.RefundConfirmed(receipt, matchId))
                SettleEntryRefund(matchId);
            TrucoDebugLog.Log(TrucoDebugLog.Category.Api, "match leave notified: " + matchId);
            return true;
        }
        catch (Exception ex)
        {
            if (acceptAlreadyClosed && IsBenignLeaveMatchError(ex.Message))
            {
                TrucoDebugLog.Log(TrucoDebugLog.Category.Api,
                    "match leave benign (treat OK): " + matchId + " — " + ex.Message);
                return true;
            }
            TrucoRulesScenarioLog.BackendFail("POST /leave", "match=" + matchId + " err=" + ex.GetType().Name);
            Debug.LogWarning("[ApiController] - TryNotifyPlayerLeftMatch1v1: " + ex.GetType().Name);
            return false;
        }
    }

    static bool IsBenignLeaveMatchError(string msg)
    {
        if (string.IsNullOrEmpty(msg)) return false;
        string m = msg.ToLowerInvariant();
        return m.Contains("already left") || m.Contains("already removed")
               || m.Contains("not a participant") || m.Contains("not in match")
               || m.Contains("not in this match") || m.Contains("no longer")
               || m.Contains("not found") || m.Contains("cancelled") || m.Contains("canceled");
    }

    static bool WalletGainedAtLeast(int balBefore, int balAfter, int minGain)
    {
        if (balBefore < 0 || balAfter < 0) return false;
        if (minGain <= 0) return balAfter > balBefore;
        return balAfter >= balBefore + minGain;
    }

    public struct LobbyPurgeResult
    {
        public int attempted;
        public int succeeded;
        public int failed;
        public int mineStillVisible;
    }

    static bool NeedsMatchHydration(Player1v1Match m) =>
        m != null && (m.players == null || m.players.Length == 0)
                  && string.IsNullOrEmpty(m.createdBy) && string.IsNullOrEmpty(m.hostId);

    static async System.Threading.Tasks.Task<Player1v1Match> ResolveMatchForPurgeAsync(Player1v1Match m)
    {
        if (m == null || !NeedsMatchHydration(m)) return m;
        var full = await GetMatch1v1(m._id);
        return full ?? m;
    }

    static async System.Threading.Tasks.Task<bool> TryEndMatch1v1Bool(string matchId)
    {
        if (string.IsNullOrEmpty(matchId)) return false;
        try
        {
            await HttpApiClient.PostAsync(ApiConfig.MatchEnd(matchId), "{}");
            TrucoDebugLog.Log(TrucoDebugLog.Category.Api, "match end requested: " + matchId);
            return true;
        }
        catch (Exception ex)
        {
            TrucoDebugLog.Warn(TrucoDebugLog.Category.Api, "TryEndMatch1v1: " + ex.GetType().Name);
            return false;
        }
    }

    static async System.Threading.Tasks.Task<bool> TryCloseLobbyMatchForUserAsync(Player1v1Match m, string userId)
    {
        if (m == null || string.IsNullOrEmpty(m._id) || string.IsNullOrEmpty(userId)) return false;
        if (!m.IsCurrentUserHostOfRoom() && !OneVsOneLobbyFlowRules.MatchBelongsToUser(m, userId)) return false;
        return await CancelPreGameMatch1v1(m._id, m.GetEntryStake());
    }

    /// <summary>
    /// Asks the backend to END/close the match so the room disappears from the joinable list.
    /// Route is read from the central SO (key=MatchEnd). Until the backend dev provides it, this
    /// fails quietly (the client also reports the result via <see cref="SubmitMatchResult1v1"/>).
    /// </summary>
    public static async System.Threading.Tasks.Task TryEndMatch1v1(string matchId)
    {
        if (string.IsNullOrEmpty(matchId)) return;
        try
        {
            await HttpApiClient.PostAsync(ApiConfig.MatchEnd(matchId), "{}");
            Debug.Log("[ApiController] - match end requested: " + matchId);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[ApiController] - TryEndMatch1v1 (set MatchEnd path in TrucoApiEndpoints when backend is ready): " + ex.GetType().Name);
        }
    }

    public static async System.Threading.Tasks.Task<int> LeaveAllMyActiveLobbyMatchesAsync(
        string exceptMatchId = null)
    {
        var result = await PurgeAllMyLobbyMatchesAsync(exceptMatchId);
        return result.succeeded;
    }

    /// <summary>POST /leave (and host fallbacks) on every lobby row tied to the logged-in user.</summary>
    public static async System.Threading.Tasks.Task<LobbyPurgeResult> PurgeAllMyLobbyMatchesAsync(
        string exceptMatchId = null)
    {
        var result = new LobbyPurgeResult();
        if (!await EnsureSessionUserLoadedAsync()) return result;
        string uid = GetSessionUser?.Data?._id;
        if (string.IsNullOrEmpty(uid)) return result;

        // Always settle the persisted unused-room debts first — Photon (or the backend cleanup job)
        // may have already closed those rows so they no longer appear in GET /matches at all.
        int pendingBefore = TrucoPendingRefundStore.All().Count;
        if (pendingBefore > 0)
        {
            result.attempted += pendingBefore;
            int reclaimed = await DrainPendingEntryRefundsAsync(exceptMatchId);
            result.succeeded += reclaimed;
            result.failed += Mathf.Max(0, pendingBefore - reclaimed);
        }

        var list = await FetchPlayer1v1MatchList();
        if (list == null || list.Count == 0) return result;

        for (int i = 0; i < list.Count; i++)
        {
            var m = list[i];
            if (m == null || string.IsNullOrEmpty(m._id)) continue;
            if (!string.IsNullOrEmpty(exceptMatchId) && m._id == exceptMatchId) continue;
            if (!m.IsLobbyLikeStatus()) continue;

            if (OneVsOneLobbyFlowRules.MatchBelongsToUser(m, uid))
            {
                result.attempted++;
                TrucoDebugLog.Log(TrucoDebugLog.Category.Api, "Purge my lobby match=" + m._id);
                if (await TryCloseLobbyMatchForUserAsync(m, uid))
                    result.succeeded++;
                else
                    result.failed++;
                await System.Threading.Tasks.Task.Delay(100);
                continue;
            }

            var resolved = await ResolveMatchForPurgeAsync(m);
            if (!OneVsOneLobbyFlowRules.MatchBelongsToUser(resolved, uid)) continue;

            result.attempted++;
            TrucoDebugLog.Log(TrucoDebugLog.Category.Api, "Purge lobby match (hydrated)=" + m._id);
            if (await TryCloseLobbyMatchForUserAsync(resolved, uid))
                result.succeeded++;
            else
                result.failed++;
            await System.Threading.Tasks.Task.Delay(100);
        }

        if (result.attempted > 0)
            await GetCurrentUserProfile();

        var after = await FetchPlayer1v1MatchList();
        if (after != null)
        {
            for (int i = 0; i < after.Count; i++)
            {
                var m = after[i];
                if (m == null || !m.IsLobbyLikeStatus()) continue;
                var resolved = await ResolveMatchForPurgeAsync(m);
                if (OneVsOneLobbyFlowRules.MatchBelongsToUser(resolved, uid))
                    result.mineStillVisible++;
            }
        }

        TrucoDebugLog.Log(TrucoDebugLog.Category.Lobby,
            "Bulk purge finished attempted=" + result.attempted + " ok=" + result.succeeded +
            " failed=" + result.failed + " mineStillVisible=" + result.mineStillVisible);
        return result;
    }

    /// <summary>Admin/dev: force-close every lobby-like match visible on the dashboard.</summary>
    public static async System.Threading.Tasks.Task<int> AdminForceCloseAllLobbyMatchesAsync(
        System.Action<string> onError = null)
    {
        var list = await FetchLiveActiveMatchesForDashboard();
        if (list == null || list.Count == 0) return 0;
        int closed = 0;
        for (int i = 0; i < list.Count; i++)
        {
            var m = list[i];
            if (m == null || string.IsNullOrEmpty(m._id)) continue;
            if (!m.IsLobbyLikeStatus()) continue;
            TrucoDebugLog.Log(TrucoDebugLog.Category.Api, "Admin force-close match=" + m._id);
            if (await AdminForceCloseMatch1v1(m._id, onError))
                closed++;
            await System.Threading.Tasks.Task.Delay(80);
        }
        TrucoDebugLog.Log(TrucoDebugLog.Category.Lobby, "Admin force-close finished: " + closed + " matches");
        return closed;
    }

    public static async Task<bool> AdminForceCloseMatch1v1(string matchId, Action<string> onError = null)
    {
        if (string.IsNullOrEmpty(matchId)) return false;
        try
        {
            if (!await CheckUserAdmin()) return false;
            string response = await HttpApiClient.PostAsync(ApiConfig.AdminForceCloseMatch(matchId), "{}");
            bool confirmed = TrucoServerAcknowledgement.MatchClosureConfirmed(response, matchId);
            if (!confirmed) onError?.Invoke("El servidor no confirmó el cierre y la devolución de entradas.");
            return confirmed;
        }
        catch (Exception ex)
        {
            onError?.Invoke(ex.Message);
            return false;
        }
    }

    #endregion
}
