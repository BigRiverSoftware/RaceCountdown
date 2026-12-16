# Supercars Countdown (whole season): task list

Progress tracker for [the implementation plan](2026-12-16-supercars-season-countdown.md).

- Spec: [../specs/2026-12-16-supercars-season-countdown-design.md](../specs/2026-12-16-supercars-season-countdown-design.md)
- Branch: `feature/supercars-season-countdown`
- Method: subagent-driven. A fresh agent does each task, and a separate reviewer checks it before it is
  committed and the next one starts.

Key: `[ ]` not started · `[~]` in progress · `[x]` done (commit noted)

## Stage 1: How the feed reads the calendar

- [ ] **1.1 Round names** (plan Task 1). Read the sponsor field from the calendar, and turn "2026 ITM Taupō
  Super 440" into "Taupō Super 440". Tests cover odd titles: sponsor in a different case, sponsor not at the
  start, no year, title that is only the sponsor.
- [ ] **1.2 Venues and time zones** (plan Task 2). Turn "Taupō, NZ" into a track with the right time zone,
  checked against the site's own UTC offsets. A new country gets its zone worked out from those offsets,
  labelled "UTC+08:00". Tests cover every 2026 venue, a daylight-saving change mid-round, a new country, a
  half-hour offset, and a location with no comma or none at all.

## Stage 2: The countdown rule (shared by the app and widgets)

- [ ] **2.1 Next race, every race in turn** (plan Task 3). Race 1, then Race 2, then the next round. Rounds
  without times aren't skipped, cancelled rounds are, and last season's rounds are ignored when the calendar
  shows two seasons. Includes a test that the old Bathurst-only selection still behaves the same for installed
  1.0.x apps.

## Stage 3: Building and checking the whole-season feed

- [ ] **3.1 Save test copies of the live pages** (plan Task 4, step 1). That's the calendar plus each round's
  page, about 15 page loads with a 2-second pause between them. **If supercars.com doesn't list 2027 rounds yet,
  stop and report back.**
- [ ] **3.2 Build every round into the feed** (plan Task 4). Bathurst keeps its ids so old apps still work. A
  notice appears in the job log when a new venue's time zone was worked out.
- [ ] **3.3 Season-wide publish checks** (plan Task 5). "Something upcoming" now covers the whole season, plus a
  new check: a round that suddenly loses its race times blocks publishing.

## Stage 4: What people see

- [ ] **4.1 Page and widget wording** (plan Task 6). "Taupō Super 440 · Race 17" (the race is shown only when a
  round has more than one), "Supercars Championship · Taupō, NZ", "Next round / TBA" between seasons, and
  screen-reader text that names the race.
- [ ] **4.2 Switch the app over and rename it** (plan Task 7). The app and both sets of widgets follow the whole
  season. Every visible name becomes "Supercars Countdown", and the disclaimer becomes "Not affiliated with
  Supercars." The install ids stay the same. The Android and Windows apps must both build cleanly.

## Stage 5: Publishing and release prep

- [ ] **5.1 Keep the daily job alive** (plan Task 8). Add the GitHub keep-alive step so the job isn't switched off
  after 60 quiet days.
- [ ] **5.2 Built-in data, docs and version** (plan Task 9). Regenerate the race data shipped with the app,
  update the README, feed docs, plan and decisions log, and set the version to 1.1.0.

## Stage 6: Final check

- [ ] **6.1 Whole-branch review.** A reviewer checks the full branch against the spec. Then all tests run and both
  apps build.
- [ ] **6.2 Hand-back.** Summarise what changed, what was tested, and anything that couldn't be verified, such as
  whether the keep-alive actually resets GitHub's 60-day timer. Nothing is pushed or merged.

## Notes

<!-- Problems, deviations from the plan, and decisions made during implementation go here. -->
