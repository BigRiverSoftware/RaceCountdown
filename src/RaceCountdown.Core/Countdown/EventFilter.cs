using RaceCountdown.Core.Models;

namespace RaceCountdown.Core.Countdown;

/// <summary>
/// Chooses which sessions a countdown follows. Null criteria match anything, so later versions can
/// follow a whole series or track. The app follows <see cref="ChampionshipRaces"/>; <see cref="Bathurst1000MainRace"/>
/// is the 1.0.x behaviour.
/// </summary>
public sealed record EventFilter(
    string? SeriesId = null,
    string? TrackId = null,
    string? EventNameContains = null,
    SessionType? SessionType = null)
{
    /// <summary>Every race in the Supercars Championship, whichever round and track.</summary>
    public static EventFilter ChampionshipRaces { get; } = new("supercars", null, null, Models.SessionType.Race);

    /// <summary>Only the Bathurst 1000 main race.</summary>
    public static EventFilter Bathurst1000MainRace { get; } =
        new("supercars", "mount-panorama", "Bathurst 1000", Models.SessionType.Race);

    public bool MatchesEvent(RaceEvent ev) =>
        (SeriesId is null || ev.SeriesId == SeriesId)
        && (TrackId is null || ev.TrackId == TrackId)
        && (EventNameContains is null || ev.Name.Contains(EventNameContains, StringComparison.OrdinalIgnoreCase));

    public bool MatchesSession(Session session) =>
        SessionType is null || session.Type == SessionType;
}
