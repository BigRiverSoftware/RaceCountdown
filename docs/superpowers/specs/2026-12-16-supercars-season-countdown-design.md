# Supercars Countdown: follow the whole championship season

**Date:** 2026-12-16
**Status:** Draft for review

## Intent

Today the app counts down to one race a year: the Bathurst 1000 main race. The owner wants it to become a
**general Supercars countdown**. It should always count down to the next Supercars Championship race on the
official calendar (<https://www.supercars.com/calendar>), wherever the round is held, and move on by itself as
races finish. The app is renamed **Supercars Countdown**.

New seasons, rounds and venues must flow through **with no code or config changes by anyone**. Checking the
official calendar weekly would be enough for the owner. The existing daily check is kept because it costs
nothing and picks up late time changes.

## Goals

1. The countdown follows **every championship race in turn** (chosen by the owner). In a three-race round it
   counts down to Race 1. When Race 1 finishes it counts down to Race 2, and so on. After the round's last race
   it counts down to the next round's first race.
2. This works for every round on the calendar, at any venue in any country, including venues, countries and
   seasons that don't exist yet. Start times are shown in the user's time zone and in the track's time zone.
3. **Zero upkeep:** round names, venues and time zones are read from the calendar. No hand-kept list of rounds or
   venues. The publishing job keeps itself running.
4. The page and every widget show which round and race they are counting down to.
5. The app name visible to users becomes **Supercars Countdown** on Android, on Windows, and in both widget
   pickers.
6. Installed copies of the current app (Bathurst Countdown 1.0.x) keep working against the new feed, and keep
   counting down to Bathurst until they are updated.
7. The feed still refuses to publish data that fails its checks.

## Non-goals

- **New artwork.** The owner chose to keep the Mount Panorama icon, backgrounds and widget art.
- Support categories (Super2, Carrera Cup and so on), practice, qualifying and shootout sessions.
- Letting the user pick which round or race to follow, or a different event per widget.
- Other racing series.
- Notifications.
- App store listings.
- Circuit names and coordinates. The calendar gives only a location ("Taupō, NZ"), and the app shows that.

## Anti-goals (failure even if it technically works)

- **Skipping a round** because its race times are not published yet, and counting down to a later round instead.
- Anyone having to edit code or config for a new season, round or venue.
- Changing the package name, app id, MSIX identity, Android widget receiver names or the Windows widget
  definition id. Any of these would uninstall the app over the top of itself, or remove widgets people have
  placed.
- Guessing a track's time zone without checking it against the source, or labelling a time with a zone name it
  doesn't belong to (e.g. "AWST" for Kuala Lumpur).
- The feed stopping because a round is somewhere new.
- The app reading supercars.com directly. It only ever downloads the checked feed (the owner chose this over
  on-device reading and over a hybrid).
- Breaking Bathurst Countdown 1.0.x installs that have not updated yet.

## Constraints

- The feed format (`feed/events.schema.json`, `schemaVersion` 1) is shared with installed 1.0.x apps. It stays
  **unchanged**. It already supports many events, tracks and sessions. Track `latitude` and `longitude` remain
  required by the schema but are not used anywhere in the app.
- Installed 1.0.x apps hard-code `EventFilter.Bathurst1000MainRace`: series `supercars`, track `mount-panorama`,
  name contains "Bathurst 1000", session type `Race`. Bathurst events must keep their current ids
  (`supercars-<year>-bathurst-1000`), track id (`mount-panorama`) and name ("Bathurst 1000").
- supercars.com rules from spike S1 still apply: only `/calendar` and `/events/*`, never `/api/`, an honest
  User-Agent, and a 2-second pause between requests.
- What the calendar gives for each round, from the saved 2026 page:
  - `slug`, e.g. `2026-taupo`
  - `title`, e.g. `2026 ITM Taupō Super 440`
  - `sponsor.name`, e.g. `ITM`, or no sponsor
  - `location`, always `City, REGION`, e.g. `Taupō, NZ` or `Tailem Bend, SA`
  - `startDate` and `endDate`, with UTC offsets

  Championship races on an event page are the sessions whose `series.name` ends with "Supercars Championship"
  and whose `type` is `Race`.
- GitHub switches off scheduled workflows in a public repo after **60 days with no repo activity**.

## Approaches considered

**Where the calendar is read**

| Approach | Trade-off | Outcome |
|----------|-----------|---------|
| **A. The existing GitHub Actions job reads supercars.com daily and publishes a checked `events.json` to GitHub Pages. The app downloads that file.** | One reader with checks before anything is published. A site layout change breaks only the job: the app keeps the last good data, and a fix needs no app release. 1.0.x installs keep working. Depends on GitHub, which costs nothing. | **Chosen by the owner.** |
| B. Each copy of the app reads supercars.com weekly | Nothing runs outside the app. But every device downloads about 15 full pages a week, and a site change breaks every installed copy until a store update ships. | Rejected. |
| Hybrid: A, plus the app reads the site if the feed is more than two weeks old | Survives the job being switched off. But both readers have to be built and maintained. | Rejected. |

**What the countdown follows within a round:** every race in turn (chosen). The alternatives were the round's
first race only, then "underway" until the round ends; and the round's first on-track session. The chosen
option keeps a live countdown on screen all weekend.

## Design

### 1. Feed builder (`tools/EventFeedBuilder`)

**Fetch.** Fetch `/calendar`, then the `/events/{slug}` page for **every** calendar entry, not only Bathurst.
Keep the existing 2-second pause. That's about 15 requests per run. Every calendar entry is treated as a
championship round; the 2026 page lists only championship rounds.

**Parse more calendar fields.** `CalendarEntry` gains `SponsorName` (from `sponsor.name`, null when absent).
`Location` is already parsed.

**Round name, derived.**
1. Take `title`.
2. Remove the leading year and space (`^\d{4}\s+`).
3. If there is a sponsor, remove `sponsorName` and the space after it, at the start, ignoring case.
4. Trim what's left.

Examples:
- "2026 ITM Taupō Super 440" with sponsor "ITM" gives "Taupō Super 440".
- "2026 Bathurst 1000" with no sponsor gives "Bathurst 1000".
- "2026 AirTouch 500 at The Bend" with sponsor "AirTouch" gives "500 at The Bend".

That last one reads oddly, but it is accepted: it is what the source says, and it needs no table. If the result is
empty, use the title without the year.

**Track, derived from `location`.**
- **Region → IANA zone and country code.** A small fixed table in code, used first because it gives named zones
  (AEDT, NZDT and so on). New venues in these regions are covered automatically, and locations outside the table
  are handled below, so the table never *needs* changing:

  | Region | Zone | Country |
  |--------|------|---------|
  | NSW | `Australia/Sydney` | AU |
  | ACT | `Australia/Sydney` | AU |
  | VIC | `Australia/Melbourne` | AU |
  | QLD | `Australia/Brisbane` | AU |
  | SA | `Australia/Adelaide` | AU |
  | WA | `Australia/Perth` | AU |
  | TAS | `Australia/Hobart` | AU |
  | NT | `Australia/Darwin` | AU |
  | NZ | `Pacific/Auckland` | NZ |

- **Zone check against the source.** Every instant on the calendar entry and its event page carries a UTC offset.
  Collect them for every round at the location. A table zone is used only if its offset matches at **every** one
  of those instants.
- **Any other location (a new country, an unusual region, or a table zone that doesn't match): work the zone out
  from the offsets. Never fail.** The track's zone is used only to show that location's own race times and
  dates. So any zone whose offset matches at every collected instant gives correct results. The label must not
  claim a name it hasn't earned: the app labels known zones such as "AEDT" (`StartTimeFormatter.Abbreviations`)
  and shows everything else as "UTC+hh:mm". Pick deterministically:
  1. If all the offsets are the same whole number of hours, use the fixed-offset zone `Etc/GMT∓N`. Note the
     inverted sign: UTC+8 is `Etc/GMT-8`.
  2. Otherwise, take the first IANA zone, in ordinal order of id, whose offset matches at every instant and which
     is **not** in `StartTimeFormatter.Abbreviations`. That covers half-hour offsets and daylight saving changes.
  3. If no zone matches at all, which would only happen with corrupt source data, the run fails. That is a data
     error, not a new country.

  Log a notice in the job output whenever a zone is worked out from the offsets, so the owner can see it, but
  don't fail. Example: a Kuala Lumpur round at +08:00 gets `Etc/GMT-8`, and the app shows
  "Sat 12 Jun, 3:00 pm UTC+08:00".

  The implementer must confirm that the ids chosen this way resolve through `TrackTime.FindZone` on Android and
  Windows. Add a test for this.
- **Track record:**
  - id: the location slugified, e.g. `taupo-nz` or `tailem-bend-sa`;
  - name: the city, e.g. "Taupō";
  - location: e.g. "Taupō, NZ";
  - zone: as above;
  - country code: from the table. For other locations, the part after the comma if it is two capital letters,
    otherwise `ZZ`, the ISO code for "unknown". The schema requires a code, but the app never shows it.
  - latitude and longitude: `0` (required by the schema, unused).

  Two rounds in the same city share one track.
- **Bathurst exception, kept for 1.0.x:** a round whose slug matches `*-bathurst-1000` uses the existing
  `mount-panorama` track and the name "Bathurst 1000", as the builder does today. Its track record still comes
  from `overrides.json`.

**`overrides.json` becomes optional corrections only.**
- A `tracks` entry with the same id as a derived track replaces it. This is how Mount Panorama keeps its full
  name and coordinates.
- `events` overrides work as today, for any round.
- Nothing has to be added for a new season, round or venue.

**Build each round** as the builder already builds Bathurst:
- Event id: `supercars-{slug}`. Bathurst's id is therefore unchanged.
- Dates are the calendar dates in the track's zone.
- Sessions: **every** championship race on the page, in start order. Each has its own `estimatedDuration`
  (`endDate − startDate`).
- Status: `Confirmed` when at least one championship race has a start time, otherwise `DateTba` with the round's
  dates.

**Event page problems.**
- **404:** the round is published as `DateTba` with its dates, as today for Bathurst.
- **Any other HTTP error, or a timeout:** the whole run fails (exit code 2, as today), and the next day's run tries
  again. No per-page retry, and no fallback to the previous feed's data.

**Bathurst placeholder.** Keep today's placeholder: when the calendar has no current or future Bathurst 1000, the
builder adds an undated `DateTba` Bathurst event. 1.0.x apps rely on it to show "TBA".

**Publish checks (`PublishChecks`):**
- Keep the schema check, the validator, and the 7-day move check (which already covers every event).
- Replace the Bathurst-only "future race or TBA" check with a season-wide one: there must be at least one future
  championship race, **or** an upcoming dated round that is not cancelled, **or** an undated TBA event.
- **New check:** a round that was `Confirmed` in the previous feed, with races still in the future, and now has
  no races, fails the run unless the round is in the `events` overrides. This stops a parse failure on one page
  from silently turning a round into "TBA".
- `IsRaceWeek` becomes "any championship race within 7 days". The workflow no longer uses `--race-week-only`, but
  the option is kept in step.

**User-Agent:** `SupercarsCountdownFeedBuilder/<version> (+https://bigriversoftware.au)`.

### 2. Publishing job (`.github/workflows/publish-feed.yml`)

- **Schedule:** daily, unchanged (18:17 UTC).
- **Keep-alive:** a final step, run on every scheduled run whether or not the feed was published, re-enables the
  workflow through GitHub's API (`gh workflow enable publish-feed.yml`, with `actions: write` permission). This
  resets the 60-day inactivity timer without any commits.
  - Why not a heartbeat commit: it adds noise to the history, and branch protection on `master` could block it.
  - If testing shows that the API call doesn't reset the timer, fall back to a heartbeat commit to a dedicated
    `keepalive` branch.
- Everything else is unchanged:
  - GitHub-hosted Ubuntu runner;
  - the previous feed is downloaded from the live URL for the move check;
  - output goes to GitHub Pages at <https://bigriversoftware.github.io/RaceCountdown/events.json>;
  - nothing is published if a check fails, and GitHub emails the owner.

### 3. Core (`src/RaceCountdown.Core`)

**Filter.** Add `EventFilter.ChampionshipRaces`: series `supercars`, session type `Race`, any track, any name.
Keep `Bathurst1000MainRace` (the builder's Bathurst handling and compatibility tests still use it).

**Choosing the target: the "next round" rule.** Today's `NextSessionSelector.Select` takes the earliest
unfinished session across all Confirmed events. On its own, that would **skip** a round whose times are not yet
published, which is an anti-goal. The new selection:

1. Candidate rounds: events that match the filter, are **not Cancelled**, and **have a start date**. Undated
   placeholders are not candidates.
2. A round is **finished** when:
   - it is `Confirmed` and every matching race has ended (`EndUtc <= now`), or
   - it is not `Confirmed` (`DateTba` or `Provisional`; the builder never emits `Provisional`, but an
     override might) and its `EndDate` is earlier than today. Use the existing generous comparison: the UTC
     date minus one day. `EndDate` is the **track-local** date (`TrackTime.ToLocalDate(entry.End, zone)` in
     `FeedBuilder.BuildEvent`).
3. Order the unfinished rounds by `StartDate`, then by id. Take the first.
4. If that round is `Confirmed`, the target is its earliest race that has not ended. The phase is Counting, Race
   day or Live, as today.
5. Otherwise the state is `AwaitingSchedule`, with that round as the event, so the page shows its name and dates
   with "TBA".
6. If there are no unfinished rounds, the state is `AwaitingSchedule` with no event ("Next round TBA").

`CountdownCalculator`, `RefreshPolicy.Interval` and `RefreshPolicy.IsDue` all use this rule, so the app still
refreshes straight after each race starts and finishes.

A known edge case: a round where only some of its races have published times is treated as finished once
those races end. The next day's feed adds the later times, and the app's refresh after the finish picks them up.
It is accepted.

### 4. Wording (page and widgets)

- **Title:** the round name, e.g. "Taupō Super 440".
- **Race name:** when the round has **more than one** championship race, show which race. The label is the
  session's name **from the feed as published**, which is the site's season-numbered name (e.g.
  "Taupō Super 440 · Race 17"). It is not renumbered within the round, so no schema, id or model change is
  needed, and it matches what Supercars broadcasts use. On the page it goes next to the start time. On the
  widgets it goes wherever the title is shown. Single-race rounds such as Bathurst don't show "Race 30".
- **Phases between races** use the existing per-race logic, unchanged. While Race 1 runs, the phase is Live for
  Race 1. Once Race 1's estimated end passes, the target is Race 2, and the phase is Race day or Counting
  depending on whether Race 2 is within 24 hours. There is no separate "round underway" state.
- **Subtitle:** "Supercars Championship · Taupō, NZ". When the track name is just the city, show only the
  location. Bathurst keeps "Mount Panorama Circuit, Bathurst, NSW".
- **Accessible text:** names the race, e.g. "3 days, 4 hours, 7 minutes until Race 17 of the Taupō Super 440".
- **TBA for a dated round:** "TBA" with the round's dates, as today for Bathurst.
- **TBA with no round** (between seasons, before the calendar is published): title "Next round", banner "TBA",
  detail "The next season's calendar has not been published yet". Replaces `DefaultTitle = "Bathurst 1000"`.
- **Footer disclaimer:** "Not affiliated with Supercars."
- Live and race-day wording ("RACE UNDERWAY", "RACE DAY") is unchanged.

### 5. Rename to Supercars Countdown

Change only the names people see:
- `ApplicationTitle` in `RaceCountdown.csproj`, the window title, `AppShell` and `CountdownPage` titles, and
  semantic descriptions.
- Android widget receiver `Label`s ("Supercars Countdown", "Supercars Countdown (2×2)", "Supercars Countdown
  (1×1)") and the widget descriptions in `strings.xml`, e.g. "Countdown to the next Supercars race".
- Windows `Package.appxmanifest`: the visible `DisplayName`s and `Description`s, and the widget template
  tooltips ("Open Supercars Countdown").
- App User-Agent product token: `SupercarsCountdown/<version>`.
- README, `feed/README.md`, `docs/PLAN.md` (D12, §4 and §5.1 step 4) and a new `docs/DECISIONS.md` section.
  The docs must no longer say a new venue needs an `overrides.json` entry.

**Must not change:** the app id `au.bigriversoftware.bathurstcountdown`, the MSIX `Identity Name`, the Android
receiver `Name`s, the Windows widget definition id `BathurstCountdown.Countdown`, the COM class id, the feed URL,
or the release artifact names (unless the owner asks).

### 6. Data and tests

- **Fixtures:** save fresh copies of `/calendar` and every round's `/events/{slug}` page into
  `tests/EventFeedBuilder.Tests/Fixtures`. Use the season the live site lists (expected to be 2027). This is a
  one-off fetch of about 15 pages with the 2-second pause. Keep the existing 2026 fixtures for the existing
  tests. The 2026 `calendar.html` also covers every 2026 venue for the derivation tests.
- **Bundled snapshot:** regenerate `Resources/Raw/events.snapshot.json` offline from the fixtures.
- **Builder tests:**
  - **Names:** sponsor stripping, with and without a sponsor, including the "500 at The Bend" case.
  - **Venues:** every 2026 and 2027 location gives the right table zone. An unknown country at a whole-hour
    offset gets `Etc/GMT∓N`. A half-hour or daylight-saving offset gets a matching zone that has no
    abbreviation. A table zone that disagrees with the source falls back to a worked-out zone. Offsets no zone
    can match fail. Every chosen id resolves through `TrackTime.FindZone`.
  - **Rounds:** a multi-race round has all its championship races. A round with no times is `DateTba` with its
    dates.
  - **Bathurst:** ids, name and track are unchanged, and the placeholder still appears between seasons.
  - **Checks:** a round that loses its races fails the run, and a track override replaces the derived track.
- **Core tests:**
  - **Rolling over:** the countdown moves from Race 1 to Race 2 to the next round.
  - **Selection:** a round with no times blocks skipping ahead. Cancelled rounds are skipped. Undated
    placeholders are ignored. "Next round TBA" shows when there are no rounds.
  - **Refresh:** due after each race starts and finishes.
- **Compatibility test:** the new feed, evaluated with `Bathurst1000MainRace`, gives the same Bathurst state a
  1.0.x app would show.
- **Display tests:** the race name appears only for multi-race rounds. Also cover the subtitle when only a
  location is known, and the new TBA wording.

## Left to the implementer

- How the race name fits each widget size. Small widgets may leave it out if it doesn't fit.
- Whether to rename `EventFilter.Bathurst1000MainRace` uses in tests.
- Exact slug rules for track ids. For example, "Taupō" may become `taupo` or `taup`; pick one and normalise the
  diacritics.
- The app version bump (1.1.0 suggested).
