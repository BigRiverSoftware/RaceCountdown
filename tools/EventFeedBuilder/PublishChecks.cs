using System.Text.Json;
using Json.Schema;
using RaceCountdown.Core.Countdown;
using RaceCountdown.Core.Feed;
using RaceCountdown.Core.Models;

namespace EventFeedBuilder;

/// <summary>
/// The gate a feed must pass before it is published (plan §5.1 step 4). If anything fails, nothing is
/// published and the previous good feed stays live.
/// </summary>
public static class PublishChecks
{
    /// <summary>A start time may not move further than this between publishes unless the event is overridden.</summary>
    public static readonly TimeSpan MaxUnreviewedMove = TimeSpan.FromDays(7);

    public static IReadOnlyList<string> Run(
        string json,
        EventFeed feed,
        JsonSchema schema,
        EventFeed? previous,
        IReadOnlySet<string> overriddenEventIds,
        DateTimeOffset now)
    {
        var errors = new List<string>();
        errors.AddRange(CheckSchema(json, schema));
        errors.AddRange(FeedValidator.Validate(feed));

        if (previous is not null)
        {
            errors.AddRange(CheckMoves(feed, previous, overriddenEventIds));
            errors.AddRange(CheckDateMoves(feed, previous, overriddenEventIds));
            errors.AddRange(CheckLostRaces(feed, previous, overriddenEventIds, now));
        }

        // Calculate ignores undated placeholders, so a feed that only holds an undated DateTba event reports
        // AwaitingSchedule with no event; that is a legitimate between-seasons feed and must not fail.
        var state = CountdownCalculator.Calculate(feed, EventFilter.ChampionshipRaces, now);
        var hasUndatedPlaceholder = feed.Events.Any(e => e.Status == EventStatus.DateTba && e.StartDate is null);
        if (state.Phase == CountdownPhase.AwaitingSchedule && state.Event is null && !hasUndatedPlaceholder)
        {
            errors.Add("There is no future championship race, no upcoming dated round, and no upcoming event marked DateTba.");
        }

        return errors;
    }

    public static IEnumerable<string> CheckSchema(string json, JsonSchema schema)
    {
        using var document = JsonDocument.Parse(json);
        var results = schema.Evaluate(document.RootElement, new EvaluationOptions { OutputFormat = OutputFormat.List });
        if (results.IsValid)
        {
            return [];
        }

        return (results.Details ?? [])
            .SelectMany(detail => (detail.Errors ?? new Dictionary<string, string>())
                .Select(error => $"Schema: {detail.InstanceLocation} ({error.Key}): {error.Value}"))
            .DefaultIfEmpty("Schema: the feed does not match events.schema.json.")
            .ToList();
    }

    /// <summary>Plan §5.1: guards against a bad parse moving a race by weeks without anyone noticing.</summary>
    public static IEnumerable<string> CheckMoves(EventFeed feed, EventFeed previous, IReadOnlySet<string> overriddenEventIds)
    {
        var before = previous.Events
            .SelectMany(e => e.Sessions.Select(s => (Key: (e.Id, s.Id), s.StartUtc)))
            .ToDictionary(x => x.Key, x => x.StartUtc);

        foreach (var ev in feed.Events.Where(e => !overriddenEventIds.Contains(e.Id)))
        {
            foreach (var session in ev.Sessions)
            {
                if (before.TryGetValue((ev.Id, session.Id), out var oldStart)
                    && (session.StartUtc - oldStart).Duration() > MaxUnreviewedMove)
                {
                    yield return $"Event '{ev.Id}' session '{session.Id}' moved from {oldStart:O} to {session.StartUtc:O}. "
                        + "Moves over 7 days need an entry in overrides.json.";
                }
            }
        }
    }

    /// <summary>
    /// The same guard for a round's start date. The calendar source (racingcalendar.net) is community-edited and has
    /// no session times, so without this a bad edit could move a round by weeks unnoticed.
    /// </summary>
    public static IEnumerable<string> CheckDateMoves(EventFeed feed, EventFeed previous, IReadOnlySet<string> overriddenEventIds)
    {
        var before = previous.Events
            .Where(e => e.StartDate is not null)
            .ToDictionary(e => e.Id, e => e.StartDate!.Value);

        foreach (var ev in feed.Events.Where(e => e.StartDate is not null && !overriddenEventIds.Contains(e.Id)))
        {
            if (before.TryGetValue(ev.Id, out var oldStart)
                && Math.Abs(ev.StartDate!.Value.DayNumber - oldStart.DayNumber) > MaxUnreviewedMove.Days)
            {
                yield return $"Event '{ev.Id}' moved from {oldStart:yyyy-MM-dd} to {ev.StartDate:yyyy-MM-dd}. "
                    + "Moves over 7 days need an entry in overrides.json.";
            }
        }
    }

    /// <summary>
    /// Plan §5.1: a round that had upcoming championship races in the previous feed must not silently lose them
    /// all. A round missing from <paramref name="feed"/> altogether is not an error; only a same-id event with
    /// no sessions is.
    /// </summary>
    public static IEnumerable<string> CheckLostRaces(
        EventFeed feed,
        EventFeed previous,
        IReadOnlySet<string> overriddenEventIds,
        DateTimeOffset now)
    {
        var current = feed.Events.ToDictionary(e => e.Id);

        foreach (var old in previous.Events)
        {
            if (old.Status == EventStatus.Confirmed
                && !overriddenEventIds.Contains(old.Id)
                && old.Sessions.Any(s => EventFilter.ChampionshipRaces.MatchesSession(s) && s.StartUtc > now)
                && current.TryGetValue(old.Id, out var newer)
                && newer.Sessions.Count == 0)
            {
                yield return $"Event '{old.Id}' had races in the previous feed but has none now. "
                    + "Add it to overrides.json if this is intended.";
            }
        }
    }

    /// <summary>
    /// True within a week either side of a championship race in the given feed. The 6-hourly scheduled runs only
    /// publish in race week (plan §5.1 step 6).
    /// </summary>
    public static bool IsRaceWeek(EventFeed feed, DateTimeOffset now) =>
        feed.Events
            .Where(EventFilter.ChampionshipRaces.MatchesEvent)
            .SelectMany(e => e.Sessions.Where(EventFilter.ChampionshipRaces.MatchesSession))
            .Any(s => (s.StartUtc - now).Duration() <= TimeSpan.FromDays(7));
}
