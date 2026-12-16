using System.Globalization;
using RaceCountdown.Core;
using RaceCountdown.Core.Countdown;

namespace EventFeedBuilder.Tests;

public class TrackResolverTests
{
    static DateTimeOffset At(string iso) => DateTimeOffset.Parse(iso, CultureInfo.InvariantCulture);

    [Fact]
    public void Taupo_uses_the_table_across_the_end_of_daylight_saving()
    {
        var r = TrackResolver.Resolve("Taupō, NZ", "taupo",
            [At("2026-04-03T09:00:00+13:00"), At("2026-04-12T15:00:00+12:00")]);
        Assert.Equal("Pacific/Auckland", r.Track.TimeZoneId);
        Assert.Equal("taupo-nz", r.Track.Id);
        Assert.Equal("Taupō", r.Track.Name);
        Assert.Equal("NZ", r.Track.CountryCode);
        Assert.False(r.ZoneInferred);
        Assert.False(r.OffsetMismatch);
    }

    [Fact]
    public void A_new_country_at_a_whole_hour_gets_a_fixed_offset_zone()
    {
        var r = TrackResolver.Resolve("Kuala Lumpur, Malaysia", "kuala-lumpur",
            [At("2027-06-11T09:00:00+08:00"), At("2027-06-13T18:00:00+08:00")]);
        Assert.Equal("Etc/GMT-8", r.Track.TimeZoneId);
        Assert.Equal("kuala-lumpur-malaysia", r.Track.Id);
        Assert.Equal("ZZ", r.Track.CountryCode);
        Assert.True(r.ZoneInferred);
        Assert.False(r.OffsetMismatch);
        Assert.NotNull(TrackTime.FindZone(r.Track.TimeZoneId));
    }

    [Fact]
    public void A_half_hour_offset_gets_a_matching_zone_without_an_abbreviation()
    {
        var instant = At("2027-02-05T10:00:00+05:30");
        var r = TrackResolver.Resolve("Mumbai, IN", "mumbai", [instant]);
        Assert.Equal(TimeSpan.FromHours(5.5), TrackTime.FindZone(r.Track.TimeZoneId).GetUtcOffset(instant));
        Assert.False(StartTimeFormatter.HasAbbreviation(r.Track.TimeZoneId));
        Assert.Equal("IN", r.Track.CountryCode);
        Assert.True(r.ZoneInferred);
    }

    [Fact]
    public void A_table_zone_that_disagrees_with_the_source_is_kept_and_flagged()
    {
        var r = TrackResolver.Resolve("Perth, WA", "perth", [At("2027-05-01T10:00:00+09:00")]);
        Assert.Equal("Australia/Perth", r.Track.TimeZoneId);
        Assert.False(r.ZoneInferred);
        Assert.True(r.OffsetMismatch);
    }

    [Fact]
    public void A_location_without_a_comma_or_a_null_location_still_resolves()
    {
        Assert.Equal("somewhere", TrackResolver.Resolve("Somewhere", "x", [At("2027-01-01T00:00:00+03:00")]).Track.Id);
        var r = TrackResolver.Resolve(null, "x", [At("2027-01-01T00:00:00+03:00")]);
        Assert.Equal("venue-x", r.Track.Id);
        Assert.Equal("x", r.Track.Name);
        Assert.Equal("Etc/GMT-3", r.Track.TimeZoneId);
    }

    [Fact]
    public void Offsets_no_zone_can_produce_throw() =>
        Assert.Throws<InvalidOperationException>(() => TrackResolver.Resolve("Nowhere, ZZ", "n",
            [At("2027-01-01T00:00:00+13:45"), At("2027-01-02T00:00:00+01:15")]));

    [Fact]
    public void Every_2026_location_resolves_to_its_table_zone()
    {
        var entries = SupercarsParser.ParseCalendar(Fixtures.Read("calendar.html"))
            .Where(e => e.Location is not null)
            .GroupBy(e => e.Location!)
            .ToList();
        Assert.Equal(13, entries.Count);

        var expectedZones = new Dictionary<string, string>
        {
            ["NSW"] = "Australia/Sydney", ["ACT"] = "Australia/Sydney", ["VIC"] = "Australia/Melbourne",
            ["QLD"] = "Australia/Brisbane", ["SA"] = "Australia/Adelaide", ["WA"] = "Australia/Perth",
            ["TAS"] = "Australia/Hobart", ["NT"] = "Australia/Darwin", ["NZ"] = "Pacific/Auckland",
        };
        var mismatched = new HashSet<string> { "Launceston, TAS", "Darwin, NT" };

        foreach (var g in entries)
        {
            var instants = g.SelectMany(e => new[] { e.Start, e.End }).ToList();
            var r = TrackResolver.Resolve(g.Key, RoundNames.SlugKey(g.First().Slug), instants);
            var region = g.Key[(g.Key.LastIndexOf(',') + 1)..].Trim();
            Assert.Equal(expectedZones[region], r.Track.TimeZoneId);
            Assert.False(r.ZoneInferred);
            Assert.Equal(mismatched.Contains(g.Key), r.OffsetMismatch);
            Assert.NotNull(TrackTime.FindZone(r.Track.TimeZoneId));
        }
    }
}
