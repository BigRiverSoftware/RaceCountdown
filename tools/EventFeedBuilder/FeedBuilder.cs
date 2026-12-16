using System.Text.RegularExpressions;
using RaceCountdown.Core;
using RaceCountdown.Core.Models;

namespace EventFeedBuilder;

/// <summary>A built feed and the notices for the build log.</summary>
public sealed record BuildResult(EventFeed Feed, IReadOnlyList<string> Notices);

/// <summary>
/// Merges scraped supercars.com data with <see cref="FeedOverrides"/> into an <see cref="EventFeed"/>.
/// Precedence (plan §5.1): overrides, then the official event page.
/// </summary>
public static partial class FeedBuilder
{
    public const string SeriesId = "supercars";

    /// <summary>The Bathurst 1000's track id. Bathurst rounds always use this track from the overrides.</summary>
    public const string TrackId = "mount-panorama";

    /// <summary>
    /// The main championship. The source prefixes it with a naming-rights sponsor, so match on the suffix.
    /// Support categories on the same page have other series names (spike S1).
    /// </summary>
    public const string MainSeriesName = "Supercars Championship";

    /// <summary>Published name of the Bathurst 1000. Other rounds are named by <see cref="RoundNames.Derive"/>.</summary>
    public const string EventName = "Bathurst 1000";

    [GeneratedRegex(@"^(?<year>\d{4})-bathurst-1000$")]
    public static partial Regex BathurstSlug();

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonSlugCharacters();

    public static bool IsMainSeries(string seriesName) =>
        seriesName.EndsWith(MainSeriesName, StringComparison.Ordinal);

    public static IEnumerable<CalendarEntry> BathurstEntries(IEnumerable<CalendarEntry> calendar) =>
        calendar.Where(e => BathurstSlug().IsMatch(e.Slug));

    /// <inheritdoc cref="BuildWithNotices"/>
    public static EventFeed Build(
        IReadOnlyList<CalendarEntry> calendar,
        IReadOnlyDictionary<string, IReadOnlyList<SourceSession>> sessionsBySlug,
        FeedOverrides overrides,
        DateTimeOffset now) =>
        BuildWithNotices(calendar, sessionsBySlug, overrides, now).Feed;

    /// <summary>
    /// Builds an event for every calendar entry. Bathurst entries use the <see cref="TrackId"/> track from the
    /// overrides; every other round gets a track derived from its location by <see cref="TrackResolver"/>, unless
    /// <c>overrides.Tracks</c> has one with the same id. Notices describe time zones the builder had to infer or
    /// correct, for the build log.
    /// </summary>
    /// <param name="sessionsBySlug">Sessions per event slug; a missing slug means the page did not exist.</param>
    public static BuildResult BuildWithNotices(
        IReadOnlyList<CalendarEntry> calendar,
        IReadOnlyDictionary<string, IReadOnlyList<SourceSession>> sessionsBySlug,
        FeedOverrides overrides,
        DateTimeOffset now)
    {
        var bathurstTrack = overrides.Tracks.FirstOrDefault(t => t.Id == TrackId)
            ?? throw new InvalidOperationException($"overrides.json must define track '{TrackId}'.");
        var bathurstZone = TrackTime.FindZone(bathurstTrack.TimeZoneId);

        var notices = new List<string>();
        var derived = DeriveTracks(calendar.Where(e => !BathurstSlug().IsMatch(e.Slug)).ToList(), sessionsBySlug, notices);
        var overrideTracksById = overrides.Tracks.ToDictionary(t => t.Id);
        var tracks = derived.Values
            .Select(t => overrideTracksById.GetValueOrDefault(t.Id) ?? t)
            .Concat(overrides.Tracks.Where(t => !derived.ContainsKey(t.Id)))
            .OrderBy(t => t.Id, StringComparer.Ordinal)
            .ToList();
        var zonesByTrack = tracks.ToDictionary(t => t.Id, t => TrackTime.FindZone(t.TimeZoneId));

        var bathurst = new List<RaceEvent>();
        var scraped = new List<RaceEvent>();
        foreach (var entry in calendar)
        {
            var sessions = sessionsBySlug.GetValueOrDefault(entry.Slug) ?? [];
            if (BathurstSlug().IsMatch(entry.Slug))
            {
                var ev = BuildEvent(entry, sessions, TrackId, EventName, bathurstZone);
                bathurst.Add(ev);
                scraped.Add(ev);
            }
            else
            {
                var trackId = TrackResolver.TrackId(entry.Location, RoundNames.SlugKey(entry.Slug));
                scraped.Add(BuildEvent(entry, sessions, trackId, RoundNames.Derive(entry.Title), zonesByTrack[trackId]));
            }
        }

        if (!bathurst.Any(e => e.EndDate is null || e.EndDate >= TrackTime.ToLocalDate(now, bathurstZone)))
        {
            scraped.Add(Placeholder(bathurst, now, bathurstZone));
        }

        var overrideIds = overrides.Events.Select(e => e.Id).ToHashSet();
        var events = scraped
            .Where(e => !overrideIds.Contains(e.Id))
            .Concat(overrides.Events)
            .OrderBy(e => e.StartDate ?? DateOnly.MaxValue)
            .ThenBy(e => e.Id, StringComparer.Ordinal)
            .ToList();

        var feed = new EventFeed(EventFeed.CurrentSchemaVersion, now.ToUniversalTime(), overrides.Series, tracks, events);
        return new BuildResult(feed, notices);
    }

    /// <summary>
    /// One track per distinct location, resolved from the start and end of every round there and every session
    /// on those rounds' pages, so the zone is judged on all the offsets the source gave.
    /// </summary>
    private static Dictionary<string, Track> DeriveTracks(
        IReadOnlyList<CalendarEntry> entries,
        IReadOnlyDictionary<string, IReadOnlyList<SourceSession>> sessionsBySlug,
        List<string> notices)
    {
        var tracks = new Dictionary<string, Track>(StringComparer.Ordinal);
        var groups = entries.GroupBy(e => TrackResolver.TrackId(e.Location, RoundNames.SlugKey(e.Slug)), StringComparer.Ordinal);
        foreach (var group in groups.OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var first = group.First();
            var instants = group
                .SelectMany(e => new[] { e.Start, e.End }
                    .Concat((sessionsBySlug.GetValueOrDefault(e.Slug) ?? []).SelectMany(s => s.End is { } end ? new[] { s.Start, end } : [s.Start])))
                .ToList();

            var resolved = TrackResolver.Resolve(first.Location, RoundNames.SlugKey(first.Slug), instants);
            var track = resolved.Track;
            if (resolved.ZoneInferred)
            {
                notices.Add($"Track '{track.Id}' ({track.Location}): time zone {track.TimeZoneId} was worked out from the race times.");
            }

            if (resolved.OffsetMismatch)
            {
                notices.Add($"Track '{track.Id}' ({track.Location}): the source's UTC offsets don't match time zone {track.TimeZoneId}; {track.TimeZoneId} was kept.");
            }

            tracks[track.Id] = track;
        }

        return tracks;
    }

    private static RaceEvent BuildEvent(CalendarEntry entry, IReadOnlyList<SourceSession> sourceSessions, string trackId, string name, TimeZoneInfo zone)
    {
        var sessions = sourceSessions
            .Where(s => IsMainSeries(s.SeriesName) && s.Type == "Race")
            .OrderBy(s => s.Start)
            .Select(s => new Session(
                Slugify(s.Name),
                s.Name,
                SessionType.Race,
                s.Start.ToUniversalTime(),
                TrackTime.ToLocalString(s.Start, zone),
                s.End is { } end && end > s.Start ? end - s.Start : null))
            .ToList();

        return new RaceEvent(
            $"{SeriesId}-{entry.Slug}",
            SeriesId,
            trackId,
            name,
            TrackTime.ToLocalDate(entry.Start, zone),
            TrackTime.ToLocalDate(entry.End, zone),
            // No main-race start time yet means the app shows "TBA" (plan D13), even if the dates are known.
            sessions.Count > 0 ? EventStatus.Confirmed : EventStatus.DateTba,
            sessions);
    }

    /// <summary>
    /// Between seasons the calendar may not list the next Bathurst 1000 at all. Publish a TBA event with no
    /// dates so the app says "TBA" rather than guessing (plan D13).
    /// </summary>
    internal static RaceEvent Placeholder(IReadOnlyList<RaceEvent> scraped, DateTimeOffset now, TimeZoneInfo zone)
    {
        var lastYear = scraped.Select(e => e.StartDate?.Year).Max();
        var year = lastYear + 1 ?? TrackTime.ToLocalDate(now, zone).Year;
        return new RaceEvent($"{SeriesId}-{year}-bathurst-1000", SeriesId, TrackId, EventName, null, null, EventStatus.DateTba, []);
    }

    public static string Slugify(string name) =>
        NonSlugCharacters().Replace(name.ToLowerInvariant(), "-").Trim('-');
}
