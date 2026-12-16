using RaceCountdown.Core.Models;

namespace RaceCountdown.Core.Countdown;

public sealed record CountdownTarget(RaceEvent Event, Session Session);

/// <summary>
/// The round a countdown follows. <see cref="Session"/> is null when the round has no published times yet.
/// </summary>
public sealed record NextRound(RaceEvent Event, Session? Session);

public static class NextSessionSelector
{
    /// <summary>
    /// The next round to count down to: the first round, by start date, that has not finished. Cancelled rounds and
    /// rounds without a start date are ignored. A Confirmed round has finished when all its matching sessions have
    /// ended, and its session is the earliest one still to finish. Any other round (provisional or date TBA) has
    /// finished when its end date is more than a day past, and has no session, so it holds the countdown until its
    /// times are published. Null when no round remains.
    /// </summary>
    public static NextRound? SelectNextRound(EventFeed feed, EventFilter filter, DateTimeOffset now)
    {
        // Compare dates generously (UTC date minus one day) so a round is not dropped early in any time zone.
        var earliestEndDate = DateOnly.FromDateTime(now.UtcDateTime).AddDays(-1);

        foreach (var ev in feed.Events
                     .Where(e => e.Status != EventStatus.Cancelled && e.StartDate is not null && filter.MatchesEvent(e))
                     .OrderBy(e => e.StartDate)
                     .ThenBy(e => e.Id, StringComparer.Ordinal))
        {
            if (ev.Status == EventStatus.Confirmed)
            {
                var session = ev.Sessions
                    .Where(s => filter.MatchesSession(s) && s.EndUtc > now)
                    .OrderBy(s => s.StartUtc)
                    .ThenBy(s => s.Id, StringComparer.Ordinal)
                    .FirstOrDefault();
                if (session is not null)
                {
                    return new NextRound(ev, session);
                }
            }
            else if ((ev.EndDate ?? ev.StartDate) >= earliestEndDate)
            {
                return new NextRound(ev, null);
            }
        }

        return null;
    }

    /// <summary>
    /// The earliest matching session in a Confirmed event that has not finished yet
    /// (<c>StartUtc + EstimatedDuration &gt; now</c>), or null when there is none.
    /// </summary>
    public static CountdownTarget? Select(EventFeed feed, EventFilter filter, DateTimeOffset now) =>
        feed.Events
            .Where(e => e.Status == EventStatus.Confirmed && filter.MatchesEvent(e))
            .SelectMany(e => e.Sessions
                .Where(s => filter.MatchesSession(s) && s.EndUtc > now)
                .Select(s => new CountdownTarget(e, s)))
            .OrderBy(t => t.Session.StartUtc)
            .FirstOrDefault();

    /// <summary>
    /// When nothing can be counted down to: the matching event expected next (TBA or provisional),
    /// so the UI can show its dates if they are known. Null when there is none.
    /// </summary>
    public static RaceEvent? SelectUpcomingUnscheduled(EventFeed feed, EventFilter filter, DateTimeOffset now)
    {
        // Compare dates generously (UTC date minus one day) so an event is not dropped early in any time zone.
        var earliestEndDate = DateOnly.FromDateTime(now.UtcDateTime).AddDays(-1);

        return feed.Events
            .Where(e => e.Status is EventStatus.DateTba or EventStatus.Provisional
                        && filter.MatchesEvent(e)
                        && (e.EndDate is null || e.EndDate >= earliestEndDate))
            .OrderBy(e => e.StartDate ?? DateOnly.MaxValue)
            .FirstOrDefault();
    }
}
