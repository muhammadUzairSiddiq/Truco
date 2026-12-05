using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class SessionTournament : MonoBehaviour
{
    [SerializeField] private List<Tournament> _activeTournaments = new List<Tournament>();

    public IReadOnlyList<Tournament> TournamentsList => _activeTournaments;
    public Tournament[] TournamentsArray => _activeTournaments.ToArray();

    public void UpdateTournaments(List<Tournament> tournamentDtos)
    {
        Debug.Log("[SessionTournament] - Updated active tournaments count: " + tournamentDtos.Count);
        TrucoDebugLog.Log(TrucoDebugLog.Category.Api, "Tournament list statuses: " + string.Join(", ",
            tournamentDtos.Where(t => t != null).GroupBy(t => t.status ?? "null").Select(g => g.Key + "=" + g.Count())));
        foreach (var t in tournamentDtos) if (t != null) t.status = NormalizeStatus(t.status);

        _activeTournaments.Clear();

        string playerId = ApiController.GetSessionUser?.Data?._id;
        _activeTournaments.AddRange(tournamentDtos.Where(t => IsBrowsable(t, playerId))
            .OrderByDescending(t => t.HasPlayer(playerId))
            // Newest first: a MongoDB ObjectId starts with its creation time, so a new admin tournament is on top.
            .ThenByDescending(t => t._id ?? "", System.StringComparer.Ordinal));
    }

    /// <summary>Admin-created tournaments may arrive as open/upcoming/scheduled/pending; they are open for registration.</summary>
    public static string NormalizeStatus(string status)
    {
        switch ((status ?? "").Trim().ToLowerInvariant())
        {
            case "open": case "upcoming": case "scheduled": case "pending": case "created": case "new":
            case "registering": case "registration_open": case "published": case "waiting":
                return "registration";
            case "in_progress": case "started": case "running":
                return "playing";
            default: return status;
        }
    }

    public static bool IsBrowsable(Tournament tournament, string playerId) => tournament != null
        && (tournament.status == "registration" || tournament.status == "starting" || tournament.status == "playing"
            || (tournament.status == "active" || tournament.status == "reconciliation_required") && tournament.HasPlayer(playerId));
}
