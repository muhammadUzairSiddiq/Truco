using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

/// <summary>
/// Tournament contract v1. The backend is the authority: the client must accept every usable server snapshot
/// (rejecting them left players stuck on "Confirmando estado" / "No se pudieron confirmar las reglas"),
/// count only paid non-withdrawn seats, and seat each player at the table the server published for them.
/// </summary>
public sealed class TrucoTournamentContractTests
{
    [TestCase(403, true)] [TestCase(400, true)] [TestCase(408, false)]
    [TestCase(409, false)] [TestCase(500, false)] [TestCase(0, false)]
    public void RejectedRequestsAreDistinguishedFromUncertainWrites(long status, bool rejected)
    {
        Assert.AreEqual(rejected, new HttpApiClient.RequestException(status, null, "test").IsDefiniteRejection);
    }

    [TestCase("{\"error\":{\"code\":\"WALLET_FROZEN\",\"message\":\"Wallet is frozen\"}}")]
    [TestCase("{\"code\":\"WALLET_FROZEN\",\"message\":\"Wallet is frozen\"}")]
    [TestCase("{\"error\":\"WALLET_FROZEN\"}")]
    public void FrozenWalletCodeSurvivesErrorParsing(string json)
    {
        Assert.AreEqual("WALLET_FROZEN", HttpApiClient.ReadErrorCode(json));
    }

    [Test]
    public void MissingListRulesDoNotBecomeConfirmedDefaults()
    {
        var missing = ApiController.TryParseTournamentListJson("[{\"_id\":\"cup\"}]");
        Assert.IsFalse(missing[0].rulesConfirmed);
        var actual = ApiController.TryParseTournamentListJson("[{\"_id\":\"cup\",\"withFlor\":false,\"targetScore\":30}]");
        Assert.IsTrue(actual[0].rulesConfirmed);
        Assert.IsFalse(actual[0].withFlor);
        Assert.AreEqual(30, actual[0].targetScore);
    }

    [Test]
    public void StartRequiresAllEntriesPaidAndRegistered()
    {
        var value = Fixture(); value.status = "registration"; value.localStatus = "registered";
        Assert.IsTrue(MH.Multiplayer.MultiplayerController.CanStartTournament(value));
        value.participants[0].entryPaid = false;
        Assert.IsFalse(MH.Multiplayer.MultiplayerController.CanStartTournament(value));
        value.participants[0].entryPaid = true; value.participants[0].status = "withdrawn";
        Assert.IsFalse(MH.Multiplayer.MultiplayerController.CanStartTournament(value));
        value.participants.RemoveAt(0);
        Assert.IsFalse(MH.Multiplayer.MultiplayerController.CanStartTournament(value));
    }

    [Test]
    public void SeatNumbersFromTheServerNeverBlockAFullPaidLobby()
    {
        var value = Fixture();
        value.status = "registration";
        value.localStatus = "registered";
        // After leave/rejoin the server may reuse a seat number or registration id. Four paid players still start.
        value.participants[3].registrationId = value.participants[2].registrationId;
        value.participants[3].position = 2;
        Assert.DoesNotThrow(() => Parse(Receipt(value)));
        Assert.IsTrue(TrucoTournamentService.CanStart(value));
        // The same account twice is still one seat.
        value.participants[3].playerId = value.participants[2].playerId;
        Assert.IsFalse(TrucoTournamentService.CanStart(value));
    }

    [Test]
    public void WithdrawnPlayersAreNotCountedAsFilledSlots()
    {
        var value = Fixture();
        value.status = "registration"; value.localStatus = "registered"; value.localAssignment = null;
        foreach (var m in value.matches) { m.status = "waiting"; m.matchId = m.roomName = m.firstPlayerId = m.secondPlayerId = null; }
        value.participants[1].status = "withdrawn";
        value.participants[2].status = "withdrawn";
        value.participants.Add(new TrucoTournamentService.Participant { playerId = "p5", name = "Late", registrationId = "entry-5",
            position = 1, status = "registered", entryPaid = true });
        var parsed = Parse(Receipt(value));
        Assert.AreEqual(3, TrucoTournamentService.RegisteredCount(parsed));
        Assert.IsFalse(TrucoTournamentService.IsFull(parsed));
        Assert.IsFalse(TrucoTournamentService.CanStart(parsed));
        Assert.AreEqual(3, TrucoTournamentService.ToLegacyTournament(parsed).participants.Count);
    }

    [Test]
    public void ListUsesServerRegisteredCountAndIgnoresWithdrawnPlayers()
    {
        var rows = ApiController.TryParseTournamentListJson(
            "{\"success\":true,\"tournaments\":[" +
            "{\"_id\":\"a\",\"status\":\"registration\",\"maxPlayers\":4,\"registeredPlayerCount\":1,\"players\":[\"p0\",\"p1\",\"p2\",\"p3\"]}," +
            "{\"_id\":\"b\",\"status\":\"registration\",\"maxPlayers\":4,\"players\":[{\"_id\":\"p0\",\"status\":\"registered\"},{\"_id\":\"p1\",\"status\":\"withdrawn\"}]}]}");
        Assert.AreEqual(1, rows[0].RegisteredCount());
        Assert.AreEqual(1, rows[1].RegisteredCount());
        Assert.IsFalse(rows[1].HasPlayer("p1"));
    }

    [Test]
    public void AStartedTournamentWithFewerSeatsStillParsesSoTheCardCanExplainIt()
    {
        // "Nuevo 2" on prod: playing with only two of four seats. It must not surface as a rules error.
        var value = Fixture();
        value.localStatus = "not_registered"; value.localAssignment = null;
        value.participants.RemoveRange(2, 2);
        var parsed = TrucoTournamentService.ReadReceipt(Receipt(value).ToString(), "cup", "outsider");
        Assert.AreEqual("playing", parsed.status);
        Assert.IsNull(TrucoTournamentService.AssignedTable(parsed));
        Assert.IsFalse(TrucoTournamentService.HasConfirmedEntry(parsed, "outsider"));
        Assert.IsNotNull(TrucoTournamentService.ToBracket(parsed));
    }

    [Test]
    public void APublishedSemifinalSeatsItsPlayersAndAWithdrawnOpponentGetsNoRoom()
    {
        var snapshot = Fixture();
        var other = snapshot.matches.Single(m => m.round == 0 && m.index == 1);
        other.status = "waiting";
        other.matchId = other.roomName = other.firstPlayerId = other.secondPlayerId = null;
        var partial = Parse(Receipt(snapshot));
        Assert.IsFalse(TrucoTournamentService.HasCompleteOpeningRound(partial));
        Assert.AreEqual("m0-0", TrucoTournamentService.AssignedTable(partial)?.matchId);

        var complete = Fixture();
        complete.revision++;
        complete.status = "starting";
        var starting = Parse(Receipt(complete), partial);
        Assert.IsTrue(TrucoTournamentService.HasCompleteOpeningRound(starting));
        Assert.IsNull(TrucoTournamentService.AssignedTable(starting));
        complete.revision++;
        complete.status = "playing";
        var playing = Parse(Receipt(complete), starting);
        Assert.AreEqual("m0-0", TrucoTournamentService.AssignedTable(playing)?.matchId);

        complete.revision++;
        complete.participants[1].status = "withdrawn";
        var withdrawnOpponent = Parse(Receipt(complete), playing);
        Assert.IsNull(TrucoTournamentService.AssignedTable(withdrawnOpponent));
    }

    [Test]
    public void ServerPairingIsUsedEvenWhenItDiffersFromSeatOrder()
    {
        var value = Fixture();
        // Server paired p0 with p2 and p1 with p3.
        value.matches[0].secondPlayerId = "p2"; value.matches[1].firstPlayerId = "p1";
        value.localAssignment = null;
        var parsed = Parse(Receipt(value));
        var table = TrucoTournamentService.AssignedTable(parsed);
        Assert.AreEqual("m0-0", table.matchId);
        CollectionAssert.AreEquivalent(new[] { "p0", "p2" }, table.playerIds);
        Assert.AreEqual("p2", TrucoTournamentService.ToBracket(parsed).rounds[0][0].second.playerId);
    }

    [Test]
    public void EightPlayersProgressFromQuarterfinalsToSemifinalsToTheFinal()
    {
        var value = Fixture(8); value.localAssignment = null;
        Assert.AreEqual("m0-0", TrucoTournamentService.AssignedTable(Parse(Receipt(value)))?.matchId);

        // Quarterfinals finish; p0, p2, p4, p6 advance and the semifinals are published.
        value.revision = 2; value.localStatus = "waiting";
        for (int i = 0; i < 4; i++) { value.matches[i].status = "finished"; value.matches[i].winnerId = "p" + (2 * i); }
        var semi0 = value.matches.Single(m => m.round == 1 && m.index == 0);
        var semi1 = value.matches.Single(m => m.round == 1 && m.index == 1);
        Publish(semi0, "m1-0", 1, 0, "p0", "p2");
        Publish(semi1, "m1-1", 1, 1, "p4", "p6");
        var semis = Parse(Receipt(value));
        Assert.AreEqual("m1-0", TrucoTournamentService.AssignedTable(semis)?.matchId);
        Assert.AreEqual(1, TrucoTournamentService.AssignedTable(semis).round);

        // Both semifinals finish; the final is published in the server's own player order.
        value.revision = 3;
        semi0.status = semi1.status = "finished"; semi0.winnerId = "p0"; semi1.winnerId = "p6";
        Publish(value.matches.Single(m => m.round == 2), "m2-0", 2, 0, "p6", "p0");
        var finalView = Parse(Receipt(value));
        Assert.AreEqual("m2-0", TrucoTournamentService.AssignedTable(finalView)?.matchId);
        Assert.AreEqual("p0", TrucoTournamentService.ToBracket(finalView).rounds[1][0].winnerId);

        value.localStatus = "eliminated";
        Assert.IsNull(TrucoTournamentService.AssignedTable(
            TrucoTournamentService.ReadReceipt(Receipt(value).ToString(), "cup", "p2")));
    }

    static void Publish(TrucoTournamentService.Match match, string id, int round, int index, string first, string second)
    {
        match.matchId = id; match.roomName = TournamentBracketState.MatchRoomName("cup", round, index);
        match.status = "ready"; match.firstPlayerId = first; match.secondPlayerId = second;
    }

    [Test]
    public void PaidPlayerCanRecoverTheServerPublishedSeatWhenTheAssignmentFieldWasOmitted()
    {
        var snapshot = Fixture();
        var explicitSeat = Parse(Receipt(snapshot));
        snapshot.localAssignment = null;
        var recoveredSeat = Parse(Receipt(snapshot), explicitSeat);
        Assert.AreEqual("m0-0", TrucoTournamentService.AssignedTable(recoveredSeat)?.matchId);
        snapshot.localStatus = "not_registered";
        var outsider = TrucoTournamentService.ReadReceipt(Receipt(snapshot).ToString(), "cup", "outsider");
        Assert.IsNull(TrucoTournamentService.AssignedTable(outsider));
    }

    [Test]
    public void LiveListPlayersShapeKeepsRegisteredPlayersAbleToFindAStartedTournament()
    {
        var rows = ApiController.TryParseTournamentListJson(@"{""success"":true,""tournaments"":[
          {""_id"":""t"",""status"":""playing"",""players"":[{""_id"":""seat-0"",""username"":""One"",""email"":""private""},""seat-1"",{""id"":""seat-0""}]},
          {""_id"":""legacy"",""status"":""active"",""players"":[{""id"":""seat-1""}]},
          {""_id"":""ended"",""status"":""completed"",""players"":[{""id"":""seat-1""}]}]}");
        Assert.AreEqual(2, rows[0].participants.Count);
        Assert.IsNull(rows[0].participants[0].email);
        Assert.IsTrue(rows[0].HasPlayer("seat-1"));
        Assert.IsTrue(SessionTournament.IsBrowsable(rows[0], "seat-1"));
        Assert.IsTrue(SessionTournament.IsBrowsable(rows[1], "seat-1"));
        Assert.IsFalse(SessionTournament.IsBrowsable(rows[1], "other"));
        Assert.IsFalse(SessionTournament.IsBrowsable(rows[2], "seat-1"));
    }

    [Test]
    public void HistoricalResultsDoNotHideNewTournaments()
    {
        var rows = ApiController.TryParseTournamentListJson(@"{""success"":true,""tournaments"":[
          {""_id"":""new"",""name"":""TEST1"",""status"":""registration"",""withFlor"":true,""targetScore"":15,""players"":[],""champion"":null},
          {""_id"":""past"",""status"":""completed"",""champion"":{""_id"":""seat-0"",""username"":""Winner"",""email"":""private""},
            ""matches"":[""legacy-match"",{""_id"":""final"",""tournament"":""past"",""players"":[""seat-0"",{""_id"":""seat-1"",""username"":{}}],""winner"":""seat-0""}]},
          {""_id"":""other"",""champion"":[""seat-2"",{""id"":""seat-2""}]},
          null,
          {""_id"":""malformed"",""maxPlayers"":{}},
          {""_id"":""ongoing"",""status"":""playing"",""withFlor"":false,""targetScore"":30,""players"":[""seat-1""]}]}");

        CollectionAssert.AreEqual(new[] { "new", "past", "other", "ongoing" }, rows.Select(row => row._id));
        Assert.IsTrue(SessionTournament.IsBrowsable(rows[0], "seat-1"));
        Assert.AreEqual("TEST1", rows[0].name);
        Assert.IsTrue(rows[0].rulesConfirmed);
        Assert.IsTrue(rows[0].withFlor);
        Assert.AreEqual(15, rows[0].targetScore);
        Assert.AreEqual("Winner", rows[1].champion.Single().username);
        Assert.IsNull(rows[1].champion.Single().email);
        Assert.AreEqual("legacy-match", rows[1].matches[0]._id);
        Assert.AreEqual("past", rows[1].matches[1].tournament._id);
        Assert.AreEqual("seat-0", rows[1].matches[1].winner._id);
        Assert.AreEqual(2, rows[1].matches[1].players.Count);
        Assert.AreEqual("seat-2", rows[2].champion.Single()._id);
        Assert.IsTrue(SessionTournament.IsBrowsable(rows[3], "seat-1"));
        Assert.IsTrue(rows[3].rulesConfirmed);
        Assert.IsFalse(rows[3].withFlor);
        Assert.AreEqual(30, rows[3].targetScore);
    }

    [Test]
    public void MalformedTournamentListIsDistinguishedFromAnEmptyList()
    {
        Assert.IsEmpty(ApiController.TryParseTournamentListJson(@"{""data"":{""tournaments"":[]}}"));
        Assert.IsNull(ApiController.TryParseTournamentListJson(@"{""success"":false,""tournaments"":[]}"));
        Assert.IsNull(ApiController.TryParseTournamentListJson(@"{""tournaments"":[null,{}]}"));
    }

    [Test]
    public void FourPlayersReceiveTwoSemifinalsThenOnlyTheWinnersReceiveTheFinal()
    {
        var waiting = Fixture(); waiting.status = "registration"; waiting.localStatus = "registered"; waiting.localAssignment = null;
        foreach (var match in waiting.matches)
        { match.matchId = match.roomName = match.firstPlayerId = match.secondPlayerId = null; match.status = "waiting"; }
        Assert.IsTrue(MH.Multiplayer.MultiplayerController.CanStartTournament(waiting));
        var previous = new TrucoTournamentService.Snapshot[4];
        for (int player = 0; player < 4; player++)
        {
            var local = Fixture(); local.revision = 2;
            int table = player / 2;
            local.localAssignment = new TrucoTournamentService.Assignment { round = 0, index = table,
                matchId = "m0-" + table, roomName = TournamentBracketState.MatchRoomName("cup", 0, table),
                playerIds = new List<string> { "p" + (table * 2), "p" + (table * 2 + 1) } };
            previous[player] = TrucoTournamentService.ReadReceipt(Receipt(local).ToString(), "cup", "p" + player, waiting);
            Assert.AreEqual(table, TrucoTournamentService.AssignedTable(previous[player]).matchIndex);
        }
        var next = Fixture(); next.revision = 3;
        next.matches[0].status = next.matches[1].status = "finished";
        next.matches[0].winnerId = "p0"; next.matches[1].winnerId = "p3";
        next.participants[1].status = next.participants[2].status = "eliminated";
        var final = next.matches.Single(m => m.round == 1);
        final.matchId = "final-server-id"; final.roomName = TournamentBracketState.MatchRoomName("cup", 1, 0);
        final.status = "ready"; final.firstPlayerId = "p0"; final.secondPlayerId = "p3";
        for (int player = 0; player < 4; player++)
        {
            bool finalist = player == 0 || player == 3;
            next.localStatus = finalist ? "playing" : "eliminated";
            next.localAssignment = finalist ? new TrucoTournamentService.Assignment { round = 1, index = 0,
                matchId = final.matchId, roomName = final.roomName, playerIds = new List<string> { "p0", "p3" } } : null;
            var parsed = TrucoTournamentService.ReadReceipt(Receipt(next).ToString(), "cup", "p" + player, previous[player]);
            if (finalist) Assert.AreEqual("final-server-id", TrucoTournamentService.AssignedTable(parsed).matchId);
            else Assert.IsNull(TrucoTournamentService.AssignedTable(parsed));
            previous[player] = parsed;
        }
        next.revision = 4; next.status = "completed"; next.localAssignment = null;
        final.status = "finished"; final.winnerId = "p3";
        next.participants[0].status = "eliminated";
        next.payout = new TrucoTournamentService.Payout { status = "paid", amount = 180,
            currency = "TRUCOINS", payoutId = "settlement-final", championId = "p3" };
        for (int player = 0; player < 4; player++)
        {
            next.localStatus = player == 3 ? "champion" : "eliminated";
            var parsed = TrucoTournamentService.ReadReceipt(Receipt(next).ToString(), "cup", "p" + player, previous[player]);
            Assert.IsTrue(TrucoTournamentService.HasPaidPayout(parsed));
            Assert.IsNull(TrucoTournamentService.AssignedTable(parsed));
        }
    }

    [Test]
    public void MixedTournamentRulesStayIndependentAndNewTournamentsDefaultToFlorAnd15()
    {
        var rows = ApiController.TryParseTournamentListJson("[{\"_id\":\"a\",\"withFlor\":true,\"targetScore\":15},{\"_id\":\"b\",\"withFlor\":false,\"targetScore\":30}]");
        Assert.IsTrue(rows[0].withFlor); Assert.AreEqual(15, rows[0].targetScore);
        Assert.IsFalse(rows[1].withFlor); Assert.AreEqual(30, rows[1].targetScore);
        var request = new CreateTournamentRequestAdmin();
        Assert.IsTrue(request.withFlor); Assert.AreEqual(15, request.targetScore);
    }

    [Test]
    public void AnOldPaidJoinReceiptCanOnlyStartANewEntryAfterANewerServerConfirmedExit()
    {
        var paid = Fixture(); paid.status = "registration"; paid.localStatus = "registered";
        var exited = Fixture(); exited.revision = paid.revision + 1;
        exited.status = "registration"; exited.localStatus = "not_registered";
        exited.participants.RemoveAt(0);
        Assert.IsTrue(TrucoTournamentService.CanRegisterAfterReplayedExit(paid, exited, "p0"));
        exited.revision = paid.revision;
        Assert.IsFalse(TrucoTournamentService.CanRegisterAfterReplayedExit(paid, exited, "p0"));
        exited.revision++;
        exited.localStatus = "registered";
        Assert.IsFalse(TrucoTournamentService.CanRegisterAfterReplayedExit(paid, exited, "p0"));
        exited.localStatus = "not_registered"; exited.status = "playing";
        Assert.IsFalse(TrucoTournamentService.CanRegisterAfterReplayedExit(paid, exited, "p0"));
        exited.status = "registration"; paid.participants[0].entryPaid = false;
        Assert.IsFalse(TrucoTournamentService.CanRegisterAfterReplayedExit(paid, exited, "p0"));
    }

    [Test]
    public void RefundHistoryFromRepeatedRegistrationsNeverBlocksTheTournament()
    {
        var value = Fixture();
        value.refunds.Add(new TrucoTournamentService.Refund { playerId = "p0", status = "refunded", amount = 50,
            refundId = "first-refund", _id = "01" });
        value.refunds.Add(new TrucoTournamentService.Refund { playerId = "p0", status = "refunded", amount = 50,
            refundId = "second-refund", _id = "02" });
        Assert.DoesNotThrow(() => Parse(Receipt(value)));
        Assert.AreEqual("second-refund", TrucoTournamentService.RefundForPlayer(value, "p0").refundId);
        var previous = Parse(Receipt(value));
        value.refunds.Reverse();
        Assert.DoesNotThrow(() => Parse(Receipt(value), previous));
        value.revision++;
        value.refunds.Add(new TrucoTournamentService.Refund { playerId = "p0", status = "pending", amount = 50, _id = "03" });
        Assert.DoesNotThrow(() => Parse(Receipt(value), previous));
        Assert.AreEqual("pending", TrucoTournamentService.RefundForPlayer(value, "p0").status);
        value.refunds[0].refundId = value.refunds[1].refundId;
        Assert.DoesNotThrow(() => Parse(Receipt(value)));
    }

    [Test]
    public void RealProductionNuevoReceiptsParse()
    {
        // Shape captured from prod (ids shortened): withdrawn players removed, refunds kept as history.
        const string json = "{\"success\":true,\"data\":{\"schemaVersion\":1,\"idempotencyKey\":\"k1\",\"snapshot\":{" +
            "\"tournamentId\":\"cup\",\"name\":\"Nuevo\",\"revision\":10,\"status\":\"registration\",\"localStatus\":\"registered\"," +
            "\"maxPlayers\":4,\"withFlor\":false,\"targetScore\":30,\"entryFee\":5,\"advertisedPrize\":17," +
            "\"participants\":[{\"playerId\":\"a\",\"name\":\"Armando\",\"registrationId\":\"r1\",\"position\":0,\"status\":\"registered\",\"entryPaid\":true}," +
            "{\"playerId\":\"p0\",\"name\":\"uzair\",\"registrationId\":\"r2\",\"position\":1,\"status\":\"registered\",\"entryPaid\":true}]," +
            "\"matches\":[{\"matchId\":null,\"roomName\":null,\"round\":0,\"index\":0,\"firstPlayerId\":null,\"secondPlayerId\":null,\"winnerId\":null,\"status\":\"waiting\"}," +
            "{\"matchId\":null,\"roomName\":null,\"round\":0,\"index\":1,\"firstPlayerId\":null,\"secondPlayerId\":null,\"winnerId\":null,\"status\":\"waiting\"}," +
            "{\"matchId\":null,\"roomName\":null,\"round\":1,\"index\":0,\"firstPlayerId\":null,\"secondPlayerId\":null,\"winnerId\":null,\"status\":\"waiting\"}]," +
            "\"localAssignment\":null,\"payout\":null,\"refunds\":[{\"playerId\":\"p0\",\"status\":\"refunded\",\"amount\":5,\"refundId\":\"x\",\"_id\":\"1\"}," +
            "{\"playerId\":\"p0\",\"status\":\"refunded\",\"amount\":5,\"refundId\":\"y\",\"_id\":\"2\"}],\"wallet\":{\"available\":127,\"held\":0,\"revision\":3}}}}";
        var parsed = TrucoTournamentService.ReadReceipt(json, "cup", "p0", null, "k1");
        Assert.IsTrue(TrucoTournamentService.HasConfirmedEntry(parsed, "p0"));
        Assert.AreEqual(2, TrucoTournamentService.RegisteredCount(parsed));
        Assert.IsFalse(TrucoTournamentService.CanStart(parsed));
        // A wallet change at the same tournament revision is not a conflict.
        var walletChanged = json.Replace("\"available\":127", "\"available\":500");
        Assert.DoesNotThrow(() => TrucoTournamentService.ReadReceipt(walletChanged, "cup", "p0", parsed));
    }

    static TrucoTournamentService.Snapshot Fixture(int count = 4, bool completed = false)
    {
        var value = new TrucoTournamentService.Snapshot { tournamentId = "cup", name = "Cup", revision = completed ? 5 : 1,
            status = completed ? "completed" : "playing", localStatus = completed ? "champion" : "playing", maxPlayers = count,
            withFlor = true, targetScore = 15, entryFee = 50, advertisedPrize = 200,
            participants = new List<TrucoTournamentService.Participant>(), matches = new List<TrucoTournamentService.Match>(),
            refunds = new List<TrucoTournamentService.Refund>(), wallet = new TrucoTournamentService.Wallet { available = 950, held = 0, revision = 2 } };
        var state = new TournamentBracketState(count); var players = new List<User>();
        for (int index = 0; index < count; index++)
        {
            players.Add(new User { _id = "p" + index, username = "Player " + index });
            value.participants.Add(new TrucoTournamentService.Participant { playerId = "p" + index, name = "Player " + index,
                position = index, registrationId = "entry-" + index, status = "registered", entryPaid = true });
        }
        state.Seed(players);
        for (int round = 0; round < state.rounds.Count; round++) foreach (var table in state.rounds[round])
        {
            var match = new TrucoTournamentService.Match { matchId = table.IsReady || completed ? "m" + round + "-" + table.index : null,
                round = round, index = table.index, roomName = table.IsReady || completed ? TournamentBracketState.MatchRoomName("cup", round, table.index) : null,
                firstPlayerId = table.first.playerId, secondPlayerId = table.second.playerId,
                status = completed ? "finished" : table.IsReady ? "ready" : "waiting" };
            if (completed) { match.winnerId = table.first.playerId; state.RecordWinner(round, table.index, match.winnerId, table.first.playerName); }
            value.matches.Add(match);
        }
        if (completed)
        {
            value.payout = new TrucoTournamentService.Payout { status = "paid", amount = 180, currency = "TRUCOINS", payoutId = "payment-1", championId = "p0" };
            value.wallet.available = 1130; value.wallet.revision = 3;
        }
        else value.localAssignment = new TrucoTournamentService.Assignment { matchId = "m0-0", round = 0, index = 0,
            roomName = TournamentBracketState.MatchRoomName("cup", 0, 0), playerIds = new List<string> { "p0", "p1" } };
        return value;
    }
    static JObject Receipt(TrucoTournamentService.Snapshot value, string key = null) => new JObject {
        ["success"] = true, ["data"] = new JObject { ["schemaVersion"] = 1, ["idempotencyKey"] = key, ["snapshot"] = JObject.FromObject(value) }
    };
    static TrucoTournamentService.Snapshot Parse(JObject json, TrucoTournamentService.Snapshot old = null, string key = null) =>
        TrucoTournamentService.ReadReceipt(json.ToString(), "cup", "p0", old, key);

    [TestCase(4)] [TestCase(8)]
    public void VersionedServerSnapshotAssignsOnlyTheAuthenticatedPlayersPublishedTable(int capacity)
    {
        var value = Parse(Receipt(Fixture(capacity)));
        var table = TrucoTournamentService.AssignedTable(value);
        Assert.AreEqual("m0-0", table.matchId); Assert.AreEqual(0, table.round);
        CollectionAssert.AreEquivalent(new[] { "p0", "p1" }, table.playerIds);
        Assert.AreEqual(capacity / 2, TrucoTournamentService.ToBracket(value).rounds[0].Count);
    }
    [Test]
    public void RegistrationAcceptsEmptyMatchRowsBeforeTheServerAssignsSeats()
    {
        var registration = Fixture();
        registration.status = "registration";
        registration.localStatus = "not_registered";
        registration.localAssignment = null;
        registration.participants = registration.participants.Skip(1).Take(1).ToList();
        foreach (var row in registration.matches)
        {
            row.status = "waiting";
            row.matchId = row.roomName = row.firstPlayerId = row.secondPlayerId = null;
        }

        var previous = Parse(Receipt(registration));
        Assert.IsNull(TrucoTournamentService.AssignedTable(previous));
        Assert.AreEqual("p1", TrucoTournamentService.ToBracket(previous).rounds[0][0].second.playerId);

        registration.revision++;
        registration.participants[0].position = 0;
        Assert.DoesNotThrow(() => Parse(Receipt(registration), previous));

        var playing = Fixture();
        playing.revision = 3;
        Assert.DoesNotThrow(() => Parse(Receipt(playing), previous));
        playing.matches[0].firstPlayerId = playing.matches[0].secondPlayerId = null;
        Assert.IsNull(TrucoTournamentService.AssignedTable(Parse(Receipt(playing), previous)),
            "A table without both players is not playable yet.");
    }

    [Test]
    public void UnusableSnapshotsAreStillRejected()
    {
        Assert.Throws<InvalidOperationException>(() => TrucoTournamentService.ReadReceipt("{\"success\":true}", "cup", "p0"));
        var json = Receipt(Fixture()); json["data"]["schemaVersion"] = 2;
        Assert.Throws<InvalidOperationException>(() => Parse(json));
        json = Receipt(Fixture()); ((JObject)json["data"]["snapshot"]).Remove("withFlor");
        Assert.Throws<InvalidOperationException>(() => Parse(json));
        json = Receipt(Fixture()); json["data"]["snapshot"]["entryFee"] = 1.5;
        Assert.Throws<InvalidOperationException>(() => Parse(json));
        json = Receipt(Fixture()); json["data"]["snapshot"]["maxPlayers"] = 6;
        Assert.Throws<InvalidOperationException>(() => Parse(json));
        json = Receipt(Fixture()); json["data"]["snapshot"]["tournamentId"] = "other";
        Assert.Throws<InvalidOperationException>(() => Parse(json));
        Assert.Throws<InvalidOperationException>(() => Parse(Receipt(Fixture(), "stable-key"), null, "different-key"));
    }

    [Test]
    public void CosmeticDifferencesNeverBlockARead()
    {
        var json = Receipt(Fixture()); ((JObject)json["data"]["snapshot"]["wallet"]).Remove("held");
        Assert.DoesNotThrow(() => Parse(json));
        json = Receipt(Fixture()); ((JObject)json["data"]["snapshot"]).Remove("wallet");
        Assert.DoesNotThrow(() => Parse(json));
        json = Receipt(Fixture()); json["data"]["snapshot"]["participants"][0] = "unexpected";
        Assert.DoesNotThrow(() => Parse(json));
        json = Receipt(Fixture()); json["data"]["snapshot"]["status"] = "active";
        Assert.AreEqual("playing", Parse(json).status);
        Assert.DoesNotThrow(() => Parse(Receipt(Fixture()), null, "server-did-not-echo-a-key"));

        var old = Fixture();
        var value = Fixture(); value.name = "renamed at same revision";
        Assert.DoesNotThrow(() => Parse(Receipt(value), old));
        value = Fixture(); value.wallet.available = 10; value.wallet.revision = 1;
        Assert.DoesNotThrow(() => Parse(Receipt(value), old));
    }

    [Test]
    public void SnapshotArrayOrderingDoesNotInventARevisionConflict()
    {
        var old = Fixture(); var incoming = Fixture(); incoming.participants.Reverse(); incoming.matches.Reverse();
        Assert.DoesNotThrow(() => Parse(Receipt(incoming), old));
    }

    [TestCase(4)] [TestCase(8)]
    public void PaidPrizeUsesActualReceiptAmountAndRequiresTheFinishedFinal(int capacity)
    {
        var value = Parse(Receipt(Fixture(capacity, true)));
        Assert.IsTrue(TrucoTournamentService.HasPaidPayout(value));
        Assert.AreEqual(180, value.payout.amount); Assert.AreNotEqual(value.advertisedPrize, value.payout.amount);
        value.payout.championId = "p1";
        Assert.IsFalse(TrucoTournamentService.HasPaidPayout(value), "A payout to someone other than the final winner is not ours.");
        value = Fixture(capacity, true); value.payout.amount = null;
        Assert.IsFalse(TrucoTournamentService.HasPaidPayout(value));
        value = Fixture(capacity, true); value.status = "playing";
        Assert.IsFalse(TrucoTournamentService.HasPaidPayout(value));
    }

    [Test]
    public void BothDisconnectCancellationHasNoWinnerAndPendingRefundIsNotAConfirmedRefund()
    {
        var value = Fixture(); value.status = "cancelled"; value.localStatus = "withdrawn"; value.localAssignment = null;
        foreach (var match in value.matches) { match.status = "cancelled"; match.winnerId = null; }
        foreach (var player in value.participants)
            value.refunds.Add(new TrucoTournamentService.Refund { playerId = player.playerId, amount = 50, status = "pending" });
        var parsed = Parse(Receipt(value));
        Assert.IsFalse(TrucoTournamentService.HasPaidPayout(parsed));
        Assert.IsTrue(parsed.matches.All(m => string.IsNullOrEmpty(m.winnerId)));
        Assert.AreEqual("pending", parsed.refunds[0].status);
        Assert.AreEqual(950, parsed.wallet.available, "A pending refund cannot be added locally.");
        Assert.IsNull(TrucoTournamentService.AssignedTable(parsed));
    }

    [Test]
    public void TheTableComesFromTheServerRowsNotFromAMismatchedHint()
    {
        var value = Fixture(); value.localAssignment.playerIds = new List<string> { "p2", "p3" };
        Assert.AreEqual("m0-0", TrucoTournamentService.AssignedTable(Parse(Receipt(value))).matchId);
        CollectionAssert.AreEquivalent(new[] { "p0", "p1" }, TrucoTournamentService.AssignedTable(Parse(Receipt(value))).playerIds);
        value = Fixture(); value.matches[0].winnerId = "outsider"; value.matches[0].status = "finished";
        Assert.AreNotEqual("finished", Parse(Receipt(value)).matches[0].status, "A winner outside the table is not a result.");
        value = Fixture(); value.matches[0].matchId = null; value.localAssignment = null;
        Assert.IsNull(TrucoTournamentService.AssignedTable(Parse(Receipt(value))), "No server match id means no room.");
    }
}
