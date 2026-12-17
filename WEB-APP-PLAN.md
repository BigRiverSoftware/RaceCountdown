# Race entry web app: plan

A brief for a separate web app that lets a person list upcoming Supercars rounds by year and add, edit and remove
their data, chiefly **race start times**. It is written so it can be copied into the new repo. The data format it
produces is defined in [`FEED-FORMAT.md`](FEED-FORMAT.md) and is not repeated here.

Status: not started. Storage is undecided (see [Storage](#storage-undecided)). This plan is built so that decision
can be made later without redoing the app.

## Why

The Supercars Countdown app needs each race's start time. racingcalendar.net gives round dates but no session
times, and the official Supercars site can't be scraped for them. So today every round is published as `DateTba` and
the app shows `TBA` in place of a countdown. This web app is the workaround: a person reads the timetable and
types the times in, and the feed carries them to the app.

## Goals

- See upcoming rounds **grouped by year**, and which of them still need race times.
- **Add, edit and remove** rounds, their sessions (races above all), and the tracks they run at.
- Make it hard to enter a bad time. Take **track-local** times and derive UTC, and run every feed validation rule
  before anything is saved.
- Produce exactly the feed format in `FEED-FORMAT.md`, whichever storage is chosen.

## Non-goals

- Scraping, or any automatic fetching of Supercars data.
- Other series or support categories. The model allows them, but the screens and checks target `supercars`.
- Public access, accounts for fans, or any user-facing countdown.
- Changing the feed format or the Supercars Countdown app.

## Users

A few trusted editors, perhaps only one. There are no roles, no approval workflow and no public pages. Sign-in
depends on the storage choice (a GitHub token, or the API's own login).

## Features

### 1. Upcoming rounds, by year
- A list grouped by season year, with a year picker or tabs, ordered by `startDate`.
- The year is the `startDate` year. A round with no `startDate` is listed under its id's year, or under "Undated".
- Each row shows: round name, track, dates, `status`, and a count of races with times (`2 of 3 races timed`).
- A clear flag on rounds that **need times**: `DateTba` or `Provisional`, or `Confirmed` with no `Race` session.
- Filters: needs times, cancelled hidden by default, past rounds hidden by default.

```
 2027 ▾                               [ + Add round ]
 ─────────────────────────────────────────────────────
  Sat 16 Apr   ITM Taupō Super 440      Taupō         ⚠ Needs times
  Sun 19 Jun   Example Darwin Triple…   Hidden Valley   ✓ 2 of 2 races
  Sun 11 Oct   Bathurst 1000            Mount Panorama  ✓ 1 of 1 races
```

### 2. Edit a round
- Fields: name, track (picked from the list), series, first and last day, status. The id is generated from series,
  year and track (see `FEED-FORMAT.md`) and is read-only once published.
- A sessions table with add, edit and remove. Each row takes name, type, **track-local date and time**, and
  duration. UTC is shown but never typed.
- Changing the track re-derives every session's `startUtc` from its local time, and says so.
- Show the preview the app would display: `Sun 11 Oct, 11:30 AEDT · 08:30 AWST (your time)`.
- Moving an existing time or date by more than 7 days shows a warning (the publish pipeline rejects it unless the
  round is an override).

### 3. Add and remove rounds
- Add a round for a year, optionally starting with no sessions as `DateTba`.
- Remove asks for confirmation. Prefer setting `Cancelled` to deleting for a round that has already been published
  (see the open questions below).

### 4. Tracks
- List, add and edit tracks: name, location, country, IANA time zone, latitude, longitude.
- A time-zone picker that searches IANA ids and warns if the zone has no abbreviation in the app
  (`FEED-FORMAT.md` lists them).
- A track in use by any round can't be deleted.

### 5. Series
- One record (`supercars`) seeded on first use. Editing is possible but rarely needed.

### 6. Validate, review and save
- A live problems list covering **every rule in `FEED-FORMAT.md`** ("Validation rules"). Saving is blocked while any
  rule fails. Warnings (such as a move over 7 days) don't block it.
- A diff of what will change before saving: rounds added, changed or removed.
- Optional: import and export of a full `events.json` for backup and for working offline.

## Data the app works with

Exactly the `events.json` model: series, tracks, events and sessions. The app holds one in-memory copy in that shape,
edits it, validates it and hands it to storage.

Two seeding points matter whichever storage is chosen:

- **The baseline is the published feed**, which already contains every round with its dates and `DateTba`. The app
  should start from that, not from an empty list, so editors fill in times rather than retyping rounds. The live
  feed URL is `https://bigriversoftware.github.io/RaceCountdown/events.json`.
- **Tracks arrive from the feed too.** The scraper derives them from circuit pages, so the app reads them from the
  live feed and lets editors correct them.

## Time handling (needs care)

- Convert the track-local date and time to UTC with the track's IANA zone. Use a library that holds the IANA
  database (the browser's `Intl` or Temporal, or a date library such as Luxon). Don't use a fixed offset.
- Reject a local time that doesn't exist (clocks forward) and ask which occurrence for one that does twice (clocks
  back).
- Store `startUtc` as `yyyy-MM-ddTHH:mm:ssZ` and `startLocal` as `yyyy-MM-ddTHH:mm:ss`. Cover both with unit tests
  across a daylight-saving boundary, including a half-hour zone such as `Australia/Darwin`, and `Australia/Sydney`
  in October.
- The feed's `startLocal` check compares against .NET's conversion. Test the app's output against fixtures taken from
  a valid `events.json`.

## Storage (undecided)

The app talks to storage through one small interface, so either option below slots in:

```ts
interface FeedStore {
  load(): Promise<EventFeed>;                 // baseline plus any saved edits
  save(change: FeedChange): Promise<void>;    // add/replace/remove an event, track or series
}
```

| | A. Keep the feed where it is | B. New API back end |
|---|---|---|
| Source of truth | `feed/overrides.json` in the RaceCountdown repo | An API and database |
| Write path | Commit to the repo (GitHub API), then run **Publish feed** | `PUT`/`DELETE` calls |
| Effect on the app | None: overrides replace scraped events by `id` | The workflow or the Countdown app must read the API (a change to this repo) |
| Auth | GitHub token | The API's own login |
| History and rollback | Git | Has to be built |
| New running cost | None | Hosting and a database |

Consequences of option A that the web app must respect:
- An override **replaces the whole event**, so the app writes the complete round (dates, status and all sessions),
  never a partial edit.
- Overrides are exempt from the three 7-day checks, which are the pipeline's only guard against bad edits. The
  app's own validation and warnings are therefore the main safety net.
- A new track that the scraper can't derive must be added to the `tracks` array in `overrides.json`.
- "Removing" a round that the scraper still produces does nothing, because the scraper will bring it back. Mark it
  `Cancelled` instead. Only an override-only round can truly be removed.

Consequences of option B:
- The API should return and accept the `events.json` shapes unchanged, so `FEED-FORMAT.md` remains the contract.
- The feed workflow (or the app) needs a change to read from it, and the 1.0.x contract still applies (the
  `mount-panorama` track and an event whose id is `supercars-<year>-bathurst-1000`).

## Open questions

1. **Storage:** option A or B? Decide before building the save path. Nothing else depends on it.
2. **Removing a scraped round:** is `Cancelled` acceptable, or does the builder need a way to suppress a round?
   This only matters for option A and would need a change to this repo.
3. **Who edits:** one person or several? This sets how much sign-in and conflict handling is worth building.
4. **Concurrent edits:** two editors saving at once. Option A can use the file's commit SHA to detect it. Option B
   needs a version or timestamp field.
5. **Duration defaults:** whether to suggest `estimatedDuration` from a previous round at the same track.

## Suggested build order

1. **Model and validation.** Types for the feed, plus the validation rules and the local-to-UTC conversion with
   tests. This is the part that has to be right.
2. **Read-only list** of rounds by year from the published feed, with the needs-times flag.
3. **Edit a round and its sessions**, in memory, with live validation and the start-time preview.
4. **Tracks** and **series** screens.
5. **Storage adapter** (A or B), save with a diff, and conflict detection.
6. **Polish:** import and export, filters, the 7-day warnings.

Steps 1 to 4 need no storage decision, so they can start first.
