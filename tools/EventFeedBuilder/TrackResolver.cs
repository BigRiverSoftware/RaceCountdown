using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using RaceCountdown.Core;
using RaceCountdown.Core.Countdown;
using RaceCountdown.Core.Models;

namespace EventFeedBuilder;

/// <summary>
/// The outcome of resolving a calendar location. <see cref="ZoneInferred"/> is true when the region wasn't in the
/// table and the zone was worked out from the source's offsets. <see cref="OffsetMismatch"/> is true when a table
/// zone was used but the source disagreed with it at some instant.
/// </summary>
public sealed record ResolvedTrack(Track Track, bool ZoneInferred, bool OffsetMismatch);

/// <summary>Turns a calendar location ("City, REGION") into a track and its IANA time zone.</summary>
public static partial class TrackResolver
{
    private static readonly Dictionary<string, (string Zone, string Country)> Regions = new(StringComparer.Ordinal)
    {
        ["NSW"] = ("Australia/Sydney", "AU"),
        ["ACT"] = ("Australia/Sydney", "AU"),
        ["VIC"] = ("Australia/Melbourne", "AU"),
        ["QLD"] = ("Australia/Brisbane", "AU"),
        ["SA"] = ("Australia/Adelaide", "AU"),
        ["WA"] = ("Australia/Perth", "AU"),
        ["TAS"] = ("Australia/Hobart", "AU"),
        ["NT"] = ("Australia/Darwin", "AU"),
        ["NZ"] = ("Pacific/Auckland", "NZ"),
    };

    [GeneratedRegex("^[A-Z]{2}$")]
    private static partial Regex CountryCode();

    public static ResolvedTrack Resolve(string? location, string fallbackKey, IReadOnlyCollection<DateTimeOffset> instants)
    {
        var (name, region) = Split(location, fallbackKey);

        string zoneId, country;
        bool inferred = false, mismatch = false;

        if (region is not null && Regions.TryGetValue(region, out var entry))
        {
            zoneId = entry.Zone;
            country = entry.Country;
            var zone = TrackTime.FindZone(zoneId);
            mismatch = instants.Any(i => zone.GetUtcOffset(i) != i.Offset);
        }
        else
        {
            zoneId = InferZone(instants);
            inferred = true;
            country = region is not null && CountryCode().IsMatch(region) ? region : "ZZ";
        }

        var track = new Track(TrackId(location, fallbackKey), name, location ?? "", country, zoneId, 0, 0);
        return new ResolvedTrack(track, inferred, mismatch);
    }

    public static string TrackId(string? location, string fallbackKey) =>
        location is null ? $"venue-{fallbackKey}" : FeedBuilder.Slugify(RemoveDiacritics(location));

    private static (string Name, string? Region) Split(string? location, string fallbackKey)
    {
        if (location is null)
        {
            return (fallbackKey, null);
        }

        var comma = location.IndexOf(',');
        return comma < 0
            ? (location, null)
            : (location[..comma].Trim(), location[(comma + 1)..].Trim());
    }

    private static string RemoveDiacritics(string text)
    {
        var sb = new StringBuilder();
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(c);
            }
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    private static string InferZone(IReadOnlyCollection<DateTimeOffset> instants)
    {
        var offsets = instants.Select(i => i.Offset).Distinct().ToList();
        if (offsets.Count == 1 && offsets[0].Minutes == 0 && offsets[0].Seconds == 0)
        {
            var o = offsets[0];
            // Etc/GMT ids have an inverted sign: Etc/GMT-8 is UTC+8.
            return o == TimeSpan.Zero ? "Etc/UTC" : $"Etc/GMT{(o > TimeSpan.Zero ? "-" : "+")}{Math.Abs(o.Hours)}";
        }

        var match = TimeZoneInfo.GetSystemTimeZones()
            .Select(IanaId)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .FirstOrDefault(id => !StartTimeFormatter.HasAbbreviation(id) && Matches(id, instants));

        return match ?? throw new InvalidOperationException(
            $"No time zone matches the offsets seen: {string.Join(", ", offsets)}.");
    }

    private static string? IanaId(TimeZoneInfo zone)
    {
        if (zone.HasIanaId)
        {
            return zone.Id;
        }

        return TimeZoneInfo.TryConvertWindowsIdToIanaId(zone.Id, out var iana) ? iana : null;
    }

    private static bool Matches(string ianaId, IReadOnlyCollection<DateTimeOffset> instants)
    {
        try
        {
            var zone = TrackTime.FindZone(ianaId);
            return instants.All(i => zone.GetUtcOffset(i) == i.Offset);
        }
        catch (TimeZoneNotFoundException)
        {
            return false;
        }
    }
}
