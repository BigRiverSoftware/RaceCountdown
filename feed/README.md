# Event feed

The app reads `https://bigriversoftware.github.io/RaceCountdown/events.json`. The
[Publish feed](../.github/workflows/publish-feed.yml) workflow builds it from
[racingcalendar.net](https://www.racingcalendar.net/championship/supercars-championship) and the files in this
folder, checks it, and deploys it to GitHub Pages.

| File | Purpose |
|------|---------|
| `events.schema.json` | JSON Schema for `events.json`. Also published next to the feed. |
| `overrides.json` | Hand-curated data: the series, the Mount Panorama track, and optional event corrections. Comments are allowed. |

## What the feed holds
- **Every Supercars Championship round** of this season and next, read from racingcalendar.net's season pages.
  The source has dates but no session times, so each round is published with its name, dates and status
  `DateTba`, and no sessions. The app counts down to the round and shows the race time as TBA.
- **Round names** are the calendar title without its year, sponsor kept, e.g. `ITM Taupō Super 440`.
- **Ids:** `supercars-<year>-<circuit slug>`, e.g. `supercars-2027-hidden-valley-raceway`. A second round at the
  same circuit in a season gets `-2`. The Bathurst 1000 keeps `supercars-<year>-bathurst-1000` and the
  `mount-panorama` track, so installed 1.0.x apps still find it.
- **Tracks** need no list. Each venue's location, country and coordinates come from its circuit page, and its
  time zone is looked up from the coordinates. A new venue or country needs no change here. The job log shows a
  notice when a zone has no abbreviation in the app (it shows as `UTC+hh:mm`) or a country isn't recognised
  (code `ZZ`).

## When the workflow runs
- Daily at 18:17 UTC.
- By hand: **Actions → Publish feed → Run workflow**.

If a check fails, the run fails, GitHub emails you, and the previous feed stays live.

**Keep-alive.** GitHub switches off a scheduled workflow after 60 days with no repository activity. After every
scheduled run, published or not, the `keepalive` job re-enables the workflow through the API
(`gh workflow enable`), which is meant to reset that timer. If the workflow is ever listed as disabled anyway,
re-enable it under **Actions → Publish feed** and add a heartbeat commit to a `keepalive` branch instead (see
`docs/DECISIONS.md`).

## The checks before publishing
- The JSON matches the schema, and every event is valid: `startUtc` matches `startLocal` in the track's zone, and
  races fall inside their round's dates.
- Compared with the live feed:
  - no race start time moves by more than 7 days;
  - no round's start date moves by more than 7 days;
  - no round that had upcoming races loses all of them.
- Something is upcoming: a future race, an upcoming dated round, or an undated `DateTba` placeholder.

An event in `overrides.json` is exempt from the three comparisons. racingcalendar.net is community-edited, so the
date check is the guard against a bad edit. It matches rounds by id, so an edit that changes a round's circuit
isn't caught: check the job log's round list after a calendar change.

## Adding or correcting a race time
Add the whole event to `events` in `overrides.json`. It replaces the built event with the same `id`.

```jsonc
"events": [
  {
    "id": "supercars-2026-bathurst-1000",
    "seriesId": "supercars",
    "trackId": "mount-panorama",
    "name": "Bathurst 1000",
    "startDate": "2026-10-08",
    "endDate": "2026-10-11",
    "status": "Confirmed",
    "sessions": [
      {
        "id": "race-30",
        "name": "Race 30",
        "type": "Race",
        "startUtc": "2026-10-11T00:30:00Z",   // Must match startLocal in the track's time zone.
        "startLocal": "2026-10-11T11:30:00",
        "estimatedDuration": "07:00:00"
      }
    ]
  }
]
```

Name races with the season's numbering (`Race 30`), as the championship does. The override stays in force
until you remove it, so remove it once the round is over or if the round's dates change.

## Running the builder locally

```sh
# Live (fetches two season pages and one page per circuit from racingcalendar.net, 2 seconds apart):
dotnet run --project tools/EventFeedBuilder -- --out site

# Also run the comparisons against the live feed:
curl -fsSL -o previous.json https://bigriversoftware.github.io/RaceCountdown/events.json
dotnet run --project tools/EventFeedBuilder -- --out site --previous previous.json

# Offline, from saved pages (season-<year>.html and circuit-<slug>.html for every circuit):
dotnet run --project tools/EventFeedBuilder -- --out site --source-dir <folder>
```

The test pages in `tests/EventFeedBuilder.Tests/Fixtures/racingcalendar` are trimmed copies for the parser tests,
not a complete set for `--source-dir`.

## When racingcalendar.net changes
The parser tests run against the pages saved in `tests/EventFeedBuilder.Tests/Fixtures/racingcalendar`. If the site
changes and the workflow starts failing, save fresh copies of a season page and a circuit page, fix the parser, and
update the tests.
