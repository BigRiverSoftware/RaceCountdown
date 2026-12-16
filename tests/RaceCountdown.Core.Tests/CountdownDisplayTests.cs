using System.Globalization;
using RaceCountdown.Core.Countdown;
using RaceCountdown.Core.Feed;
using RaceCountdown.Core.Models;
using RaceCountdown.Core.Widgets;

namespace RaceCountdown.Core.Tests;

public class CountdownDisplayTests
{
    private static readonly DateTimeOffset RaceStart = TestFeeds.RaceStart2026;
    private static readonly TimeZoneInfo Sydney = TrackTime.FindZone("Australia/Sydney");
    private static readonly TimeZoneInfo Perth = TrackTime.FindZone("Australia/Perth");
    private static readonly CultureInfo AuCulture = CultureInfo.GetCultureInfo("en-AU");
    private static readonly FeedCacheState Updated = new("\"v1\"", new DateTimeOffset(2026, 9, 27, 23, 15, 0, TimeSpan.Zero));

    private static CountdownDisplay DisplayAt(
        DateTimeOffset now,
        EventFeed? feed = null,
        FeedCacheState? cacheState = null,
        TimeZoneInfo? userZone = null)
    {
        feed ??= TestFeeds.Feed(TestFeeds.Bathurst2026());
        cacheState ??= Updated;
        var state = CountdownCalculator.Calculate(feed, EventFilter.Bathurst1000MainRace, now, cacheState.LastRefreshFailed);
        return CountdownDisplay.Create(state, feed, cacheState, userZone ?? Sydney, AuCulture);
    }

    private static (CountdownState State, CountdownDisplay Display) ChampionshipAt(DateTimeOffset now, EventFeed feed)
    {
        var state = CountdownCalculator.Calculate(feed, EventFilter.ChampionshipRaces, now);
        return (state, CountdownDisplay.Create(state, feed, Updated, Sydney, AuCulture));
    }

    [Fact]
    public void Multi_race_round_shows_the_race_in_start_time_and_widget_title()
    {
        var (state, display) = ChampionshipAt(TestFeeds.Race17Start.AddDays(-2), TestFeeds.Feed(TestFeeds.Taupo2026()));
        var widget = WidgetSnapshot.Create(state, CountdownDisplay.DefaultTitle);

        Assert.Equal("Race 17", state.RaceLabel);
        Assert.Equal("ITM Taupō Super 440", display.Title);
        Assert.Equal("Race 17 · Sat 11 Apr, 2:35 pm NZST · 12:35 pm AEST (your time)", display.StartTime);
        Assert.Equal("ITM Taupō Super 440 · Race 17", widget.Title);
    }

    [Fact]
    public void Multi_race_round_moves_to_the_second_race_once_the_first_ends()
    {
        var (state, display) = ChampionshipAt(TestFeeds.Race17Start.AddHours(3), TestFeeds.Feed(TestFeeds.Taupo2026()));

        Assert.Equal("Race 18", state.RaceLabel);
        Assert.StartsWith("Race 18 · Sun 12 Apr, 1:50 pm NZST", display.StartTime);
        Assert.Equal("ITM Taupō Super 440 · Race 18", WidgetSnapshot.Create(state, CountdownDisplay.DefaultTitle).Title);
    }

    [Fact]
    public void Single_race_round_shows_no_race_label()
    {
        var feed = TestFeeds.Feed(TestFeeds.Bathurst2026());
        var (state, display) = ChampionshipAt(RaceStart.AddDays(-2), feed);

        Assert.Null(state.RaceLabel);
        Assert.Equal("Sun 11 Oct, 11:30 am AEDT", display.StartTime);
        Assert.Equal("Bathurst 1000", WidgetSnapshot.Create(state, CountdownDisplay.DefaultTitle).Title);
        Assert.Equal("2 days, 0 hours, 0 minutes until the Bathurst 1000", display.AccessibleText);
    }

    [Fact]
    public void Subtitle_shows_only_the_location_for_a_derived_track()
    {
        var (_, display) = ChampionshipAt(TestFeeds.Race17Start.AddDays(-2), TestFeeds.Feed(TestFeeds.Taupo2026()));

        Assert.Equal("Supercars Championship · Taupō, NZ", display.Subtitle);
    }

    [Fact]
    public void No_round_shows_next_round_tba_with_calendar_text()
    {
        var feed = TestFeeds.Feed();
        var (state, display) = ChampionshipAt(RaceStart, feed);
        var widget = WidgetSnapshot.Create(state, CountdownDisplay.DefaultTitle);

        Assert.Equal(CountdownPhase.AwaitingSchedule, display.Phase);
        Assert.Equal("Next round", display.Title);
        Assert.Equal("TBA", display.Banner);
        Assert.Equal("The next season's calendar has not been published yet", display.Detail);
        Assert.Equal("The next round has not been announced", display.AccessibleText);
        Assert.Equal("Next round", widget.Title);
        Assert.Equal("The next season's calendar has not been published yet", widget.Detail);
        Assert.Equal("The next round has not been announced", widget.AccessibleText);
        Assert.Equal("NEXT ROUND", widget.CompactCaption);
    }

    [Fact]
    public void Accessible_text_names_the_race()
    {
        var feed = TestFeeds.Feed(TestFeeds.Taupo2026());
        var (state, counting) = ChampionshipAt(TestFeeds.Race17Start - new TimeSpan(3, 4, 7, 30), feed);
        var (raceDayState, raceDay) = ChampionshipAt(TestFeeds.Race17Start - new TimeSpan(2, 5, 0), feed);
        var (liveState, live) = ChampionshipAt(TestFeeds.Race17Start.AddMinutes(30), feed);

        Assert.Equal("3 days, 4 hours, 7 minutes until Race 17 of the ITM Taupō Super 440", counting.AccessibleText);
        Assert.Equal("Race day: 2 hours, 5 minutes until Race 17 of the ITM Taupō Super 440", raceDay.AccessibleText);
        Assert.Equal("Race 17 of the ITM Taupō Super 440 is underway", live.AccessibleText);
        Assert.Equal(counting.AccessibleText, WidgetSnapshot.Create(state, CountdownDisplay.DefaultTitle).AccessibleText);
        Assert.Equal(raceDay.AccessibleText, WidgetSnapshot.Create(raceDayState, CountdownDisplay.DefaultTitle).AccessibleText);
        Assert.Equal(live.AccessibleText, WidgetSnapshot.Create(liveState, CountdownDisplay.DefaultTitle).AccessibleText);
    }

    [Fact]
    public void Counting()
    {
        var display = DisplayAt(RaceStart - new TimeSpan(13, 4, 7, 30));

        Assert.Equal(CountdownPhase.Counting, display.Phase);
        Assert.Equal("Bathurst 1000", display.Title);
        Assert.Equal("Supercars Championship · Mount Panorama Circuit, Bathurst, NSW", display.Subtitle);
        Assert.True(display.ShowCountdown);
        Assert.True(display.ShowDays);
        Assert.Equal(("13", "04", "07", "30"), (display.Days, display.Hours, display.Minutes, display.Seconds));
        Assert.Null(display.Banner);
        Assert.False(display.HasBanner);
        Assert.Null(display.Detail);
        Assert.False(display.HasDetail);
        Assert.True(display.HasStartTime);
        Assert.Equal("Sun 11 Oct, 11:30 am AEDT", display.StartTime);
        Assert.Equal("13 days, 4 hours, 7 minutes until the Bathurst 1000", display.AccessibleText);
        Assert.Equal("Updated 28 Sept, 9:15 am", display.Footer); // AEST: DST starts 4 Oct
        Assert.False(display.IsStale);
    }

    [Fact]
    public void Counting_shows_the_users_own_time_too()
    {
        var display = DisplayAt(RaceStart.AddDays(-2), userZone: Perth);

        Assert.Equal("Sun 11 Oct, 11:30 am AEDT · 8:30 am AWST (your time)", display.StartTime);
    }

    [Fact]
    public void Singular_units()
    {
        Assert.Equal(
            "1 day, 1 hour, 1 minute until the Bathurst 1000",
            DisplayAt(RaceStart - new TimeSpan(1, 1, 1, 0)).AccessibleText);
    }

    [Fact]
    public void Race_day_hides_the_days_segment()
    {
        var display = DisplayAt(RaceStart - new TimeSpan(4, 12, 9));

        Assert.Equal(CountdownPhase.RaceDay, display.Phase);
        Assert.True(display.ShowCountdown);
        Assert.False(display.ShowDays);
        Assert.Equal(("04", "12", "09"), (display.Hours, display.Minutes, display.Seconds));
        Assert.Equal("RACE DAY", display.Banner);
        Assert.Equal("Race day: 4 hours, 12 minutes until the Bathurst 1000", display.AccessibleText);
    }

    [Fact]
    public void Race_day_at_exactly_24_hours_shows_24()
    {
        Assert.Equal("24", DisplayAt(RaceStart.AddHours(-24)).Hours);
    }

    [Fact]
    public void Live()
    {
        var display = DisplayAt(RaceStart + new TimeSpan(1, 23, 45));

        Assert.Equal(CountdownPhase.Live, display.Phase);
        Assert.False(display.ShowCountdown);
        Assert.Equal("RACE UNDERWAY", display.Banner);
        Assert.Equal("Green flag 1:23:45 ago", display.Detail);
        Assert.NotNull(display.StartTime);
        Assert.Equal("The Bathurst 1000 is underway", display.AccessibleText);
    }

    [Fact]
    public void Awaiting_schedule_with_dates()
    {
        var feed = TestFeeds.Feed(TestFeeds.Tba(2027, new DateOnly(2027, 10, 7), new DateOnly(2027, 10, 10)));

        var display = DisplayAt(RaceStart.AddDays(10), feed);

        Assert.Equal(CountdownPhase.AwaitingSchedule, display.Phase);
        Assert.Equal("Bathurst 1000", display.Title);
        Assert.False(display.ShowCountdown);
        Assert.Equal("TBA", display.Banner);
        Assert.Equal("7–10 Oct 2027", display.Detail);
        Assert.True(display.HasBanner && display.HasDetail);
        Assert.Null(display.StartTime);
        Assert.False(display.HasStartTime);
        Assert.Equal("The next Bathurst 1000 start time has not been announced", display.AccessibleText);
    }

    [Fact]
    public void Awaiting_schedule_with_nothing_known()
    {
        var feed = TestFeeds.Feed();

        var display = DisplayAt(RaceStart, feed);

        Assert.Equal(CountdownDisplay.DefaultTitle, display.Title);
        Assert.Equal("", display.Subtitle);
        Assert.Equal("The next season's calendar has not been published yet", display.Detail);
    }

    [Fact]
    public void Footer_before_the_first_download()
    {
        Assert.Equal(
            "Using built-in race data from 27 Sept, 10:00 am",
            DisplayAt(RaceStart.AddDays(-5), cacheState: FeedCacheState.Empty).Footer);
    }

    [Fact]
    public void Footer_when_stale()
    {
        var failing = new FeedCacheState(LastAttemptUtc: RaceStart.AddDays(-1), LastRefreshFailed: true);
        var oldFeed = TestFeeds.Feed(new DateTimeOffset(2026, 9, 1, 0, 0, 0, TimeSpan.Zero), TestFeeds.Bathurst2026());

        var display = DisplayAt(RaceStart.AddDays(-2), oldFeed, failing);

        Assert.True(display.IsStale);
        Assert.Equal("Offline — race data from 1 Sept, 10:00 am", display.Footer);
    }

    [Fact]
    public void Footer_with_no_feed()
    {
        var empty = TestFeeds.Feed();
        var state = CountdownCalculator.Calculate(empty, EventFilter.Bathurst1000MainRace, RaceStart);

        var display = CountdownDisplay.Create(state, feed: null, FeedCacheState.Empty, Sydney, AuCulture);

        Assert.Equal("No race data yet. Check your connection.", display.Footer);
    }
}
