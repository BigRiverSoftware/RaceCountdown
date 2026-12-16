using Json.Schema;
using RaceCountdown.Core.Feed;
using RaceCountdown.Core.Models;

namespace EventFeedBuilder.Tests;

public class PublishChecksTests
{
    private static readonly JsonSchema Schema = Fixtures.Schema;
    private static readonly IReadOnlySet<string> NoOverrides = new HashSet<string>();

    private static EventFeed BuildFixtureFeed(DateTimeOffset now)
    {
        var sessions = new Dictionary<string, IReadOnlyList<SourceSession>>
        {
            ["2026-bathurst-1000"] = SupercarsParser.ParseEventSessions(Fixtures.Read("2026-bathurst-1000.html")),
        };
        return FeedBuilder.Build(SupercarsParser.ParseCalendar(Fixtures.Read("calendar.html")), sessions, Fixtures.Overrides(), now);
    }

    [Fact]
    public void The_fixture_feed_passes_every_check()
    {
        var feed = BuildFixtureFeed(Fixtures.SavedOn);

        Assert.Empty(PublishChecks.Run(FeedSerializer.Serialize(feed), feed, Schema, previous: feed, NoOverrides, Fixtures.SavedOn));
    }

    [Fact]
    public void A_between_seasons_feed_with_a_placeholder_passes()
    {
        var november = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);
        var feed = BuildFixtureFeed(november);

        Assert.Empty(PublishChecks.Run(FeedSerializer.Serialize(feed), feed, Schema, previous: null, NoOverrides, november));
    }

    [Fact]
    public void Schema_errors_are_reported()
    {
        var feed = BuildFixtureFeed(Fixtures.SavedOn);
        var json = FeedSerializer.Serialize(feed).Replace("\"accentColour\": \"#E10600\"", "\"accentColour\": \"red\"");

        Assert.Contains(PublishChecks.CheckSchema(json, Schema), e => e.Contains("/series/0/accentColour"));
    }

    [Fact]
    public void Schema_requires_dates_on_confirmed_events()
    {
        var feed = BuildFixtureFeed(Fixtures.SavedOn);
        var json = FeedSerializer.Serialize(feed).Replace("\"startDate\": \"2026-10-08\"", "\"startDate\": null");

        Assert.NotEmpty(PublishChecks.CheckSchema(json, Schema));
    }

    [Fact]
    public void Validator_errors_are_reported()
    {
        var feed = BuildFixtureFeed(Fixtures.SavedOn);
        feed = feed with { Tracks = [feed.Tracks[0] with { TimeZoneId = "Australia/Nowhere" }] };

        Assert.Contains(
            PublishChecks.Run(FeedSerializer.Serialize(feed), feed, Schema, null, NoOverrides, Fixtures.SavedOn),
            e => e.Contains("unknown time zone"));
    }

    [Fact]
    public void A_start_time_that_moves_more_than_a_week_is_rejected_unless_overridden()
    {
        var feed = BuildFixtureFeed(Fixtures.SavedOn);
        var ev = feed.Events.Single(e => e.Id == "supercars-2026-bathurst-1000");
        var race = ev.Sessions[0];
        var previous = feed with { Events = [ev with { Sessions = [race with { StartUtc = race.StartUtc.AddDays(-8) }] }] };

        Assert.Single(PublishChecks.CheckMoves(feed, previous, NoOverrides));
        Assert.Empty(PublishChecks.CheckMoves(feed, previous, new HashSet<string> { ev.Id }));
    }

    [Fact]
    public void A_small_move_is_allowed()
    {
        var feed = BuildFixtureFeed(Fixtures.SavedOn);
        var ev = feed.Events.Single(e => e.Id == "supercars-2026-bathurst-1000");
        var previous = feed with { Events = [ev with { Sessions = [ev.Sessions[0] with { StartUtc = ev.Sessions[0].StartUtc.AddHours(-2) }] }] };

        Assert.Empty(PublishChecks.CheckMoves(feed, previous, NoOverrides));
    }

    [Fact]
    public void A_round_whose_dates_move_more_than_a_week_is_rejected_unless_overridden()
    {
        // The calendar source is community-edited, so a round jumping by weeks needs a human to confirm it.
        var feed = BuildFixtureFeed(Fixtures.SavedOn);
        var round = feed.Events.First(e => e.StartDate is not null);
        EventFeed Moved(int days) => feed with
        {
            Events = feed.Events.Select(e => e.Id == round.Id ? e with { StartDate = e.StartDate!.Value.AddDays(days), EndDate = e.EndDate!.Value.AddDays(days) } : e).ToList(),
        };

        Assert.Contains(PublishChecks.CheckDateMoves(Moved(8), feed, NoOverrides), e => e.Contains(round.Id));
        Assert.Contains(PublishChecks.Run(FeedSerializer.Serialize(Moved(-8)), Moved(-8), Schema, feed, NoOverrides, Fixtures.SavedOn), e => e.Contains(round.Id));
        Assert.Empty(PublishChecks.CheckDateMoves(Moved(7), feed, NoOverrides));
        Assert.Empty(PublishChecks.CheckDateMoves(Moved(8), feed, new HashSet<string> { round.Id }));
    }

    [Fact]
    public void A_feed_with_nothing_upcoming_fails()
    {
        var feed = BuildFixtureFeed(Fixtures.SavedOn);
        var afterTheSeason = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);
        feed = feed with { Events = feed.Events.Where(e => e.Status != EventStatus.DateTba).ToList() };

        Assert.Contains(
            PublishChecks.Run(FeedSerializer.Serialize(feed), feed, Schema, null, NoOverrides, afterTheSeason),
            e => e == "There is no future championship race, no upcoming dated round, and no upcoming event marked DateTba.");
    }

    [Fact]
    public void A_feed_with_only_a_future_dated_tba_round_passes()
    {
        var feed = BuildFixtureFeed(Fixtures.SavedOn);
        var afterTheSeason = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);
        var round = feed.Events.First() with
        {
            Id = "supercars-2027-round-1",
            StartDate = new DateOnly(2027, 3, 5),
            EndDate = new DateOnly(2027, 3, 7),
            Status = EventStatus.DateTba,
            Sessions = [],
        };
        feed = feed with { Events = [round] };

        Assert.DoesNotContain(
            PublishChecks.Run(FeedSerializer.Serialize(feed), feed, Schema, null, NoOverrides, afterTheSeason),
            e => e.Contains("no future championship race"));
    }

    private static (EventFeed Feed, EventFeed Previous, RaceEvent Round) LostRaces()
    {
        var previous = BuildFixtureFeed(Fixtures.SavedOn);
        var round = previous.Events.First(e => e.Status == EventStatus.Confirmed
            && e.Sessions.Any(s => s.StartUtc > Fixtures.SavedOn));
        var feed = previous with
        {
            Events = previous.Events.Select(e => e.Id == round.Id ? e with { Sessions = [] } : e).ToList(),
        };
        return (feed, previous, round);
    }

    [Fact]
    public void A_round_that_loses_its_races_fails()
    {
        var (feed, previous, round) = LostRaces();

        Assert.Equal(
            [$"Event '{round.Id}' had races in the previous feed but has none now. Add it to overrides.json if this is intended."],
            PublishChecks.CheckLostRaces(feed, previous, NoOverrides, Fixtures.SavedOn));
    }

    [Fact]
    public void An_overridden_round_that_loses_its_races_passes()
    {
        var (feed, previous, round) = LostRaces();

        Assert.Empty(PublishChecks.CheckLostRaces(feed, previous, new HashSet<string> { round.Id }, Fixtures.SavedOn));
    }

    [Fact]
    public void A_round_dropped_from_the_calendar_passes()
    {
        var (feed, previous, round) = LostRaces();
        feed = feed with { Events = feed.Events.Where(e => e.Id != round.Id).ToList() };

        Assert.Empty(PublishChecks.CheckLostRaces(feed, previous, NoOverrides, Fixtures.SavedOn));
    }

    [Theory]
    [InlineData(-8, false)]
    [InlineData(-6, true)]
    [InlineData(0, true)]
    [InlineData(6, true)]
    [InlineData(8, false)]
    public void Race_week_is_a_week_either_side_of_the_main_race(int daysFromRace, bool expected)
    {
        var feed = BuildFixtureFeed(Fixtures.SavedOn);
        var now = new DateTimeOffset(2026, 10, 11, 0, 30, 0, TimeSpan.Zero).AddDays(daysFromRace);

        Assert.Equal(expected, PublishChecks.IsRaceWeek(feed, now));
    }

    [Fact]
    public void Race_week_is_any_championship_race_within_7_days()
    {
        var feed = BuildFixtureFeed(Fixtures.SavedOn);
        var bathurst = feed.Events.Single(e => e.Id == "supercars-2026-bathurst-1000");
        var race = bathurst.Sessions.First(s => s.Type == SessionType.Race);
        var other = feed.Events.First(e => e.Id != bathurst.Id) with { Sessions = [race] };
        feed = feed with { Events = [other] };

        Assert.True(PublishChecks.IsRaceWeek(feed, race.StartUtc.AddDays(-3)));
    }
}
