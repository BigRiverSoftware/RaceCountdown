using RaceCountdown.Core.Feed;
using RaceCountdown.Core.Models;

namespace EventFeedBuilder.Tests;

public class RacingCalendarFeedBuilderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 0, 0, 0, TimeSpan.Zero);

    private static readonly CircuitInfo Sydney = new("Eastern Creek, New South Wales", "Australia", -33.80, 150.87);
    private static readonly CircuitInfo Darwin = new("Darwin, Northern Territory", "Australia", -12.4459926, 130.9090949);
    private static readonly CircuitInfo Taupo = new("Taupo, Waikato", "New Zealand", -38.66152, 176.149442);

    private static IReadOnlyList<SeasonRound> Season2027() =>
        RacingCalendarParser.ParseSeason(Fixtures.Read(Path.Combine("racingcalendar", "season-2027.html")), 2027);

    /// <summary>Every circuit at Sydney Motorsport Park's location, except the ones given.</summary>
    private static Dictionary<string, CircuitInfo> Circuits(IEnumerable<SeasonRound> rounds, params (string Slug, CircuitInfo Info)[] known)
    {
        var circuits = rounds.Select(r => r.CircuitSlug).Distinct().ToDictionary(s => s, _ => Sydney);
        foreach (var (slug, info) in known)
        {
            circuits[slug] = info;
        }

        return circuits;
    }

    private static SeasonRound Round(string slug, string name, DateOnly start, string country = "Australia") =>
        new(slug, slug.Replace('-', ' '), country, name, start, start.AddDays(2));

    [Fact]
    public void Builds_every_2027_round_with_dates_and_no_times()
    {
        var rounds = Season2027();

        var result = RacingCalendarFeedBuilder.Build(rounds, Circuits(rounds), Fixtures.Overrides(), Now);

        var events = result.Feed.Events;
        Assert.Equal(14, events.Count);
        Assert.All(events, e => Assert.Equal((EventStatus.DateTba, 0), (e.Status, e.Sessions.Count)));
        var trackIds = result.Feed.Tracks.Select(t => t.Id).ToHashSet();
        Assert.All(events, e => Assert.Contains(e.TrackId, trackIds));

        var sydney = events[0];
        Assert.Equal(("supercars-2027-sydney-motorsport-park", "Dunlop Sydney Super 440", "sydney-motorsport-park"), (sydney.Id, sydney.Name, sydney.TrackId));
        Assert.Equal((new DateOnly(2027, 2, 26), new DateOnly(2027, 2, 28)), (sydney.StartDate!.Value, sydney.EndDate!.Value));

        var bathurst = Assert.Single(events, e => e.Id == "supercars-2027-bathurst-1000");
        Assert.Equal((FeedBuilder.EventName, FeedBuilder.TrackId), (bathurst.Name, bathurst.TrackId));
        Assert.Equal((new DateOnly(2027, 10, 7), new DateOnly(2027, 10, 10)), (bathurst.StartDate!.Value, bathurst.EndDate!.Value));
        Assert.DoesNotContain(result.Feed.Tracks, t => t.Id == "mount-panorama-motor-racing-circuit-bathurst");
    }

    [Fact]
    public void The_2027_feed_passes_the_publish_checks()
    {
        var rounds = Season2027();
        var feed = RacingCalendarFeedBuilder.Build(rounds, Circuits(rounds), Fixtures.Overrides(), Now).Feed;
        Assert.Empty(PublishChecks.Run(FeedSerializer.Serialize(feed), feed, Fixtures.Schema, previous: feed, new HashSet<string>(), Now));
    }

    [Fact]
    public void A_track_takes_its_location_coordinates_and_time_zone_from_the_circuit_page()
    {
        var rounds = new[]
        {
            Round("hidden-valley-raceway", "Darwin Triple Crown", new DateOnly(2027, 6, 18)),
            Round("taupo-international-motorsport-park", "ITM Taupō Super 440", new DateOnly(2027, 5, 14), "New Zealand"),
        };

        var result = RacingCalendarFeedBuilder.Build(rounds, Circuits(rounds, ("hidden-valley-raceway", Darwin), ("taupo-international-motorsport-park", Taupo)), Fixtures.Overrides(), Now);

        var darwin = result.Feed.Tracks.Single(t => t.Id == "hidden-valley-raceway");
        Assert.Equal(
            new Track("hidden-valley-raceway", "hidden valley raceway", "Darwin, Northern Territory", "AU", "Australia/Darwin", -12.4459926, 130.9090949),
            darwin);
        var taupo = result.Feed.Tracks.Single(t => t.Id == "taupo-international-motorsport-park");
        Assert.Equal(("NZ", "Pacific/Auckland", "Taupo, Waikato"), (taupo.CountryCode, taupo.TimeZoneId, taupo.Location));
        Assert.Empty(result.Notices);
    }

    [Fact]
    public void A_venue_in_a_new_country_gets_its_zone_from_its_coordinates_and_a_notice()
    {
        var rounds = new[] { Round("pertamina-mandalika-international-street-circuit", "Lombok 500", new DateOnly(2027, 7, 2), "Indonesia") };
        var mandalika = new CircuitInfo("Kuta, West Nusa Tenggara", "Indonesia", -8.8955, 116.3063);

        var result = RacingCalendarFeedBuilder.Build(rounds, Circuits(rounds, ("pertamina-mandalika-international-street-circuit", mandalika)), Fixtures.Overrides(), Now);

        var track = result.Feed.Tracks.Single(t => t.Id == "pertamina-mandalika-international-street-circuit");
        Assert.Equal(("ID", "Asia/Makassar"), (track.CountryCode, track.TimeZoneId));
        var notice = Assert.Single(result.Notices);
        Assert.Contains("Asia/Makassar", notice);
    }

    [Fact]
    public void An_override_track_replaces_the_one_from_the_circuit_page()
    {
        var rounds = new[] { Round("hidden-valley-raceway", "Darwin Triple Crown", new DateOnly(2027, 6, 18)) };
        var corrected = new Track("hidden-valley-raceway", "Hidden Valley", "Darwin, NT", "AU", "Australia/Darwin", -12.44, 130.9);
        var overrides = Fixtures.Overrides() with { Tracks = [.. Fixtures.Overrides().Tracks, corrected] };

        var feed = RacingCalendarFeedBuilder.Build(rounds, Circuits(rounds, ("hidden-valley-raceway", Darwin)), overrides, Now).Feed;

        Assert.Equal(corrected, feed.Tracks.Single(t => t.Id == "hidden-valley-raceway"));
    }

    [Fact]
    public void An_override_event_replaces_the_listed_round()
    {
        var rounds = Season2027();
        var withRace = new RaceEvent(
            "supercars-2027-bathurst-1000", FeedBuilder.SeriesId, FeedBuilder.TrackId, FeedBuilder.EventName,
            new DateOnly(2027, 10, 7), new DateOnly(2027, 10, 10), EventStatus.Confirmed,
            [new Session("race-33", "Race 33", SessionType.Race, new DateTimeOffset(2027, 10, 10, 0, 30, 0, TimeSpan.Zero), "2027-10-10T11:30:00", TimeSpan.FromHours(7))]);
        var overrides = Fixtures.Overrides() with { Events = [withRace] };

        var feed = RacingCalendarFeedBuilder.Build(rounds, Circuits(rounds), overrides, Now).Feed;

        Assert.Same(withRace, Assert.Single(feed.Events, e => e.Id == withRace.Id));
    }

    [Fact]
    public void A_second_round_at_the_same_circuit_gets_its_own_id()
    {
        var rounds = new[]
        {
            Round("sydney-motorsport-park", "Sydney Super 440", new DateOnly(2027, 2, 26)),
            Round("sydney-motorsport-park", "Sydney SuperNight", new DateOnly(2027, 8, 6)),
        };

        var feed = RacingCalendarFeedBuilder.Build(rounds, Circuits(rounds), Fixtures.Overrides(), Now).Feed;

        Assert.Equal(
            ["supercars-2027-sydney-motorsport-park", "supercars-2027-sydney-motorsport-park-2"],
            feed.Events.Where(e => e.StartDate is not null).Select(e => e.Id));
        Assert.Single(feed.Tracks, t => t.Id == "sydney-motorsport-park");
    }

    [Fact]
    public void A_missing_circuit_page_fails_the_build()
    {
        var rounds = new[] { Round("hidden-valley-raceway", "Darwin Triple Crown", new DateOnly(2027, 6, 18)) };

        Assert.Throws<InvalidOperationException>(() => RacingCalendarFeedBuilder.Build(rounds, new Dictionary<string, CircuitInfo>(), Fixtures.Overrides(), Now));
    }

    [Fact]
    public void A_round_named_bathurst_1000_at_another_circuit_is_not_the_bathurst_1000()
    {
        var impostor = Round("sandown-raceway", "Repco Bathurst 1000", new DateOnly(2027, 9, 17));

        Assert.False(RacingCalendarFeedBuilder.IsBathurst(impostor));
        var feed = RacingCalendarFeedBuilder.Build([impostor], Circuits([impostor]), Fixtures.Overrides(), Now).Feed;
        Assert.Equal("sandown-raceway", feed.Events.Single(e => e.StartDate is not null).TrackId);
    }

    [Fact]
    public void Two_bathurst_1000s_in_one_season_fail_the_build()
    {
        var rounds = new[]
        {
            Round(RacingCalendarFeedBuilder.BathurstCircuitSlug, "Repco Bathurst 1000", new DateOnly(2027, 10, 7)),
            Round(RacingCalendarFeedBuilder.BathurstCircuitSlug, "Bathurst 1000 Rerun", new DateOnly(2027, 11, 4)),
        };

        Assert.Throws<InvalidOperationException>(() => RacingCalendarFeedBuilder.Build(rounds, Circuits([]), Fixtures.Overrides(), Now));
    }

    [Fact]
    public void Without_an_upcoming_bathurst_round_a_placeholder_is_published()
    {
        var rounds = new[] { Round(RacingCalendarFeedBuilder.BathurstCircuitSlug, "Repco Bathurst 1000", new DateOnly(2026, 10, 8)) };

        var feed = RacingCalendarFeedBuilder.Build(rounds, Circuits([]), Fixtures.Overrides(), Now).Feed;

        var placeholder = Assert.Single(feed.Events, e => e.Id == "supercars-2027-bathurst-1000");
        Assert.Equal((EventStatus.DateTba, (DateOnly?)null), (placeholder.Status, placeholder.StartDate));
    }
}
