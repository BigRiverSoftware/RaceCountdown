# Supercars Countdown (whole season): task list

Progress tracker for [the implementation plan](2026-12-16-supercars-season-countdown.md).

- Spec: [../specs/2026-12-16-supercars-season-countdown-design.md](../specs/2026-12-16-supercars-season-countdown-design.md)
- Branch: `feature/supercars-season-countdown`
- Method: subagent-driven. A fresh agent does each task, and a separate reviewer checks it before it is
  committed and the next one starts.

Key: `[ ]` not started · `[~]` in progress · `[x]` done (commit noted)

## Stage 1: How the feed reads the calendar

- [x] **1.1 Round names** (plan Task 1, commits `d35360b`, then the sponsor change). Turn "2026 ITM Taupō
  Super 440" into "ITM Taupō Super 440": only the year is removed, and the sponsor's name is kept. Tests cover a
  title with no year, nothing after the year, odd casing and every 2026 round.
- [x] **1.2 Venues and time zones** (plan Task 2, commit `284d7ec`). Turn "Taupō, NZ" into a track with the right time zone,
  checked against the site's own UTC offsets. A new country gets its zone worked out from those offsets,
  labelled "UTC+08:00". Tests cover every 2026 venue, a daylight-saving change mid-round, a new country, a
  half-hour offset, and a location with no comma or none at all.

## Stage 2: The countdown rule (shared by the app and widgets)

- [x] **2.1 Next race, every race in turn** (plan Task 3, commits `086e275`, `cfbb33d`). Race 1, then Race 2, then the next round. Rounds
  without times aren't skipped, cancelled rounds are, and last season's rounds are ignored when the calendar
  shows two seasons. Includes a test that the old Bathurst-only selection still behaves the same for installed
  1.0.x apps.

## Stage 3: Building and checking the whole-season feed

- [x] **3.1 Save test copies of the live pages** (plan Task 4, step 1). **Replaced by 3.4** (see Notes):
  supercars.com answers every automated request with a Cloudflare challenge, so the builder now reads
  racingcalendar.net. Trimmed copies of its 2027 and 2028 season pages and two circuit pages are saved in
  `tests/EventFeedBuilder.Tests/Fixtures/racingcalendar/` (commit `203f5b3`).
- [x] **3.2 Build every round into the feed** (plan Task 4, commits `df2417f`, `8f30ed3`; the 2027 saved-pages
  test waits for 3.1). Bathurst keeps its ids so old apps still work. A
  notice appears in the job log when a new venue's time zone was worked out.
- [x] **3.3 Season-wide publish checks** (plan Task 5, commit `cc2dfb2`). "Something upcoming" now covers the whole season, plus a
  new check: a round that suddenly loses its race times blocks publishing.
- [x] **3.4 Read the calendar from racingcalendar.net** (added 2026-12-16, owner's decision, commit `203f5b3`).
  The builder reads this season's and next season's championship pages, plus each venue's circuit page. Every
  round is published with its dates and status `DateTba`, with no race times. A new check blocks a round whose
  start date moves more than 7 days. A live run on 2026-12-16 built 28 rounds (2026 and 2027) and passed every
  check.

## Stage 4: What people see

- [x] **4.1 Page and widget wording** (plan Task 6, commit `9bda569`). "ITM Taupō Super 440 · Race 17" (the race is shown only when a
  round has more than one), "Supercars Championship · Taupō, NZ", "Next round / TBA" between seasons, and
  screen-reader text that names the race.
- [x] **4.2 Switch the app over and rename it** (plan Task 7, commit `65ed692`). The app and both sets of widgets follow the whole
  season. Every visible name becomes "Supercars Countdown", and the disclaimer becomes "Not affiliated with
  Supercars." The install ids stay the same. The Android and Windows apps must both build cleanly.

## Stage 5: Publishing and release prep

- [x] **5.1 Keep the daily job alive** (plan Task 8, commit `79a9d37`). Add the GitHub keep-alive step so the job
  isn't switched off after 60 quiet days. A `keepalive` job runs after every scheduled run, even a failed one.
- [x] **5.2 Built-in data, docs and version** (plan Task 9, commit `8812773`). Regenerate the race data shipped with
  the app, update the README, feed docs, plan and decisions log, and set the version to 1.1.0. The built-in data
  is 28 rounds (2026 and 2027), dates only.

## Stage 6: Final check

- [x] **6.1 Whole-branch review.** A reviewer checks the full branch against the spec. Then all tests run and both
  apps build. Verdict: ready to merge, with no Critical or Important issues. See the Stage 6 notes.
- [x] **6.2 Hand-back.** Summarise what changed, what was tested, and anything that couldn't be verified, such as
  whether the keep-alive actually resets GitHub's 60-day timer. Nothing is pushed or merged.

## Notes

<!-- Problems, deviations from the plan, and decisions made during implementation go here. -->

**Stage 1 (2026-12-16): two changes from the original spec.**

1. **Round names keep the sponsor's name** (owner's decision, after Stage 1 was first done). The first version
   removed the sponsor by matching the calendar's `sponsor.name` word by word. That field is often a logo label
   ("Bosch Power Tools - Event Logo", "bp - event sponsor"), so it was unreliable. Now only the year is removed,
   e.g. "ITM Taupō Super 440", and the sponsor field isn't parsed at all. The spec and plan are updated.
2. **A known Australian state or NZ always gets its own time zone.** The calendar gives wrong UTC offsets for two
   rounds: Launceston, TAS at +11:00 in May (it should be +10:00) and Darwin, NT at +10:00 in June (it should be
   +09:30). The spec said a disagreeing table zone should be replaced by one worked out from the offsets. That
   would have put Darwin on a fixed UTC+10 zone, 30 minutes out. Now the table zone is kept and the mismatch is
   flagged (`ResolvedTrack.OffsetMismatch`). Task 4 must log it as a notice. Zones are worked out only for regions
   that aren't in the table.

**Stage 2 (2026-12-16): one addition to the plan.** Undated placeholders no longer count as the next round, so
a feed between seasons that held only the undated Bathurst placeholder started failing the publish check. That
broke the existing test `A_between_seasons_feed_with_a_placeholder_passes`. `PublishChecks.Run` now accepts an
undated Bathurst `DateTba` placeholder (commit `cfbb33d`). Task 5 (3.3) replaces this check with the season-wide
one, which has the same exemption.

**Stage 3 (2026-12-16): built without the live pages.**

1. **The 2027 pages couldn't be saved.** supercars.com answered the builder's request for `/calendar` with a
   Cloudflare challenge (HTTP 403, "Just a moment..."). Getting past the challenge by posing as a browser was
   ruled out. 3.2 and 3.3 were built and tested with the 2026 calendar. The multi-race test uses made-up race
   times on a 2026 round. Still to do once the pages are saved by hand into `tests/EventFeedBuilder.Tests/Fixtures/2027/`:
   add `Fixtures.SavedOn2027`, the test `Builds_the_2027_season_from_saved_pages`, and a multi-race test against
   a real page. Until then, nobody has checked that the parser reads a real non-Bathurst page with several races.
2. **Offset mismatches are logged.** A track whose source offsets don't match its table zone (Launceston and Darwin
   in 2026) adds the notice `Track '{id}' ({location}): the source's UTC offsets don't match time zone {zone};
   {zone} was kept.` So the 2026 build gives two notices, not none.
3. **Notices are escaped** (`8f30ed3`). Notice text includes the scraped venue name, so `%`, CR and LF are escaped
   before it goes into a `::notice::` line. Otherwise a line break in a venue name could inject GitHub Actions
   commands.
4. **The daily job is switched off.** On 2026-12-16 GitHub listed "Publish feed" as `disabled_inactivity`, with
   the last run on 2026-12-03. That run succeeded, so GitHub's runners could read the site then. The live feed
   hasn't updated since. Task 8 (5.1) adds the keep-alive step.

**Risk for Stage 3:** on 2026-12-16, supercars.com/events/* answered a plain HTTP client with a Cloudflare
challenge (HTTP 403, "Just a moment..."). This may also affect the live fixture fetch in 3.1 and the daily job.

**Stage 3 (2026-12-16, later): the data source changed to racingcalendar.net (3.4, commit `203f5b3`).**

1. **Why.** The owner re-enabled the daily job, and it failed on the same Cloudflare challenge. supercars.com
   now challenges every request that doesn't come from a browser, including `robots.txt`, from GitHub's
   runners and from a home connection alike. Getting past the challenge was ruled out. Wikipedia and
   racingcalendar.net were the only usable sources, and neither publishes race times. The owner chose
   racingcalendar.net.
2. **What the feed loses.** There are no session times, so every round is `DateTba` with an empty session list.
   The app counts down to the round's dates and shows the race time as TBA. A race time can still be added by
   hand: an event in `overrides.json` replaces the round with the same id.
3. **Venues.** A track's id is the site's circuit slug, such as `hidden-valley-raceway`. Its location
   ("Darwin, Northern Territory") and coordinates come from the circuit page. The time zone is looked up from
   the coordinates with the GeoTimeZone package, so the region table and offset checks in `TrackResolver` aren't
   used. A zone the app has no abbreviation for adds a build-log notice. Every 2026 and 2027 venue resolved to the
   expected zone.
4. **Ids.** Rounds are `supercars-{year}-{circuit slug}`. A second round at the same circuit in a season gets
   `-2`. The Bathurst 1000 is matched by name, and it keeps `supercars-{year}-bathurst-1000` and the
   `mount-panorama` track. Only Bathurst was ever published, so no live ids changed.
5. **Community-edited source.** Anyone with an account can edit racingcalendar.net. The new
   `PublishChecks.CheckDateMoves` blocks publishing if a round's start date moves more than 7 days, unless the
   round is in `overrides.json`. Following a security review, all scraped text has line breaks and control
   characters collapsed, so it can't start a workflow command in the job log. Circuit slugs must match
   `^[a-z0-9]+(-[a-z0-9]+)*$`. The Bathurst 1000 must be at Mount Panorama as well as named so, and a season with two
   fails the build. **Known gap:** the date check matches rounds by id, and the id includes the circuit. So an
   edit that changes a round's circuit, or removes a round and adds another, isn't caught. Closing that needs a
   review step for added and removed rounds. That's the owner's call.
6. **Test fix.** JsonSchema.Net registers schemas globally by `$id`, so a second test class that loaded
   `events.schema.json` made 12 tests fail. The schema is now loaded once, in `Fixtures.Schema`.
7. **Left in place.** The supercars.com reader (`SupercarsSource`, `SupercarsParser`, `NextFlightData`,
   `FeedBuilder.BuildWithNotices`, `TrackResolver`) and its tests are unused by `Program.cs` but kept, in case
   supercars.com opens up again. The 2027 supercars.com fixtures and tests in note 1 above are no longer needed.
8. **Effect on later stages.** 4.1's "· Race 17" labels need race sessions, so they won't show until times
   return, either from an override or from a source that has them. 5.2's built-in data will be dates only.
   Run 5.1's keep-alive check against the new source.

**Stage 5 (2026-12-17): done before Stage 4.** 5.1 doesn't depend on Stage 4. 5.2's README and docs describe the
renamed whole-season app, which Stage 4 delivers on this branch. So the docs run ahead of the app until 4.1 and 4.2
are done.

1. **Keep-alive.** The gh CLI source shows that `gh workflow enable publish-feed.yml` (named by file) calls the
   enable API even when the workflow is already on, so the step won't fail on normal days. Whether it resets
   GitHub's 60-day timer can only be seen after 60 quiet days. The fallback (a heartbeat commit to a `keepalive`
   branch) is in `docs/DECISIONS.md` S-10 and `feed/README.md`.
2. **Built-in data from a live run.** The plan's command read the old supercars.com test pages (`Fixtures/2027`,
   never saved). The racingcalendar.net test pages are trimmed, so they can't build a whole feed. The snapshot comes
   from a live run on 2026-12-17, checked against the live feed: 28 rounds, all `DateTba`, every check passed, no
   notices.
3. **Decisions log.** The plan's list was written for supercars.com. `docs/DECISIONS.md` "Whole season" (S-1 to S-12)
   records what was built instead: coordinates-based time zones, circuit-page countries, the racingcalendar.net
   error handling, the date-move check and its known gap.
4. **Version.** `ApplicationDisplayVersion` 1.1.0 and `PackageVersion` 1.1.0.0, as in the 1.0.8.0 bump.
   `ApplicationVersion` stays 1: the release workflows set it from the tag.
5. **Extra doc fixes.** `feed/README.md` described 6-hourly and push-to-dev runs the workflow doesn't have; removed.
   `docs/PLAN.md` §1, §5.1 (steps 1, 4, 6), §5.2 and §14 now match the shipped behaviour.

**Stage 4 (2026-12-17): two additions to the plan.**

1. **The 1×1 widget's screen-reader text.** It built its sentences from the widget title, so a two-race round
   would have read "until the ITM Taupō Super 440 · Race 17". The widget data now carries the same target
   phrase as the page ("Race 17 of the ITM Taupō Super 440"), and the 1×1 widget uses it.
2. **Two more visible names.** The "BATHURST COUNTDOWN" wordmark at the top of the page now reads
   "SUPERCARS COUNTDOWN", and the Windows widget's screenshot text says "Supercars Countdown widget".
3. **What people see today.** The live feed has dates only, so every round shows "TBA" with its dates, and no
   "· Race 17" label appears until race times return (Stage 3 note 8). The labels are covered by tests with
   made-up race times.
4. **Checked:** Core tests 177/177 and builder tests 102/102. Android and Windows both build with no warnings or
   errors, and the built Android manifest has the new labels with the old receiver names. **Not checked:** the app
   on a phone or PC, and the widgets on a home screen or the Widgets Board.
5. **Docs.** The docs from Stage 5 now match the app.

**Stage 6 (2026-12-17): final check.**

1. **Review.** A reviewer read the whole branch (`fd5c63a..c346df1`) against the spec, plan, these notes and
   DECISIONS S-1 to S-12. Verdict: ready to merge, with no Critical or Important issues. It confirmed the following:
   - 1.0.x feed compatibility is kept: Bathurst's ids and `Bathurst1000MainRace` are unchanged.
   - The install ids are unchanged: the Android receiver names and `ApplicationId`, and the Windows Identity, COM GUID and widget ids.
   - The countdown rule is shared by the page and every widget.
   - Scraped text is sanitised and the parser fails closed.
2. **Checked:** `dotnet build RaceCountdown.slnx` builds Android and Windows with 0 warnings and 0 errors. Core tests
   pass 177/177 and builder tests pass 102/102.
3. **Minor points left for the owner** (none block merging):
   - **A placeholder date stops the daily publish.** A round whose dates are "TBC" or "TBA" on racingcalendar.net
     makes `RacingCalendarParser.ParseDates` throw (checked). The job then exits with code 2, so no new feed is
     published until the date is fixed. The previous feed stays live. One option is to skip that round and log
     a notice. The other is to keep failing and document it in `feed/README.md`.
   - **A sponsor change can change ids.** Circuit slugs include sponsor names, for example
     `buckby-motors-symmons-plains-raceway`. If the site re-slugs a venue when its sponsor changes, the round's
     event and track ids change. `CheckDateMoves` then sees a removed round and an added one, which is the known gap
     in Stage 3 note 5. One fix is a notice that lists the round ids added or removed since the previous feed.
   - **An override with no race session is skipped.** A Confirmed round in `overrides.json` that has only
     practice or qualifying sessions is skipped by the countdown, which moves to the next round instead of
     showing TBA. This could be documented where `feed/README.md` explains overrides.
   - **Smaller points.** No page-level test checks the text shown when no round exists. The unused supercars.com
     reader is still maintained. `CountryCode` needs ICU culture data, which isn't a problem today.
4. **Not verified:**
   - The app on a phone or PC, and the widgets on a home screen or the Widgets Board.
   - Installing 1.1.0 over an installed 1.0.x build. The ids were checked by reading the code only.
   - Whether the keep-alive step resets GitHub's 60-day timer. This can only be seen after 60 quiet days; the
     fallback is in S-10.
   - Whether racingcalendar.net's dates and coordinates are accurate.
5. Nothing was pushed or merged.
