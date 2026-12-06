using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using MH.Multiplayer;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

/// <summary>
/// Versioned tournament contract (schemaVersion 1). The backend is the only authority for registration,
/// pairings, results and money. The client reads its snapshots tolerantly: a snapshot that can be
/// displayed is never rejected because of a cross-field detail the client does not own (seat numbers,
/// refund history, wallet revision). Rejecting those left real players stuck on
/// "No se pudieron confirmar las reglas" and "Confirmando estado".
/// </summary>
public static class TrucoTournamentService
{
    [Serializable] public sealed class Participant
    {
        public string playerId, name, registrationId, status;
        public int position;
        public bool entryPaid;
    }
    [Serializable] public sealed class Match
    {
        public string matchId, roomName, firstPlayerId, secondPlayerId, winnerId, status;
        public int round, index;
    }
    [Serializable] public sealed class Assignment
    {
        public string matchId, roomName;
        public int round, index;
        public List<string> playerIds;
    }
    [Serializable] public sealed class Payout
    {
        public string status, currency, payoutId, championId;
        public int? amount;
    }
    [Serializable] public sealed class Refund
    {
        public string playerId, status, refundId, _id, registrationId;
        public int amount;
    }
    [Serializable] public sealed class Wallet { public int available, held; public long revision; }
    [Serializable] public sealed class Snapshot
    {
        public string tournamentId, name, status, localStatus;
        public long revision;
        public int maxPlayers, targetScore, entryFee, advertisedPrize;
        public bool withFlor;
        public int? registeredPlayerCount;
        public List<Participant> participants;
        public List<Match> matches;
        public Assignment localAssignment;
        [JsonIgnore] public Assignment PlayableAssignment { get; internal set; }
        public Payout payout;
        public List<Refund> refunds;
        public Wallet wallet;
    }
    [Serializable] public sealed class Mutation
    {
        public string idempotencyKey, matchId, winnerId, reason;
        public long expectedRevision;
        public int? localScore, opponentScore, handRound;
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public string password;
    }

    static readonly HashSet<string> States = new HashSet<string> { "registration", "starting", "playing", "completed", "cancelled", "reconciliation_required" };
    static readonly HashSet<string> LocalStates = new HashSet<string> { "not_registered", "registered", "waiting", "playing", "eliminated", "withdrawn", "champion" };
    static readonly HashSet<string> MatchStates = new HashSet<string> { "waiting", "ready", "playing", "finished", "cancelled" };
    /// <summary>Server error codes that mean "this write can never succeed as sent"; retrying is pointless.</summary>
    static readonly HashSet<string> FinalConflictCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "TOURNAMENT_FULL", "INSUFFICIENT_BALANCE", "WALLET_FROZEN", "ALREADY_STARTED", "TOURNAMENT_STARTED", "INVALID_PASSWORD" };
    static string LocalId => ApiController.GetSessionUser?.Data?._id;

    // Private tournament passwords validated by the card, consumed by the next join of that tournament.
    static readonly Dictionary<string, string> JoinPasswords = new Dictionary<string, string>(StringComparer.Ordinal);
    public static void SetJoinPassword(string tournamentId, string password)
    {
        if (string.IsNullOrWhiteSpace(tournamentId)) return;
        if (string.IsNullOrEmpty(password)) JoinPasswords.Remove(tournamentId);
        else JoinPasswords[tournamentId] = password;
    }

    static string Route(string key, string tournamentId)
    {
        if (string.IsNullOrWhiteSpace(tournamentId)) throw new InvalidOperationException("Identificador de torneo inválido.");
        var route = ApiConfig.Custom(key, Uri.EscapeDataString(tournamentId));
        if (string.IsNullOrWhiteSpace(route)) throw new InvalidOperationException("El servicio de torneos todavía no está configurado.");
        return route;
    }
    public static async Task<Snapshot> Get(string tournamentId, Snapshot previous = null) =>
        ReadServiceReceipt("snapshot", await HttpApiClient.GetAsync(Route("TournamentSnapshot", tournamentId)), tournamentId, previous);

    // ───────────────────────── Roster helpers ─────────────────────────

    public static bool IsActive(Participant p) => p != null && !string.IsNullOrWhiteSpace(p.playerId) && p.status != "withdrawn";

    /// <summary>One row per player that still holds a seat (withdrawn rows and duplicates removed).</summary>
    public static List<Participant> ActiveParticipants(Snapshot snapshot) => snapshot?.participants == null ? new List<Participant>()
        : snapshot.participants.Where(IsActive).GroupBy(p => p.playerId, StringComparer.Ordinal).Select(g => g.Last()).ToList();

    /// <summary>Seats taken in the lobby: paid, not withdrawn. Matches the backend registeredPlayerCount.</summary>
    public static int RegisteredCount(Snapshot snapshot)
    {
        if (snapshot == null) return 0;
        int counted = ActiveParticipants(snapshot).Count(p => p.entryPaid);
        // Prefer the server's own count during registration; it already excludes withdrawn players.
        if (snapshot.status == "registration" && snapshot.registeredPlayerCount is int server && server >= 0) return Math.Min(server, snapshot.maxPlayers);
        return Math.Min(counted, Math.Max(snapshot.maxPlayers, 0));
    }

    public static bool IsFull(Snapshot snapshot) => snapshot != null && RegisteredCount(snapshot) >= snapshot.maxPlayers;

    static Participant Entry(Snapshot snapshot, string playerId) => string.IsNullOrWhiteSpace(playerId) ? null
        : snapshot?.participants?.LastOrDefault(p => IsActive(p) && p.playerId == playerId);

    // Eliminated rows can arrive without a name; remember every name the server has shown for a player.
    static readonly Dictionary<string, string> KnownNames = new Dictionary<string, string>(StringComparer.Ordinal);
    static string NameOf(Snapshot snapshot, string playerId)
    {
        if (string.IsNullOrEmpty(playerId)) return "Jugador";
        string name = snapshot?.participants?.LastOrDefault(p => p != null && p.playerId == playerId && !string.IsNullOrWhiteSpace(p.name))?.name;
        if (!string.IsNullOrWhiteSpace(name)) { KnownNames[playerId] = name; return name; }
        return KnownNames.TryGetValue(playerId, out name) ? name : "Jugador";
    }

    /// <summary>Display-only compatibility DTO; advertisedPrize never represents a paid receipt.</summary>
    public static Tournament ToLegacyTournament(Snapshot snapshot)
    {
        User UserFor(string id) => string.IsNullOrEmpty(id) ? null : new User { _id = id, username = NameOf(snapshot, id),
            status = snapshot.participants.LastOrDefault(p => p?.playerId == id)?.status };
        var final = FinalMatch(snapshot);
        return new Tournament { _id = snapshot.tournamentId, name = snapshot.name, status = snapshot.status,
            entryFee = snapshot.entryFee, maxPlayers = snapshot.maxPlayers, withFlor = snapshot.withFlor, targetScore = snapshot.targetScore, rulesConfirmed = true,
            prizePool = snapshot.advertisedPrize, registeredPlayerCount = RegisteredCount(snapshot),
            participants = ActiveParticipants(snapshot).Where(p => p.entryPaid).Select(p => UserFor(p.playerId)).ToList(),
            champion = snapshot.status == "completed" && final?.status == "finished" && !string.IsNullOrEmpty(final.winnerId)
                ? new List<User> { UserFor(final.winnerId) } : new List<User>(),
            matches = snapshot.matches.Where(m => !string.IsNullOrEmpty(m.matchId)).Select(m => new match {
                _id = m.matchId, status = m.status,
                players = new[] { m.firstPlayerId, m.secondPlayerId }.Where(id => !string.IsNullOrEmpty(id)).Select(UserFor).ToList(),
                winner = m.status == "finished" ? UserFor(m.winnerId) : null }).ToList() };
    }

    public static int FinalRound(int maxPlayers) => maxPlayers == 8 ? 2 : 1;
    public static Match FinalMatch(Snapshot snapshot) =>
        snapshot?.matches?.FirstOrDefault(m => m != null && m.round == FinalRound(snapshot.maxPlayers) && m.index == 0);

    // ───────────────────────── Writes ─────────────────────────

    public static Task<Snapshot> Join(Snapshot snapshot) => Mutate("TournamentJoin", "join", snapshot);
    public static Task<Snapshot> Start(Snapshot snapshot)
    {
        if (!CanStart(snapshot)) throw new InvalidOperationException("Todavía faltan inscripciones confirmadas para iniciar el torneo.");
        return Mutate("TournamentStart", "start", snapshot);
    }

    public static bool HasConfirmedEntry(Snapshot snapshot, string playerId) => !string.IsNullOrWhiteSpace(playerId)
        && snapshot?.localStatus != "not_registered" && snapshot?.localStatus != "withdrawn"
        && Entry(snapshot, playerId)?.entryPaid == true;

    /// <summary>The lobby is full of paid, still-registered players and this caller holds one of the seats.</summary>
    public static bool CanStart(Snapshot snapshot) => snapshot?.status == "registration"
        && (snapshot.maxPlayers == 4 || snapshot.maxPlayers == 8)
        && (snapshot.localStatus == "registered" || snapshot.localStatus == "waiting")
        && HasConfirmedEntry(snapshot, LocalIdOrNull(snapshot))
        && ActiveParticipants(snapshot).Count(p => p.entryPaid && (p.status == "registered" || string.IsNullOrEmpty(p.status))) == snapshot.maxPlayers;

    // Tests and editor tools call CanStart without a signed-in session; fall back to the snapshot's own view.
    static string LocalIdOrNull(Snapshot snapshot) => !string.IsNullOrEmpty(LocalId) ? LocalId
        : snapshot?.localAssignment?.playerIds?.FirstOrDefault() ?? ActiveParticipants(snapshot).FirstOrDefault()?.playerId;

    /// <summary>Every opening table of the bracket has been published with its two players.</summary>
    public static bool HasCompleteOpeningRound(Snapshot snapshot)
    {
        if (snapshot?.matches == null || (snapshot.maxPlayers != 4 && snapshot.maxPlayers != 8)) return false;
        var opening = snapshot.matches.Where(m => m != null && m.round == 0
            && !string.IsNullOrWhiteSpace(m.matchId) && !string.IsNullOrWhiteSpace(m.firstPlayerId) && !string.IsNullOrWhiteSpace(m.secondPlayerId)
            && m.status != "waiting").Select(m => m.index).Distinct().Count();
        return opening == snapshot.maxPlayers / 2;
    }
    public static Task<Snapshot> Leave(Snapshot snapshot, string reason = "player_leave") =>
        Mutate("TournamentLeave", "leave", snapshot, reason: reason);
    public static Task<Snapshot> Reconcile(Snapshot snapshot, string reason, string matchId = null) =>
        Mutate("TournamentReconcile", "reconcile", snapshot, matchId, reason: reason);
    public static Task<Snapshot> FinalizeMatch(Snapshot snapshot, string matchId, string winnerId,
        string reason = "score", int? localScore = null, int? opponentScore = null, int? handRound = null) =>
        Mutate("TournamentFinalizeMatch", "finalize-match", snapshot, matchId, winnerId, reason, localScore, opponentScore, handRound);
    public static Task<Snapshot> Finalize(Snapshot snapshot) => Mutate("TournamentFinalize", "finalize", snapshot);

    /// <summary>True when a fresh server read shows the write's effect already happened.</summary>
    static bool AlreadyApplied(string operation, Snapshot current, string matchId, string localId)
    {
        switch (operation)
        {
            case "join": return HasConfirmedEntry(current, localId);
            case "leave": return current.localStatus == "not_registered" || current.localStatus == "withdrawn" || current.status == "cancelled";
            case "start": return current.status != "registration";
            case "finalize-match": return current.matches.Any(m => m.matchId == matchId && m.status == "finished");
            case "finalize": return current.status == "completed";
            default: return false;
        }
    }

    static async Task<Snapshot> Mutate(string route, string operation, Snapshot snapshot, string matchId = null,
        string winnerId = null, string reason = null, int? localScore = null, int? opponentScore = null, int? handRound = null,
        bool isRetry = false)
    {
        string localId = LocalId;
        if (snapshot == null || string.IsNullOrEmpty(localId)) throw new InvalidOperationException("No se pudo verificar la sesión del torneo.");
        string tournamentId = snapshot.tournamentId;
        // A join is always a new user decision made on a fresh read. Re-sending an older join body
        // carried a stale expectedRevision that the server rejected with 409 forever.
        if (operation == "join" && !isRetry) ForgetOperation(tournamentId, operation, matchId);

        var key = OperationKey(tournamentId, operation, matchId);
        var body = new Mutation { idempotencyKey = key, expectedRevision = snapshot.revision, matchId = matchId,
            winnerId = winnerId, reason = reason, localScore = localScore, opponentScore = opponentScore, handRound = handRound,
            password = operation == "join" && JoinPasswords.TryGetValue(tournamentId, out var pass) ? pass : null };
        string storage = KeyName(tournamentId, operation, matchId) + "_body";
        string jsonBody = PlayerPrefs.GetString(storage, "");
        Mutation original = null;
        if (jsonBody.Length > 0)
        {
            try { original = JsonConvert.DeserializeObject<Mutation>(jsonBody); } catch (JsonException) { original = null; }
            // A stored retry body for different data is obsolete; replace it instead of blocking the player.
            if (original == null || original.idempotencyKey != key || original.matchId != matchId || original.winnerId != winnerId || original.reason != reason)
            {
                ForgetOperation(tournamentId, operation, matchId);
                key = OperationKey(tournamentId, operation, matchId);
                body.idempotencyKey = key;
                jsonBody = "";
            }
        }
        if (jsonBody.Length == 0) { jsonBody = JsonConvert.SerializeObject(body); PlayerPrefs.SetString(storage, jsonBody); PlayerPrefs.Save(); }

        string response;
        try { response = await HttpApiClient.PostAsync(Route(route, tournamentId), jsonBody); }
        catch (HttpApiClient.RequestException exception) when (exception.IsDefiniteRejection)
        {
            // The server refused the write; the next attempt must use a fresh key and revision.
            ForgetOperation(tournamentId, operation, matchId);
            throw;
        }
        catch (HttpApiClient.RequestException exception) when (exception.StatusCode == 409)
        {
            // 409 = the write was NOT applied (stale expectedRevision, full lobby, wrong state...).
            // Read the real state: if the effect is already there, we are done; otherwise retry once fresh.
            ForgetOperation(tournamentId, operation, matchId);
            var current = await Get(tournamentId);
            TrucoDebugLog.Warn(TrucoDebugLog.Category.Api,
                $"Tournament {operation} conflict code={exception.Code ?? "none"} sentRevision={snapshot.revision} serverRevision={current.revision} status={current.status}.");
            if (AlreadyApplied(operation, current, matchId, localId)) return current;
            if (operation == "start") return current; // the poller retries start while the lobby is full
            if (isRetry || FinalConflictCodes.Contains(exception.Code ?? "")) throw;
            if (operation == "join" && (current.status != "registration" || IsFull(current))) throw;
            if (operation == "leave" && current.status != "registration") throw;
            return await Mutate(route, operation, current, matchId, winnerId, reason, localScore, opponentScore, handRound, isRetry: true);
        }

        Snapshot result = ReadServiceReceipt(operation, response, tournamentId, null, key);
        // A replayed receipt may be older than what we already know; always continue from the newest state.
        if (result.revision < snapshot.revision) result = await Get(tournamentId);

        if (operation == "join")
        {
            JoinPasswords.Remove(tournamentId);
            ForgetOperation(tournamentId, "join", null);
            ForgetOperation(tournamentId, "leave", null);
        }
        if (operation == "reconcile") ForgetOperation(tournamentId, operation, matchId);
        if (operation == "leave" && AlreadyApplied("leave", result, null, localId))
        {
            ForgetOperation(tournamentId, "join", null);
            ForgetOperation(tournamentId, "leave", null);
        }
        return result;
    }

    public static bool CanRegisterAfterReplayedExit(Snapshot receipt, Snapshot current, string playerId) =>
        receipt != null && current != null && !string.IsNullOrEmpty(playerId)
        && receipt.tournamentId == current.tournamentId && current.revision > receipt.revision
        && current.status == "registration" && (current.localStatus == "not_registered" || current.localStatus == "withdrawn")
        && receipt.participants.Any(p => p.playerId == playerId && p.entryPaid && p.status == "registered")
        && !current.participants.Any(p => p.playerId == playerId && p.status != "withdrawn");

    static Snapshot ReadServiceReceipt(string operation, string response, string tournamentId, Snapshot previous, string key = null)
    {
        try
        {
            var snapshot = ReadReceipt(response, tournamentId, LocalId, previous, key);
            if (previous == null || snapshot.revision != previous.revision || key != null)
                TrucoDebugLog.Log(TrucoDebugLog.Category.Api,
                    $"Tournament {operation} confirmed state={snapshot.status} local={snapshot.localStatus} revision={snapshot.revision} " +
                    $"seats={RegisteredCount(snapshot)}/{snapshot.maxPlayers} assigned={snapshot.PlayableAssignment?.roomName ?? "none"}.");
            return snapshot;
        }
        catch (InvalidOperationException exception)
        {
            TrucoDebugLog.Warn(TrucoDebugLog.Category.Api,
                $"Tournament {operation} response did not validate against contract v1 ({exception.InnerException?.Message ?? exception.Message}).");
            throw;
        }
    }

    static string KeyName(string tournamentId, string operation, string subject)
    {
        using (var sha = SHA256.Create())
            return "truco_tournament_operation_v1_" + BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(
                LocalId + ":" + tournamentId + ":" + operation + ":" + subject))).Replace("-", "");
    }
    static string OperationKey(string tournamentId, string operation, string subject)
    {
        string name = KeyName(tournamentId, operation, subject), key = PlayerPrefs.GetString(name, "");
        if (key.Length == 0) { key = Guid.NewGuid().ToString("N"); PlayerPrefs.SetString(name, key); PlayerPrefs.Save(); }
        return key;
    }
    static void ForgetOperation(string tournamentId, string operation, string subject)
    {
        string key = KeyName(tournamentId, operation, subject);
        PlayerPrefs.DeleteKey(key); PlayerPrefs.DeleteKey(key + "_body"); PlayerPrefs.Save();
    }

    // ───────────────────────── Reading ─────────────────────────

    public static Snapshot ReadReceipt(string json, string expectedTournament, string localPlayerId,
        Snapshot previous = null, string idempotencyKey = null)
    {
        try
        {
            var root = JsonConvert.DeserializeObject<JObject>(json, new JsonSerializerSettings { DateParseHandling = DateParseHandling.None });
            if (root == null) throw new InvalidOperationException("Expected a JSON object");
            var data = root["data"] as JObject;
            var raw = data?["snapshot"] as JObject;
            if (root["success"]?.Type != JTokenType.Boolean || !root["success"].Value<bool>()
                || root["ok"]?.Type == JTokenType.Boolean && !root["ok"].Value<bool>())
                throw new InvalidOperationException("Expected success=true");
            if (data?["schemaVersion"]?.Type != JTokenType.Integer || data["schemaVersion"].Value<int>() != 1)
                throw new InvalidOperationException("Expected data.schemaVersion=1");
            if (raw == null) throw new InvalidOperationException("Missing data.snapshot");
            foreach (string field in new[] { "revision", "maxPlayers", "entryFee" })
                RequireType(raw, field, JTokenType.Integer, "snapshot");
            RequireType(raw, "withFlor", JTokenType.Boolean, "snapshot");
            foreach (string field in new[] { "participants", "matches" })
                RequireType(raw, field, JTokenType.Array, "snapshot");
            // A write receipt that names a different operation key belongs to another request.
            string echoed = data["idempotencyKey"]?.Type == JTokenType.String ? (string)data["idempotencyKey"] : null;
            if (idempotencyKey != null && echoed != null && echoed != idempotencyKey)
                throw new InvalidOperationException("Missing or mismatched idempotency receipt");
            // Drop non-object rows instead of rejecting the whole tournament.
            foreach (string field in new[] { "participants", "matches", "refunds" })
                if (raw[field] is JArray rows)
                    raw[field] = new JArray(rows.Where(row => row is JObject));
            if (raw["wallet"] != null && raw["wallet"].Type != JTokenType.Object) raw.Remove("wallet");
            if (raw["payout"] != null && raw["payout"].Type != JTokenType.Object) raw.Remove("payout");
            if (raw["localAssignment"] != null && raw["localAssignment"].Type != JTokenType.Object) raw.Remove("localAssignment");
            var snapshot = raw.ToObject<Snapshot>();
            Validate(snapshot, expectedTournament, localPlayerId, previous);
            return snapshot;
        }
        catch (Exception exception) when (exception is JsonException || exception is InvalidOperationException
            || exception is ArgumentException || exception is OverflowException || exception is FormatException)
        {
            string reason = exception is InvalidOperationException ? exception.Message : "Malformed JSON or field value: " + exception.Message;
            throw new InvalidOperationException("El servidor no confirmó un estado de torneo válido.", new InvalidOperationException(reason));
        }
    }

    static void RequireType(JObject value, string field, JTokenType expected, string path)
    {
        var actual = value[field]?.Type;
        if (actual != expected)
            throw new InvalidOperationException($"{path}.{field}: expected {expected}, received {actual?.ToString() ?? "missing"}");
    }

    /// <summary>
    /// Normalizes a snapshot in place. Throws only when the snapshot cannot be used at all
    /// (other tournament, unknown lifecycle, unsupported size). Everything else is cleaned up.
    /// </summary>
    public static void Validate(Snapshot value, string tournamentId, string localPlayerId, Snapshot previous = null)
    {
        if (value == null || string.IsNullOrWhiteSpace(value.tournamentId) || value.tournamentId != tournamentId)
            throw new InvalidOperationException("Foreign tournament snapshot");
        value.status = SessionTournament.NormalizeStatus(value.status);
        if (value.status == "active") value.status = "playing";
        if (!States.Contains(value.status ?? "")) throw new InvalidOperationException("Unknown tournament status " + (value.status ?? "missing"));
        if (value.maxPlayers != 4 && value.maxPlayers != 8) throw new InvalidOperationException("Unsupported tournament size " + value.maxPlayers);
        if (value.revision < 0) throw new InvalidOperationException("Negative tournament revision");
        if (previous != null && previous.tournamentId != value.tournamentId) throw new InvalidOperationException("Foreign tournament snapshot");

        value.targetScore = TrucoMatchRules.NormalizeTargetScore(value.targetScore);
        value.entryFee = Math.Max(0, value.entryFee);
        value.advertisedPrize = Math.Max(0, value.advertisedPrize);
        value.participants = (value.participants ?? new List<Participant>()).Where(p => p != null && !string.IsNullOrWhiteSpace(p.playerId)).ToList();
        foreach (var p in value.participants) if (string.IsNullOrEmpty(p.status)) p.status = "registered";
        value.refunds = (value.refunds ?? new List<Refund>()).Where(r => r != null && !string.IsNullOrWhiteSpace(r.playerId)).ToList();
        value.wallet ??= new Wallet();

        if (!LocalStates.Contains(value.localStatus ?? ""))
            value.localStatus = Entry(value, localPlayerId) != null ? "registered" : "not_registered";

        // Keep one row per bracket slot inside the bracket's shape. The server row wins.
        int rounds = value.maxPlayers == 8 ? 3 : 2;
        var bySlot = new Dictionary<string, Match>();
        foreach (var match in value.matches ?? new List<Match>())
        {
            if (match == null || match.round < 0 || match.round >= rounds || match.index < 0
                || match.index >= value.maxPlayers / (1 << (match.round + 1))) continue;
            if (!MatchStates.Contains(match.status ?? "")) match.status = "waiting";
            if (match.status != "finished") match.winnerId = null;
            else if (match.winnerId != match.firstPlayerId && match.winnerId != match.secondPlayerId) match.status = "playing";
            if ((match.status == "ready" || match.status == "playing" || match.status == "finished")
                && !string.IsNullOrWhiteSpace(match.matchId) && string.IsNullOrWhiteSpace(match.roomName))
                match.roomName = TournamentBracketState.MatchRoomName(value.tournamentId, match.round, match.index);
            bySlot[match.round + ":" + match.index] = match;
        }
        value.matches = bySlot.Values.OrderBy(m => m.round).ThenBy(m => m.index).ToList();
        value.PlayableAssignment = ResolvePlayableAssignment(value, localPlayerId);
    }

    public static bool HasPaidPayout(Snapshot value)
    {
        var payout = value?.payout;
        var final = FinalMatch(value);
        return value?.status == "completed" && payout?.status == "paid" && payout.amount.HasValue && payout.amount.Value >= 0
            && final?.status == "finished" && !string.IsNullOrWhiteSpace(final.winnerId)
            && (string.IsNullOrEmpty(payout.championId) || payout.championId == final.winnerId);
    }

    /// <summary>Past refunded entries can coexist with the current entry's pending refund.</summary>
    public static Refund RefundForPlayer(Snapshot snapshot, string playerId)
    {
        var rows = snapshot?.refunds?.Where(r => r.playerId == playerId).ToList();
        if (rows == null || rows.Count == 0) return null;
        var pending = rows.FirstOrDefault(r => r.status == "pending");
        if (pending != null) return pending;
        var entry = snapshot.participants?.LastOrDefault(p => p.playerId == playerId);
        var linked = rows.LastOrDefault(r => !string.IsNullOrEmpty(r.registrationId) && r.registrationId == entry?.registrationId);
        if (linked != null) return linked;
        return rows.OrderBy(r => r._id ?? "", StringComparer.Ordinal).Last();
    }

    /// <summary>Bracket for display, built from the server's own table rows (never the other way round).</summary>
    public static TournamentBracketState ToBracket(Snapshot snapshot)
    {
        var state = new TournamentBracketState(snapshot.maxPlayers);
        // Seed opening slots from the seat order first, then let published tables override them.
        var seats = ActiveParticipants(snapshot).Where(p => p.position >= 0 && p.position < snapshot.maxPlayers)
            .GroupBy(p => p.position).Select(g => g.Last());
        foreach (var seat in seats)
        {
            var table = state.rounds[0][seat.position / 2];
            var slot = seat.position % 2 == 0 ? table.first : table.second;
            slot.playerId = seat.playerId; slot.playerName = seat.name;
        }
        foreach (var match in snapshot.matches.OrderBy(m => m.round).ThenBy(m => m.index))
        {
            if (match.round >= state.rounds.Count || match.index >= state.rounds[match.round].Count) continue;
            var target = state.rounds[match.round][match.index];
            if (!string.IsNullOrEmpty(match.firstPlayerId) || !string.IsNullOrEmpty(match.secondPlayerId))
            {
                target.first.playerId = match.firstPlayerId; target.first.playerName = NameOf(snapshot, match.firstPlayerId);
                target.second.playerId = match.secondPlayerId; target.second.playerName = NameOf(snapshot, match.secondPlayerId);
            }
            if (match.status == "finished" && !string.IsNullOrEmpty(match.winnerId))
            {
                target.winnerId = match.winnerId; target.winnerName = NameOf(snapshot, match.winnerId);
                target.first.eliminated = target.first.playerId != match.winnerId;
                target.second.eliminated = target.second.playerId != match.winnerId;
                if (match.round + 1 < state.rounds.Count)
                {
                    var parent = state.rounds[match.round + 1][match.index / 2];
                    var slot = match.index % 2 == 0 ? parent.first : parent.second;
                    // Only fill an empty slot; a published parent row (processed later) has the final say.
                    if (string.IsNullOrEmpty(slot.playerId)) { slot.playerId = match.winnerId; slot.playerName = target.winnerName; }
                }
            }
        }
        return state;
    }
    public static TournamentMatch AssignedTable(Snapshot snapshot)
    {
        var assignment = snapshot?.PlayableAssignment;
        if (assignment == null) return null;
        return new TournamentMatch { matchId = assignment.matchId, roomName = assignment.roomName, round = assignment.round,
            matchIndex = assignment.index, playerIds = new List<string>(assignment.playerIds),
            playerNames = assignment.playerIds.Select(id => NameOf(snapshot, id)).ToList() };
    }

    /// <summary>
    /// The one table this player must sit at now, taken from the server's match rows. Works the same
    /// for semifinals, quarterfinals (8 players) and the final, and for reconnects.
    /// </summary>
    static Assignment ResolvePlayableAssignment(Snapshot snapshot, string localPlayerId)
    {
        if (snapshot.status != "playing" || string.IsNullOrWhiteSpace(localPlayerId)
            || snapshot.localStatus == "eliminated" || snapshot.localStatus == "withdrawn" || snapshot.localStatus == "not_registered"
            || snapshot.localStatus == "champion" || !HasConfirmedEntry(snapshot, localPlayerId)) return null;

        bool Playable(Match m) => m != null && (m.status == "ready" || m.status == "playing")
            && !string.IsNullOrWhiteSpace(m.matchId) && !string.IsNullOrWhiteSpace(m.firstPlayerId) && !string.IsNullOrWhiteSpace(m.secondPlayerId)
            && m.firstPlayerId != m.secondPlayerId && (m.firstPlayerId == localPlayerId || m.secondPlayerId == localPlayerId);

        Match table = null;
        var hint = snapshot.localAssignment;
        if (hint != null)
            table = snapshot.matches.FirstOrDefault(m => Playable(m) && (m.matchId == hint.matchId || m.round == hint.round && m.index == hint.index));
        // Without (or with a stale) hint, the latest round that seats this player is the current one.
        table ??= snapshot.matches.Where(Playable).OrderByDescending(m => m.round).FirstOrDefault();
        if (table == null) return null;

        string opponent = table.firstPlayerId == localPlayerId ? table.secondPlayerId : table.firstPlayerId;
        // Never open a room for an opponent the server says has left; the server settles that table.
        if (snapshot.participants.Any(p => p.playerId == opponent && p.status == "withdrawn")
            && !snapshot.participants.Any(p => p.playerId == opponent && p.status != "withdrawn")) return null;

        return new Assignment { matchId = table.matchId, roomName = table.roomName, round = table.round, index = table.index,
            playerIds = new List<string> { table.firstPlayerId, table.secondPlayerId } };
    }
}
