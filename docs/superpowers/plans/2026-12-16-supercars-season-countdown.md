# Supercars Countdown (whole season) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The app counts down to every Supercars Championship race in turn, for any round, venue or country on
supercars.com/calendar, with no hand-kept data. The app is renamed "Supercars Countdown".

**Architecture:** The daily GitHub Actions feed builder reads every round on the calendar. It works out round names
(sponsor stripped) and tracks (location → time zone, checked against the source's UTC offsets) by itself. It then
publishes the same schema-v1 `events.json` to GitHub Pages. Core gains a "next round" selector that never skips a
round with unpublished times. The app and widgets switch from the Bathurst filter to a championship-races filter.

**Tech Stack:** .NET 10, .NET MAUI (Android, Windows), xUnit, System.Text.Json, GitHub Actions and Pages.

**Spec:** `docs/superpowers/specs/2026-12-16-supercars-season-countdown-design.md`

## Global Constraints

- The feed schema (`feed/events.schema.json`, `schemaVersion` 1) is **unchanged**.
- Bathurst events keep id `supercars-<year>-bathurst-1000`, track `mount-panorama` and name `Bathurst 1000`.
  Installed 1.0.x apps filter on these.
- Never change: app id `au.bigriversoftware.bathurstcountdown`, the MSIX `Identity Name`, the Android receiver
  `Name`s, the Windows widget definition id `BathurstCountdown.Countdown`, the COM class id, the feed URL, or the
  release artifact names.
- supercars.com: only `/calendar` and `/events/*`, never `/api/`, and a 2-second pause between requests.
- No code or config change may be needed for a new season, round, venue or country.
- User-facing name: `Supercars Countdown`. Footer disclaimer: `Not affiliated with Supercars.`
- User-Agents: app `SupercarsCountdown/<version>`; builder
  `SupercarsCountdownFeedBuilder/<version> (+https://bigriversoftware.au)`.
- Run tests with `dotnet test tests/RaceCountdown.Core.Tests` and `dotnet test tests/EventFeedBuilder.Tests`.

## Review Focus

1. **Daylight saving changing during a round.** Taupō (Apr 10–12, 2026) and any round around the first Sunday
   in April see NZ and south-east Australia leave DST. A table zone must still verify, because each instant is
   checked at its own offset. The test is in Task 2.
2. **Race 1 ends and Race 2 is the same day.** The Live state's `NextPhaseChangeUtc` is Race 1's `EndUtc`. At that
   moment the state must become RaceDay for Race 2, not TBA or the next round. The test is in Task 4.
3. **Odd titles and locations:**
   - a sponsor in a different case;
   - a sponsor that isn't at the start of the title;
   - a title that is only the sponsor;
   - no comma in the location;
   - diacritics, e.g. "Taupō".

   Each needs a stable, readable result. The tests are in Tasks 1 and 2.
4. **The calendar listing two seasons at once** (December: the 2026 rounds plus 2027). The 2026 rounds are
   finished and skipped. Tracks are shared across years by id. The test is in Task 4.
5. **An updated app opening with an old 1.0.x cache** that holds only Bathurst events. It must show a sensible
   state (Bathurst, or "Next round" TBA) until the forced start-up refresh lands. The existing calculator tests
   with the Bathurst-only `TestFeeds` cover it once they are updated in Task 4.

---

### Task 1: Calendar sponsor and round names

**Files:**
- Modify: `tools/EventFeedBuilder/SupercarsParser.cs` (`CalendarEntry`, `ParseCalendar`)
- Create: `tools/EventFeedBuilder/RoundNames.cs`
- Test: `tests/EventFeedBuilder.Tests/SupercarsParserTests.cs`, `tests/EventFeedBuilder.Tests/RoundNamesTests.cs`

**Interfaces:**
- Produces: `CalendarEntry(string Slug, string Title, string? Location, DateTimeOffset Start, DateTimeOffset End, string? SponsorName)`.
  `SponsorName` is added last.
- Produces: `static class RoundNames { static string Derive(string title, string? sponsorName); static string SlugKey(string slug); }`.

- [ ] **Step 1: Write failing tests**

```csharp
// SupercarsParserTests
[Fact]
public void Calendar_entries_carry_the_sponsor_name()
{
    var calendar = SupercarsParser.ParseCalendar(Fixtures.Read("calendar.html"));
    Assert.Equal("ITM", calendar.Single(e => e.Slug == "2026-taupo").SponsorName);
    Assert.Equal(14, calendar.Count);
}

// RoundNamesTests
[Theory]
[InlineData("2026 ITM Taupō Super 440", "ITM", "Taupō Super 440")]
[InlineData("2026 Bathurst 1000", null, "Bathurst 1000")]
[InlineData("2026 AirTouch 500 at The Bend", "AirTouch", "500 at The Bend")]
[InlineData("2026 bp Adelaide Grand Final", "BP", "Adelaide Grand Final")]                         // case-insensitive
[InlineData("2026 Sandown 500 presented by Penrite", "Penrite", "Sandown 500 presented by Penrite")] // only a leading sponsor is removed
[InlineData("2026 ITM", "ITM", "ITM")]                                                              // empty result → title without year
[InlineData("Melbourne SuperSprint", null, "Melbourne SuperSprint")]                                // no year
public void Derive(string title, string? sponsor, string expected) =>
    Assert.Equal(expected, RoundNames.Derive(title, sponsor));

[Theory]
[InlineData("2026-taupo", "taupo")]
[InlineData("2027-bathurst-1000", "bathurst-1000")]
[InlineData("melbourne", "melbourne")]
public void SlugKey(string slug, string expected) => Assert.Equal(expected, RoundNames.SlugKey(slug));
```

Also add `Every_2026_round_has_a_clean_name`. It derives every 2026 calendar entry's name and checks the following:
- none are empty;
- none start with a digit-year;
- Taupō, Adelaide and Perth match the fixture.

The Perth title is "2026 Bosch Power Tools Perth Super 440". Read its `sponsor.name` from the fixture and
assert the result.

- [ ] **Step 2: Run and see them fail** with `dotnet test tests/EventFeedBuilder.Tests`.
  Expected: compile errors for `SponsorName` and `RoundNames`.
- [ ] **Step 3: Implement.** In `ParseCalendar`, read `sponsor.name` when `sponsor` is an object with a
  string `name`. `Derive` removes `^\d{4}\s+`, then a leading sponsor followed by whitespace (ordinal, ignoring
  case), then trims. If the result is empty, it falls back to the title without the year. `SlugKey` removes a
  leading `^\d{4}-`.
- [ ] **Step 4: Run** `dotnet test tests/EventFeedBuilder.Tests`. Expected: all pass.
- [ ] **Step 5: Commit**: `git commit -m "Feed builder: parse sponsor and derive round names"`

### Task 2: Track resolver (location → track and time zone)

**Files:**
- Create: `tools/EventFeedBuilder/TrackResolver.cs`
- Modify: `src/RaceCountdown.Core/Countdown/StartTimeFormatter.cs`. Add
  `public static bool HasAbbreviation(string ianaId)` over the existing `Abbreviations` dictionary.
- Test: `tests/EventFeedBuilder.Tests/TrackResolverTests.cs`

**Interfaces:**
- Produces:
  ```csharp
  public sealed record ResolvedTrack(Track Track, bool ZoneInferred);
  public static class TrackResolver
  {
      // location: "City, REGION" or null. fallbackKey: the round's slug key, used when location is null.
      // instants: every offset-carrying instant seen for rounds at this location (calendar start/end and
      // every session start/end on their event pages, all series).
      public static ResolvedTrack Resolve(string? location, string fallbackKey, IReadOnlyCollection<DateTimeOffset> instants);
      public static string TrackId(string? location, string fallbackKey);
  }
  ```
  Throws `InvalidOperationException` only when no zone matches the instants.

Rules (from the spec):
- **Region table:**

  | Region | Zone | Country |
  |--------|------|---------|
  | NSW, ACT | `Australia/Sydney` | AU |
  | VIC | `Australia/Melbourne` | AU |
  | QLD | `Australia/Brisbane` | AU |
  | SA | `Australia/Adelaide` | AU |
  | WA | `Australia/Perth` | AU |
  | TAS | `Australia/Hobart` | AU |
  | NT | `Australia/Darwin` | AU |
  | NZ | `Pacific/Auckland` | NZ |

  A table zone is used only if `zone.GetUtcOffset(i) == i.Offset` for every instant.
- **Otherwise, infer the zone** (and set `ZoneInferred = true`):

  ```
  if all instants share one offset o and o is whole hours:
      o == 0 ? "Etc/UTC" : $"Etc/GMT{(o > 0 ? "-" : "+")}{Math.Abs(o.Hours)}"     // sign is inverted in Etc/GMT ids
  else:
      candidates = TimeZoneInfo.GetSystemTimeZones(), each mapped to an IANA id
                   (zone.HasIanaId ? zone.Id : TryConvertWindowsIdToIanaId), skipping any that don't map
      take the first, by ordinal id, where !StartTimeFormatter.HasAbbreviation(id)
           and TrackTime.FindZone(id).GetUtcOffset(i) == i.Offset for every instant
      none → throw InvalidOperationException
  ```

- **Track record:**
  - id: `TrackId` slugifies the location, after removing diacritics (`NormalizationForm.FormD`, drop
    `UnicodeCategory.NonSpacingMark`), using `FeedBuilder.Slugify`. "Taupō, NZ" gives `taupo-nz`. A null location
    gives `venue-{fallbackKey}`.
  - name: the text before the comma (or the whole location; or the fallback key when the location is null).
  - location: the location, or `""`.
  - country: from the table; otherwise the trimmed part after the comma if it matches `^[A-Z]{2}$`; otherwise
    `ZZ`.
  - latitude and longitude: `0`.

- [ ] **Step 1: Write failing tests**

```csharp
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
public void A_table_zone_that_disagrees_with_the_source_is_replaced_by_an_inferred_one()
{
    var r = TrackResolver.Resolve("Perth, WA", "perth", [At("2027-05-01T10:00:00+09:00")]);
    Assert.Equal("Etc/GMT-9", r.Track.TimeZoneId);
    Assert.True(r.ZoneInferred);
}

[Fact]
public void A_location_without_a_comma_or_a_null_location_still_resolves()
{
    Assert.Equal("somewhere", TrackResolver.Resolve("Somewhere", "x", [At("2027-01-01T00:00:00+03:00")]).Track.Id);
    Assert.Equal("venue-x", TrackResolver.Resolve(null, "x", [At("2027-01-01T00:00:00+03:00")]).Track.Id);
}

[Fact]
public void Offsets_no_zone_can_produce_throw() =>
    Assert.Throws<InvalidOperationException>(() => TrackResolver.Resolve("Nowhere, ZZ", "n",
        [At("2027-01-01T00:00:00+13:45"), At("2027-01-02T00:00:00+01:15")]));
```

Also add `Every_2026_location_resolves_to_its_table_zone`. For each of the 13 distinct 2026 locations, resolve it
using that entry's `Start` and `End` from the parsed 2026 `calendar.html`, and check:
- the expected table zone;
- `ZoneInferred == false`;
- `TrackTime.FindZone(id)` resolves every inferred id from the tests above.

- [ ] **Step 2: Run and see them fail.** Expected: `TrackResolver` doesn't exist.
- [ ] **Step 3: Implement** `TrackResolver` and `StartTimeFormatter.HasAbbreviation`.
- [ ] **Step 4: Run** both test projects. Expected: all pass. CI runs on Linux; the local run is on Windows.
- [ ] **Step 5: Commit**: `git commit -m "Feed builder: resolve tracks and time zones from calendar locations"`

### Task 3: Core: championship filter and the next-round rule

**Files:**
- Modify: `src/RaceCountdown.Core/Countdown/EventFilter.cs`,
  `src/RaceCountdown.Core/Countdown/NextSessionSelector.cs`,
  `src/RaceCountdown.Core/Countdown/CountdownCalculator.cs`, `src/RaceCountdown.Core/Feed/RefreshPolicy.cs`
- Test: `tests/RaceCountdown.Core.Tests/NextSessionSelectorTests.cs`, `CountdownCalculatorTests.cs`,
  `RefreshPolicyTests.cs`, `TestFeeds.cs`. In `TestFeeds`, add a `Taupo` track and a
  `Round(string slug, string name, string trackId, EventStatus status, DateOnly? start, DateOnly? end, params Session[] races)`
  builder.

**Interfaces:**
- Produces: `EventFilter.ChampionshipRaces` = `new("supercars", null, null, SessionType.Race)`.
- Produces: `public sealed record NextRound(RaceEvent Event, Session? Session);` and
  `public static NextRound? NextSessionSelector.SelectNextRound(EventFeed feed, EventFilter filter, DateTimeOffset now)`.
  `Session` is null when the round has no published times.
- Keep the existing `Select` and `SelectUpcomingUnscheduled` unchanged. They are the 1.0.x behaviour and are used by
  the compatibility test.
- `CountdownCalculator.Calculate` uses `SelectNextRound`:
  - Session not null: Counting, RaceDay or Live, as today.
  - Session null: `AwaitingSchedule` with that event.
  - Result null: `AwaitingSchedule` with `Event = null`.
- `RefreshPolicy.Interval` uses `SelectNextRound(...)?.Session`. `RaceStartedOrFinishedSince` is unchanged.

The rule (spec "Core" steps 1–6). Candidates:
- match the filter;
- `Status != Cancelled`;
- `StartDate != null`.

Finished:
- `Confirmed`: every filter-matching session has `EndUtc <= now`;
- otherwise: `EndDate < DateOnly.FromDateTime(now.UtcDateTime).AddDays(-1)`.

Order by `StartDate`, then id (ordinal), and take the first unfinished round. For a `Confirmed` round, its session
is the earliest matching session with `EndUtc > now`.

- [ ] **Step 1: Write failing tests:**
  - `Counts_down_to_race_1_then_race_2_then_the_next_round`: a round with Saturday and Sunday races, then a later
    round. Check the selected session at four instants: before Race 1; during Race 1; after Race 1 ends; after
    Race 2 ends.
  - `When_race_1_ends_and_race_2_is_the_same_day_the_state_is_race_day_for_race_2`: Calculate at
    `race1.EndUtc` gives `RaceDay` with `Session.Id == "race-2"`. **(Review Focus 2)**
  - `A_round_without_times_blocks_skipping_ahead`: a `DateTba` round with dates before a `Confirmed` round gives
    `AwaitingSchedule` with the `DateTba` event.
  - `A_tba_round_whose_dates_have_passed_is_skipped`
  - `Cancelled_rounds_are_skipped`
  - `Undated_placeholders_are_ignored`: only an undated Bathurst TBA gives `AwaitingSchedule` with
    `Event == null`.
  - `Last_season_rounds_are_skipped_when_two_seasons_are_listed`: finished 2026 rounds and future 2027 rounds give
    the first 2027 round. **(Review Focus 4)**
  - `Refresh_interval_is_hourly_within_a_week_of_any_round_race`
  - `Legacy_bathurst_selection_on_a_season_feed_is_unchanged`: `Select(feed, Bathurst1000MainRace, now)` on a
    multi-round feed returns the Bathurst race. With only an undated Bathurst placeholder,
    `SelectUpcomingUnscheduled` returns it. This is the compatibility test.
  - Update the existing calculator tests that expect the undated Bathurst placeholder as the TBA event: they now
    expect `Event == null`. Change no other expectations. **(Review Focus 5)**
- [ ] **Step 2: Run and see them fail.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `dotnet test tests/RaceCountdown.Core.Tests`. Expected: all pass.
- [ ] **Step 5: Commit**: `git commit -m "Core: follow every championship race in turn"`

### Task 4: Build every round, with fresh fixtures

**Files:**
- Modify: `tools/EventFeedBuilder/FeedBuilder.cs`, `tools/EventFeedBuilder/Program.cs`,
  `tools/EventFeedBuilder/SupercarsSource.cs` (User-Agent), `tools/EventFeedBuilder/FeedOverrides.cs` (doc comment:
  overrides are optional corrections), `feed/overrides.json` (comment only)
- Create: `tests/EventFeedBuilder.Tests/Fixtures/2027/` (`calendar.html` plus one `{slug}.html` per round);
  `Fixtures.SavedOn2027`
- Modify: `tests/EventFeedBuilder.Tests/EventFeedBuilder.Tests.csproj`, if its fixture copy doesn't already include
  subfolders
- Test: `tests/EventFeedBuilder.Tests/FeedBuilderTests.cs`

**Interfaces:**
- Consumes: `RoundNames.Derive` and `SlugKey` (Task 1); `TrackResolver.Resolve` (Task 2).
- Produces: `public sealed record BuildResult(EventFeed Feed, IReadOnlyList<string> Notices);` and
  `FeedBuilder.BuildWithNotices(calendar, sessionsBySlug, overrides, now)`, which has the same parameters as `Build`.
  `Build` keeps its signature and returns `BuildWithNotices(...).Feed`.

Behaviour:
- **Every calendar entry** becomes an event `supercars-{slug}`.
- **Bathurst entries** (`BathurstSlug` matches) keep track `mount-panorama` and name `Bathurst 1000`. The track
  record must still come from the overrides, as today.
- **Other entries:**
  - name: `RoundNames.Derive(entry.Title, entry.SponsorName)`;
  - track: one `TrackResolver.Resolve` per distinct location. The instants are every entry's start and end, plus
    every `SourceSession` start and end, for **all** entries at that location.
- **Tracks in the feed:**
  1. derived tracks;
  2. replaced by any `overrides.Tracks` entry with the same id;
  3. plus any other override tracks;
  4. ordered by id.
- **Sessions and status:** sessions and `Confirmed`/`DateTba` are built as today, in the round's track zone. The
  Bathurst placeholder logic is unchanged.
- **Notices:** each inferred zone adds a notice: `Track '{id}' ({location}): time zone {zone} was worked out from the race times.`
- **`Program.cs`:**
  - fetch the event page for **every** calendar entry;
  - print each notice as `::notice::{text}`;
  - keep exit codes 0, 1 and 2.

- [ ] **Step 1: Save fixtures.** Use the live site, one-off, with a pause. Run from the repo root in Git Bash:

```bash
UA="SupercarsCountdownFeedBuilder/1.1.0 (+https://bigriversoftware.au)"; D=tests/EventFeedBuilder.Tests/Fixtures/2027
mkdir -p "$D" && curl -fsSL -A "$UA" https://www.supercars.com/calendar -o "$D/calendar.html"
for s in $(grep -oE 'slug\\":\\"20[0-9]{2}-[a-z0-9-]+' "$D/calendar.html" | sed 's/.*\\"//' | sort -u); do
  sleep 2; curl -sSL -A "$UA" -o "$D/$s.html" -w "$s %{http_code}\n" "https://www.supercars.com/events/$s"; done
```

  - Delete any page file whose code was 404.
  - Set `Fixtures.SavedOn2027` to the save date.
  - If the live calendar has no 2027 rounds, stop and report back.

- [ ] **Step 2: Write failing tests** in `FeedBuilderTests`. Use 2026 `calendar.html` with `Fixtures.SavedOn`, and
  the `2027/` set with `SavedOn2027`:
  - `Builds_every_2026_round`: 14 events. Every event's track is in `feed.Tracks`. Taupō has name
    `Taupō Super 440`, track `taupo-nz` and zone `Pacific/Auckland`. No notices.
  - `Bathurst_ids_name_and_track_are_unchanged`: `supercars-2026-bathurst-1000`, `Bathurst 1000`,
    `mount-panorama`, track name `Mount Panorama Circuit`.
  - `A_multi_race_round_has_every_championship_race`: from the 2027 set, pick a non-Bathurst round with
    published times. Its sessions equal the page's championship races, in start order, with `Type == Race`.
  - `Rounds_at_the_same_location_share_one_track`: two entries at `Melbourne, VIC` give one track.
  - `A_new_country_is_added_with_a_notice`: synthetic entry `2027-kuala-lumpur`, `Kuala Lumpur, Malaysia`,
    instants at `+08:00`. Expect track `kuala-lumpur-malaysia`, zone `Etc/GMT-8`, and exactly one notice.
  - `A_track_override_replaces_the_derived_track`
  - `Builds_the_2027_season_from_saved_pages`: no exception. Every event has a non-empty name with no leading year.
  - The existing tests stay green. `Fails_without_the_track_in_the_overrides` still applies, to `mount-panorama`.
- [ ] **Step 3: Run and see them fail.**
- [ ] **Step 4: Implement** `BuildWithNotices` and the `Program.cs` changes.
- [ ] **Step 5: Run** `dotnet test tests/EventFeedBuilder.Tests`. Then run
  `dotnet run --project tools/EventFeedBuilder -- --out <scratchpad>/site --source-dir tests/EventFeedBuilder.Tests/Fixtures/2027`.
  Expected: it writes `events.json` and lists every 2027 round.
- [ ] **Step 6: Commit**: `git commit -m "Feed builder: publish every championship round"`

### Task 5: Season-wide publish checks

**Files:**
- Modify: `tools/EventFeedBuilder/PublishChecks.cs`
- Test: `tests/EventFeedBuilder.Tests/PublishChecksTests.cs`

**Interfaces:**
- Consumes: `EventFilter.ChampionshipRaces` and `CountdownCalculator` (Task 3).
- Produces: `public static IEnumerable<string> CheckLostRaces(EventFeed feed, EventFeed previous, IReadOnlySet<string> overriddenEventIds, DateTimeOffset now)`,
  called from `Run` when `previous` is not null.

Behaviour:
- `Run` replaces the Bathurst check. It produces the error
  `There is no future championship race, no upcoming dated round, and no upcoming event marked DateTba.` when
  `CountdownCalculator.Calculate(feed, EventFilter.ChampionshipRaces, now)` is `AwaitingSchedule` with
  `Event == null` **and** no event is an undated `DateTba`.
- `CheckLostRaces` produces
  `Event '{id}' had races in the previous feed but has none now. Add it to overrides.json if this is intended.`
  for each previous `Confirmed` event with a session `StartUtc > now`, whose same-id event in `feed` has zero
  sessions, unless that id is overridden. An id that is missing from `feed` altogether is not an error.
- `IsRaceWeek` uses `EventFilter.ChampionshipRaces` for both `MatchesEvent` and `MatchesSession`.

- [ ] **Step 1: Write failing tests:**
  - `A_round_that_loses_its_races_fails`
  - `An_overridden_round_that_loses_its_races_passes`
  - `A_round_dropped_from_the_calendar_passes`
  - `A_feed_with_only_a_future_dated_tba_round_passes`
  - `A_feed_with_nothing_upcoming_fails`
  - `Race_week_is_any_championship_race_within_7_days`: a non-Bathurst race 3 days ahead gives `true`.
- [ ] **Step 2: Run and see them fail.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `dotnet test tests/EventFeedBuilder.Tests`. Expected: all pass.
- [ ] **Step 5: Commit**: `git commit -m "Feed builder: season-wide publish checks"`

### Task 6: Wording on the page and widgets

**Files:**
- Modify: `src/RaceCountdown.Core/Countdown/CountdownState.cs`,
  `src/RaceCountdown.Core/Countdown/CountdownDisplay.cs`, `src/RaceCountdown.Core/Widgets/WidgetSnapshot.cs`
- Test: `tests/RaceCountdown.Core.Tests/CountdownDisplayTests.cs`, `WidgetSnapshotTests.cs`. Update the
  expectations only in `WidgetCardDataTests.cs` and `TinyWidgetContentTests.cs`.

**Interfaces:**
- Produces: `CountdownState.RaceLabel`, a `string?`. It is `Session.Name` when `Session` is not null and
  `Event.Sessions.Count(s => s.Type == SessionType.Race) > 1`; otherwise null.
- `CountdownDisplay.DefaultTitle = "Next round"`.

Exact copy (spec "Wording"):

| Item | Text |
|------|------|
| `StartTime` | prefixed `"{RaceLabel} · "` when there is a label, e.g. `Race 17 · Sat 11 Apr, 2:35 pm NZST` |
| Target phrase in accessible text | `RaceLabel is null ? $"the {title}" : $"{RaceLabel} of the {title}"` |
| Counting | `"… until {target}"` |
| Race day | `"Race day: … until {target}"` |
| Live | `"{Target} is underway"`, with the first letter capitalised |
| No event | `Detail` = `The next season's calendar has not been published yet`; accessible = `The next round has not been announced` |
| Dated TBA | unchanged |
| Subtitle | the track part is `Location` alone when `Location` starts with `Name`, else `"{Name}, {Location}"` |

- **Subtitle examples:** "Supercars Championship · Taupō, NZ"; "Supercars Championship · Mount Panorama Circuit,
  Bathurst, NSW".
- **`WidgetSnapshot.Title`:** `RaceLabel is null ? name : $"{name} · {RaceLabel}"`. The widget accessible texts use
  the same target phrase as the page.
- **`WidgetSnapshot.DescribeDates(null)`** returns
  `The next season's calendar has not been published yet`. An event without dates still returns
  `Start time to be announced`.

- [ ] **Step 1: Write failing tests:**
  - `Multi_race_round_shows_the_race_in_start_time_and_widget_title`: the widget title is
    `"Taupō Super 440 · Race 17"`, and `StartTime` starts with `"Race 17 · "`.
  - `Single_race_round_shows_no_race_label`: Bathurst.
  - `Subtitle_shows_only_the_location_for_a_derived_track`: `"Supercars Championship · Taupō, NZ"`.
  - `No_round_shows_next_round_tba_with_calendar_text`
  - `Accessible_text_names_the_race`:
    `"3 days, 4 hours, 7 minutes until Race 17 of the Taupō Super 440"`.
- [ ] **Step 2: Run and see them fail.**
- [ ] **Step 3: Implement.** Update the existing expectations that hard-code `Bathurst 1000` as the default title.
- [ ] **Step 4: Run** `dotnet test tests/RaceCountdown.Core.Tests`. Expected: all pass.
- [ ] **Step 5: Commit**: `git commit -m "Core: round and race wording for page and widgets"`

### Task 7: App, widgets and rename

**Files:**
- Switch the filter to `EventFilter.ChampionshipRaces` in:
  - `src/RaceCountdown/ViewModels/CountdownViewModel.cs:23`
  - `src/RaceCountdown/Platforms/Android/Widgets/CountdownWidgetProvider.cs:105`
  - `src/RaceCountdown/Platforms/Windows/Widgets/CountdownWidgetProvider.cs:148`
  - `src/RaceCountdown/Platforms/Windows/Widgets/WindowsFeed.cs:27`
- Change the visible names only:
  - `RaceCountdown.csproj` (`ApplicationTitle`)
  - `App.xaml.cs` (window title)
  - `AppShell.xaml`
  - `Views/CountdownPage.xaml` (page `Title`, the semantic description, footer `Not affiliated with Supercars.`)
  - `Platforms/Android/Resources/values/strings.xml`:
    - `Countdown to the next Supercars race`
    - `Days, hours and minutes to the next Supercars race`
    - `Days to the next Supercars race, then hours and minutes on race day`
  - Android receiver `Label`s: `Supercars Countdown`, `Supercars Countdown (2×2)`, `Supercars Countdown (1×1)`.
    Keep `Name`.
  - `Platforms/Windows/Package.appxmanifest`: every user-visible `DisplayName` and `Description` becomes
    `Supercars Countdown`, `Supercars Countdown widget` or `Countdown to the next Supercars race`. Keep `Identity`,
    `Id`, `Definition Id` and the COM class.
  - Widget templates `small.json`, `medium.json` and `large.json`: tooltip `Open Supercars Countdown`.
  - `Services/FeedHttp.cs`: product token `SupercarsCountdown`.

- [ ] **Step 1: Make the changes.**
- [ ] **Step 2: Check** that
  `grep -rn "Bathurst Countdown\|next Bathurst\|ProductInfoHeaderValue(\"BathurstCountdown" src/RaceCountdown --include=*.cs --include=*.xaml --include=*.xml --include=*.json --include=*.appxmanifest --include=*.csproj | grep -v /obj/ | grep -v /bin/`
  prints nothing. Then check that `grep -rn "BathurstCountdown" src/RaceCountdown/Platforms/Windows/Package.appxmanifest`
  shows only `Identity`, the widget extension `Id`, and `Definition Id`.
- [ ] **Step 3: Build** with `dotnet build src/RaceCountdown -f net10.0-android` and
  `dotnet build src/RaceCountdown -f net10.0-windows10.0.19041.0`. Expected: 0 errors, and no new warnings.
- [ ] **Step 4: Commit**: `git commit -m "App: follow the whole season and rename to Supercars Countdown"`

### Task 8: Keep the publishing job alive

**Files:**
- Modify: `.github/workflows/publish-feed.yml`

Add this job:

```yaml
  keepalive:
    if: always() && github.event_name == 'schedule'
    needs: [build, deploy]
    runs-on: ubuntu-latest
    permissions:
      actions: write
    steps:
      - run: gh workflow enable publish-feed.yml --repo "$GITHUB_REPOSITORY"
        env:
          GH_TOKEN: ${{ github.token }}
```

Update the header comment: it is a daily run, and the keep-alive resets GitHub's 60-day inactivity timer.

- [ ] **Step 1: Edit.**
- [ ] **Step 2: Validate the YAML.** Either `actionlint` if installed, or
  `python -c "import yaml,sys;yaml.safe_load(open(sys.argv[1]))" .github/workflows/publish-feed.yml`.
  Expected: no errors.
- [ ] **Step 3: Commit**: `git commit -m "Publish feed: keep the scheduled workflow enabled"`

### Task 9: Snapshot, docs and version

**Files:**
- Regenerate: `src/RaceCountdown/Resources/Raw/events.snapshot.json`. Copy it from the `events.json` that
  `dotnet run --project tools/EventFeedBuilder -- --out <scratchpad>/site --source-dir tests/EventFeedBuilder.Tests/Fixtures/2027`
  writes.
- Modify: `README.md` (name, features, the "How race data works" section; remove "v1 shows only Bathurst";
  overrides are optional), `feed/README.md` (all rounds, no venue list needed, the keep-alive), and
  `docs/PLAN.md`:
  - D12 becomes "all championship races";
  - §4's v1 filter line;
  - §5.1 step 4 becomes the season-wide check.
- Modify: `docs/DECISIONS.md`. Add a section "Whole season (2026-12-16)" listing:
  - race labels use the season numbering;
  - sponsor stripping, and the "500 at The Bend" case;
  - zones from the region table, otherwise inferred, with a `UTC+hh:mm` label;
  - lat/long `0`, country `ZZ`;
  - a page 404 gives TBA, any other error fails the run;
  - the lost-races check;
  - the API keep-alive, with the heartbeat-commit fallback if it proves not to reset the timer.
- Modify: `src/RaceCountdown/RaceCountdown.csproj`. `ApplicationDisplayVersion` becomes `1.1.0`, and bump
  `ApplicationVersion` the same way commit `8a828c7` did.

- [ ] **Step 1: Make the changes.**
- [ ] **Step 2: Run** both test projects and both app builds. Expected: all green.
- [ ] **Step 3: Commit**: `git commit -m "Docs, snapshot and version for the whole-season countdown"`
