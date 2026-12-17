# Event feed format

This document defines `events.json`, the file the Supercars Countdown app downloads. It lists every field needed
to drive the full countdown (page and widgets) for any track. It is written as a spec for a manual race-entry
web app, which would produce this file instead of, or alongside, the scraper in `tools/EventFeedBuilder`.

Sources of truth, in case this document drifts:

| What | Where |
|------|-------|
| Machine-readable schema | [`feed/events.schema.json`](feed/events.schema.json) |
| Cross-field checks | `src/RaceCountdown.Core/Feed/FeedValidator.cs` |
| Countdown behaviour | `src/RaceCountdown.Core/Countdown/` |
| How the feed is published | [`feed/README.md`](feed/README.md) |

The published URL is `https://bigriversoftware.github.io/RaceCountdown/events.json`. The app trusts nothing that
fails the schema or the cross-field checks below, and keeps its previous copy instead.

## File shape

One JSON object. Every key is required, and unknown keys are rejected (`additionalProperties: false`).
Property names are camelCase.

```jsonc
{
  "schemaVersion": 1,
  "generatedUtc": "2026-12-17T08:00:00Z",
  "series": [ /* Series */ ],
  "tracks":  [ /* Track  */ ],
  "events":  [ /* Event  */ ]   // each Event holds its Sessions
}
```

| Field | Type | Rules |
|-------|------|-------|
| `schemaVersion` | integer | Must be exactly `1`. The app refuses any other version. |
| `generatedUtc` | UTC instant | When the file was written. The app treats a feed older than 14 days as stale if a refresh also fails. Set it on every save. |
| `series` | array of Series | Needs at least `supercars` for the app to follow anything. |
| `tracks` | array of Track | Every `trackId` used by an event must appear here. |
| `events` | array of Event | One entry per round (race meeting). |

## Value formats

These apply wherever a field below names one of these types.

| Type | Format | Example |
|------|--------|---------|
| `id` | Lower-case letters and digits in groups joined by single hyphens: `^[a-z0-9]+(-[a-z0-9]+)*$`. Unique within its list. | `mount-panorama` |
| UTC instant | `yyyy-MM-ddTHH:mm:ssZ`. Whole seconds, a literal `Z`, no offsets or fractions. | `2026-10-11T00:30:00Z` |
| Local date-time | `yyyy-MM-ddTHH:mm:ss`. Track wall-clock time, **no** `Z` or offset. | `2026-10-11T11:30:00` |
| Date | `yyyy-MM-dd`, a track-local calendar date. | `2026-10-11` |
| Duration | `hh:mm:ss`, or `d.hh:mm:ss` for a day or more. | `07:00:00` |
| Colour | `#RRGGBB`, six hex digits. | `#E10600` |

## Series

A racing series. The app currently follows `supercars` only, but other series can sit in the same file.

| Field | Type | Required | Notes |
|-------|------|----------|-------|
| `id` | id | yes | The Supercars series must be `supercars`. The app's filter matches this exact id. |
| `name` | string, 1+ chars | yes | Shown under the countdown title, e.g. `Supercars Championship`. |
| `shortName` | string or `null` | yes (may be `null`) | Compact name, e.g. `Supercars`. |
| `accentColour` | colour | yes | Brand colour, e.g. `#E10600`. |

## Track

A circuit. A track is entered once and shared by every round held there, so a new venue is a new Track record
and nothing more. Nothing else in the app is per-track.

| Field | Type | Required | Notes |
|-------|------|----------|-------|
| `id` | id | yes | Slug of the circuit name, e.g. `hidden-valley-raceway`. Never change it once published, because event ids and the app's cache refer to it. |
| `name` | string, 1+ chars | yes | Shown in the subtitle, e.g. `Mount Panorama Circuit`. |
| `location` | string | yes (may be empty) | Town and state or country, e.g. `Bathurst, NSW`. Shown as `<name>, <location>`. If `location` starts with `name`, only `location` is shown. |
| `countryCode` | string | yes | ISO 3166-1 alpha-2, upper case, e.g. `AU`, `NZ`. Use `ZZ` if unknown. |
| `timeZoneId` | string | yes | **IANA** id of the circuit's zone, e.g. `Australia/Sydney`, `Pacific/Auckland`. Windows ids (`AUS Eastern Standard Time`) are rejected. This is the one field that must be right: it decides whether `startUtc` and `startLocal` agree. |
| `latitude` | number | yes | -90 to 90. Stored for completeness and for working out the zone. The countdown does not read it. |
| `longitude` | number | yes | -180 to 180. As above. |

**Time-zone abbreviations.** The app shows track times as e.g. `11:30 AEDT`. Only these zones have a named
abbreviation: `Australia/Sydney`, `Melbourne`, `Canberra`, `Hobart`, `Brisbane`, `Adelaide`, `Broken_Hill`,
`Darwin`, `Perth`, `Pacific/Auckland`, `Etc/UTC`. Any other zone is valid and displays as `UTC+hh:mm` (for
example `UTC+8`). Adding a name needs a change to `StartTimeFormatter` in the app, not to the feed. A manual-entry
app should warn when the chosen zone is not in this list.

**Zone ids with no `/`** (such as `UTC`) fail the schema. Use `Etc/UTC`.

## Event (a round)

A race meeting at one track, holding its sessions.

| Field | Type | Required | Notes |
|-------|------|----------|-------|
| `id` | id | yes | Convention `<series>-<year>-<track slug>`, e.g. `supercars-2027-hidden-valley-raceway`. A second round at the same track in one season ends `-2`. The Bathurst 1000 is `supercars-<year>-bathurst-1000`, and 1.0.x apps look for it by that name. Never reuse an id for a different round. |
| `seriesId` | id | yes | Must match a Series `id`. |
| `trackId` | id | yes | Must match a Track `id`. |
| `name` | string, 1+ chars | yes | The title on the countdown, with the year removed and the sponsor kept: `ITM Taupō Super 440`. The Bathurst 1000 must contain the text `Bathurst 1000`. |
| `startDate` | date or `null` | yes | First day of the meeting, track-local. `null` only when the round is expected but not yet on the calendar. |
| `endDate` | date or `null` | yes | Last day of the meeting, track-local. Not before `startDate`. |
| `status` | enum | yes | See below. |
| `sessions` | array of Session | yes | Can be empty (and should be unless `Confirmed`). |

### `status`

| Value | Meaning | Dates | Sessions | What the app shows |
|-------|---------|-------|----------|--------------------|
| `Confirmed` | Race times are published. | `startDate` and `endDate` required | At least one `Race` session | A live countdown to the next race. |
| `Provisional` | Dates are on the calendar but may change. | Usually set | Leave empty | Round name and dates with `TBA`. |
| `DateTba` | The round exists but its race time is not published. | Set if known, otherwise `null` | Leave empty | Round name and dates with `TBA`. |
| `Cancelled` | The round will not happen. | Any | Any | Skipped entirely. |

An undated `DateTba` event is ignored by the countdown (it needs a `startDate` to be ordered) but still counts as
"something upcoming" for the publish check. It is how the Bathurst placeholder keeps older apps showing `TBA`.

## Session

One on-track session. Add every race of a round; add other sessions only if you want them recorded (see
"What the countdown reads").

| Field | Type | Required | Notes |
|-------|------|----------|-------|
| `id` | id | yes | Unique within its event, e.g. `race-30`. |
| `name` | string, 1+ chars | yes | The championship's own name for it, e.g. `Race 30`. Shown on the page and widgets when a round has more than one race (`Race 17 of the ITM Taupō Super 440`). Use the season's numbering. |
| `type` | enum | yes | `Practice`, `Qualifying`, `Shootout` or `Race`. Case-sensitive. |
| `startUtc` | UTC instant | yes | The moment all countdown arithmetic uses. |
| `startLocal` | local date-time | yes | The same moment as wall-clock time at the track. Must equal `startUtc` converted to the track's `timeZoneId`. |
| `estimatedDuration` | duration or `null` | yes (may be `null`) | How long the session runs. Sets when the race stops being `live`. If `null`, the race is treated as ending the instant it starts. **Always enter it for a `Race`.** Must be greater than zero. |

### Entering times in a web app

Ask the user for **track-local date and time**, which is how timetables are published, then derive the UTC value:

1. Take `startLocal` from the form, as `yyyy-MM-ddTHH:mm:ss`.
2. Interpret it in the selected track's `timeZoneId` (honouring daylight saving on that date).
3. Convert to UTC and write `startUtc`.

Never ask the user to type both. The feed fails validation if they disagree, which is the usual cause of a rejected
file. Handle the two daylight-saving edge cases explicitly:

- **A time that does not exist** (clocks go forward, e.g. 02:30 on the changeover): reject it.
- **A time that occurs twice** (clocks go back): ask which occurrence.

For `estimatedDuration`, use the figure the championship publishes for the race (the existing Bathurst 1000 entry
uses `07:00:00`).

## What the countdown reads

This is why each field matters, and what an entry error looks like to a user.

1. **Which rounds are considered.** Events whose `seriesId` is `supercars`, whose `status` is not `Cancelled`, and
   which have a `startDate`. They are ordered by `startDate`, then by `id`.
2. **Which round is next.** The first round that has not finished:
   - `Confirmed`: finished when every `Race` session has ended (`startUtc + estimatedDuration` is in the past).
   - `Provisional` or `DateTba`: finished when `endDate` (or `startDate` if no end) is more than a day past.
   - A `Confirmed` round with no `Race` sessions has nothing to count to, so the app skips it.
3. **Which race.** In a `Confirmed` round, the earliest `Race` that has not ended. A round with several races
   counts down to each in turn, so a three-race round needs three `Race` sessions. `Practice`, `Qualifying` and
   `Shootout` sessions are stored but are not counted down to.
4. **Phase** from the time left to `startUtc`:

   | Phase | When |
   |-------|------|
   | Counting | More than 24 hours to the start. |
   | Race day | 24 hours or less to the start. |
   | Live | From `startUtc` until `startUtc + estimatedDuration`. Shows `Green flag h:mm:ss ago`. |
   | Awaiting schedule | The next round is `Provisional`/`DateTba`, or no round remains. Shows `TBA` with the round's dates, or `Next round TBA`. |

5. **Display text.**
   - Title: the event `name`.
   - Subtitle: series `name` · track `name`, `location`.
   - Start time: track time and the viewer's time, e.g. `Sun 11 Oct, 11:30 AEDT · 08:30 AWST (your time)`,
     built from `startUtc` and the track's `timeZoneId`.
   - Race label: the session `name`, only when the round has more than one `Race`.
6. **Refresh rate.** The app re-downloads every 12 hours, and hourly when the next race is within 7 days, so
   a correction published now reaches users within that time.

`countryCode`, `latitude`, `longitude`, `shortName` and `accentColour` are required by the schema but do not
currently change what the countdown shows.

## Validation rules

A file must pass all of these. A web app should check them before it lets the user publish.

**Schema:**

- Every required field is present, none are extra, and each matches its format above.
- A `Confirmed` event has non-null `startDate` and `endDate`.

**Cross-field (from `FeedValidator`):**

1. `schemaVersion` is `1`.
2. No duplicate `id` among series, among tracks, among events, or among one event's sessions.
3. Each track's `timeZoneId` is a zone .NET can find.
4. Each event's `seriesId` and `trackId` exist.
5. `endDate` is not before `startDate`.
6. A `Confirmed` event has both dates.
7. `estimatedDuration`, when present, is greater than zero.
8. `startLocal` parses as `yyyy-MM-ddTHH:mm:ss`.
9. `startLocal` equals `startUtc` converted to the track's zone.
10. The date of `startLocal` lies between the event's `startDate` and `endDate` inclusive.

**Publishing safeguards (from the workflow, relative to the live feed):**

- No race start time moves by more than 7 days.
- No round's start date moves by more than 7 days.
- No round that had upcoming races loses all of them.
- Something is upcoming: a future race, an upcoming dated round or an undated `DateTba` placeholder.

An event placed in `feed/overrides.json` is exempt from the first three. A manual-entry app should warn when the
user moves a time or date by more than 7 days, since the current pipeline will reject it otherwise.

## Fields a web app needs to collect

The minimum set of inputs, so the app can build the whole file:

**Series** (one-off): id, name, short name, accent colour.

**Track** (once per venue, reused): name, location, country, time zone (IANA picker), latitude, longitude. The
id can be generated from the name.

**Round** (once per meeting):

| Input | Becomes |
|-------|---------|
| Series | `seriesId` |
| Track (picked from the list) | `trackId` |
| Round name | `name` |
| First and last day | `startDate`, `endDate` |
| Status | `status` |
| Season year | part of `id` (`<series>-<year>-<track>`, with `-2` for a repeat) |

**Session** (once per race, plus any other sessions wanted):

| Input | Becomes |
|-------|---------|
| Name, e.g. `Race 30` | `name`, and the `id` (`race-30`) |
| Type | `type` |
| Track-local date and time | `startLocal`, and `startUtc` derived from it |
| Duration | `estimatedDuration` |

Generated on save: `schemaVersion` (`1`) and `generatedUtc` (now).

## Examples

### Single-race round (the Bathurst 1000)

```json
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
      "startUtc": "2026-10-11T00:30:00Z",
      "startLocal": "2026-10-11T11:30:00",
      "estimatedDuration": "07:00:00"
    }
  ]
}
```

`11:30` in `Australia/Sydney` on 11 October is daylight time (UTC+11), so the UTC value is `00:30`.

### Complete file with a multi-race round on a track with a half-hour offset

The values below are illustrative, not a published timetable.

```json
{
  "schemaVersion": 1,
  "generatedUtc": "2027-01-05T09:00:00Z",
  "series": [
    { "id": "supercars", "name": "Supercars Championship", "shortName": "Supercars", "accentColour": "#E10600" }
  ],
  "tracks": [
    {
      "id": "hidden-valley-raceway",
      "name": "Hidden Valley Raceway",
      "location": "Darwin, NT",
      "countryCode": "AU",
      "timeZoneId": "Australia/Darwin",
      "latitude": -12.4333,
      "longitude": 130.9
    }
  ],
  "events": [
    {
      "id": "supercars-2027-hidden-valley-raceway",
      "seriesId": "supercars",
      "trackId": "hidden-valley-raceway",
      "name": "Example Darwin Triple Crown",
      "startDate": "2027-06-18",
      "endDate": "2027-06-20",
      "status": "Confirmed",
      "sessions": [
        { "id": "race-13", "name": "Race 13", "type": "Race", "startUtc": "2027-06-19T04:30:00Z", "startLocal": "2027-06-19T14:00:00", "estimatedDuration": "01:00:00" },
        { "id": "race-14", "name": "Race 14", "type": "Race", "startUtc": "2027-06-20T04:00:00Z", "startLocal": "2027-06-20T13:30:00", "estimatedDuration": "01:00:00" }
      ]
    }
  ]
}
```

`Australia/Darwin` is UTC+9:30 all year, so 14:00 local is 04:30 UTC. The page shows `Race 13 of the Example
Darwin Triple Crown`, then moves to `Race 14` once Race 13 has ended.

### Round whose times are not yet published

```json
{
  "id": "supercars-2027-taupo",
  "seriesId": "supercars",
  "trackId": "taupo",
  "name": "ITM Taupō Super 440",
  "startDate": "2027-04-16",
  "endDate": "2027-04-18",
  "status": "DateTba",
  "sessions": []
}
```

The app shows the round name and dates with `TBA` in place of a countdown. When the times are known, change
`status` to `Confirmed` and add the sessions.

## Publishing notes

- Today the GitHub Pages feed is built by `tools/EventFeedBuilder` from racingcalendar.net, which has dates but no
  session times. Manually entered data reaches the app through `feed/overrides.json`, where an event replaces the
  scraped event with the same `id` completely, so a manual entry must restate the whole event (dates, status and
  all sessions), not only the changed fields.
- A web app that writes the full `events.json` itself must also publish `events.schema.json` beside it and keep
  the 1.0.x contract: the `mount-panorama` track and an event whose id is `supercars-<year>-bathurst-1000`.
- Bump `schemaVersion` only for a breaking format change, which also needs a new app release.
