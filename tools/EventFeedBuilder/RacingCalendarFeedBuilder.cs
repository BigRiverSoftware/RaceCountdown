using System.Globalization;
using GeoTimeZone;
using RaceCountdown.Core;
using RaceCountdown.Core.Countdown;
using RaceCountdown.Core.Models;

namespace EventFeedBuilder;

/// <summary>
/// Builds the feed from racingcalendar.net rounds and circuits. The site has no session times, so every round is
/// published with its dates and status <see cref="EventStatus.DateTba"/>; the app then counts down to the round and
/// shows the race time as TBA (plan D13). Times can still be supplied by an event in <c>overrides.json</c>.
/// </summary>
public static class RacingCalendarFeedBuilder
{
    /// <param name="circuits">Circuit details by circuit slug. Every non-Bathurst round's circuit must be present.</param>
    public static BuildResult Build(
        IReadOnlyList<SeasonRound> rounds,
        IReadOnlyDictionary<string, CircuitInfo> circuits,
        FeedOverrides overrides,
        DateTimeOffset now)
    {
        var bathurstTrack = overrides.Tracks.FirstOrDefault(t => t.Id == FeedBuilder.TrackId)
            ?? throw new InvalidOperationException($"overrides.json must define track '{FeedBuilder.TrackId}'.");
        var bathurstZone = TrackTime.FindZone(bathurstTrack.TimeZoneId);

        var repeatedBathurst = rounds.Where(IsBathurst).GroupBy(r => r.StartDate.Year).FirstOrDefault(g => g.Count() > 1);
        if (repeatedBathurst is not null)
        {
            throw new InvalidOperationException($"The {repeatedBathurst.Key} season lists more than one Bathurst 1000.");
        }

        var notices = new List<string>();
        var derived = new Dictionary<string, Track>(StringComparer.Ordinal);
        foreach (var round in rounds.Where(r => !IsBathurst(r)).DistinctBy(r => r.CircuitSlug))
        {
            var circuit = circuits.GetValueOrDefault(round.CircuitSlug)
                ?? throw new InvalidOperationException($"No circuit details for '{round.CircuitSlug}'.");
            derived[round.CircuitSlug] = DeriveTrack(round, circuit, notices);
        }

        var overrideTracksById = overrides.Tracks.ToDictionary(t => t.Id);
        var tracks = derived.Values
            .Select(t => overrideTracksById.GetValueOrDefault(t.Id) ?? t)
            .Concat(overrides.Tracks.Where(t => !derived.ContainsKey(t.Id)))
            .OrderBy(t => t.Id, StringComparer.Ordinal)
            .ToList();

        var listed = new List<RaceEvent>();
        var bathurst = new List<RaceEvent>();
        var idsSeen = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var round in rounds.OrderBy(r => r.StartDate))
        {
            var year = round.StartDate.Year;
            if (IsBathurst(round))
            {
                var ev = Event($"{FeedBuilder.SeriesId}-{year}-bathurst-1000", FeedBuilder.TrackId, FeedBuilder.EventName, round);
                bathurst.Add(ev);
                listed.Add(ev);
                continue;
            }

            var baseId = $"{FeedBuilder.SeriesId}-{year}-{round.CircuitSlug}";
            var count = idsSeen[baseId] = idsSeen.GetValueOrDefault(baseId) + 1;
            listed.Add(Event(count == 1 ? baseId : $"{baseId}-{count}", round.CircuitSlug, round.EventName, round));
        }

        if (!bathurst.Any(e => e.EndDate >= TrackTime.ToLocalDate(now, bathurstZone)))
        {
            listed.Add(FeedBuilder.Placeholder(bathurst, now, bathurstZone));
        }

        var overrideIds = overrides.Events.Select(e => e.Id).ToHashSet();
        var events = listed
            .Where(e => !overrideIds.Contains(e.Id))
            .Concat(overrides.Events)
            .OrderBy(e => e.StartDate ?? DateOnly.MaxValue)
            .ThenBy(e => e.Id, StringComparer.Ordinal)
            .ToList();

        var feed = new EventFeed(EventFeed.CurrentSchemaVersion, now.ToUniversalTime(), overrides.Series, tracks, events);
        return new BuildResult(feed, notices);
    }

    /// <summary>racingcalendar.net's slug for Mount Panorama.</summary>
    public const string BathurstCircuitSlug = "mount-panorama-motor-racing-circuit-bathurst";

    /// <summary>
    /// The Bathurst 1000 keeps its long-standing event id and the curated Mount Panorama track. The source is
    /// community-edited, so both the circuit and the name must match: renaming another round can't take its place.
    /// </summary>
    public static bool IsBathurst(SeasonRound round) =>
        round.CircuitSlug == BathurstCircuitSlug
        && round.EventName.Contains(FeedBuilder.EventName, StringComparison.OrdinalIgnoreCase);

    private static RaceEvent Event(string id, string trackId, string name, SeasonRound round) =>
        new(id, FeedBuilder.SeriesId, trackId, name, round.StartDate, round.EndDate, EventStatus.DateTba, []);

    private static Track DeriveTrack(SeasonRound round, CircuitInfo circuit, List<string> notices)
    {
        var zone = TimeZoneLookup.GetTimeZone(circuit.Latitude, circuit.Longitude).Result;
        var country = CountryCode(circuit.Country);
        if (country is null)
        {
            notices.Add($"Track '{round.CircuitSlug}': country '{circuit.Country}' is not recognised, so its code is ZZ.");
        }

        if (!StartTimeFormatter.HasAbbreviation(zone))
        {
            notices.Add($"Track '{round.CircuitSlug}' ({circuit.Location}, {circuit.Country}): time zone {zone} was worked out from its coordinates.");
        }

        return new Track(round.CircuitSlug, round.CircuitName, circuit.Location, country ?? "ZZ", zone, circuit.Latitude, circuit.Longitude);
    }

    private static string? CountryCode(string englishName) =>
        CultureInfo.GetCultures(CultureTypes.SpecificCultures)
            .Select(c => new RegionInfo(c.Name))
            .FirstOrDefault(r => string.Equals(r.EnglishName, englishName, StringComparison.OrdinalIgnoreCase))
            ?.TwoLetterISORegionName;
}
