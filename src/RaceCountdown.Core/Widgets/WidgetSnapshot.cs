using System.Globalization;
using RaceCountdown.Core.Countdown;
using RaceCountdown.Core.Models;

namespace RaceCountdown.Core.Widgets;

/// <summary>
/// Platform-neutral, ready-to-draw widget content (plan §8.1). The Android and Windows widgets render
/// this and contain no countdown logic of their own.
/// </summary>
/// <param name="Title">Round name, with the race when the round has more than one, e.g. "Bathurst 1000" or "ITM Taupō Super 440 · Race 17".</param>
/// <param name="Target">What screen readers hear is being counted down to, e.g. "the Bathurst 1000" or "Race 17 of the ITM Taupō Super 440".</param>
/// <param name="Days">Whole days to go while counting; null in the other phases.</param>
/// <param name="Hours">Hours to go after the whole days while counting; null in the other phases.</param>
/// <param name="Minutes">Minutes to go after the whole hours while counting; null in the other phases.</param>
/// <param name="Headline">The large text: "12 days", "04:12", "RACE UNDERWAY" or "TBA".</param>
/// <param name="Detail">The smaller line under the headline, to the minute ("04h 07m"), for widgets redrawn every minute.</param>
/// <param name="ShortDetail">The same line for the Android widget, which is not redrawn each minute while live (see <see cref="WidgetSchedule"/>).</param>
/// <param name="AccessibleText">A full sentence for screen readers.</param>
/// <param name="TargetUtc">The race start, for the Android chronometer; null when awaiting a schedule.</param>
/// <param name="NextPhaseChangeUtc">When the widget must be redrawn because the phase changes.</param>
public sealed record WidgetSnapshot(
    CountdownPhase Phase,
    string Title,
    string Target,
    int? Days,
    int? Hours,
    int? Minutes,
    string Headline,
    string Detail,
    string ShortDetail,
    string AccessibleText,
    DateTimeOffset? TargetUtc,
    DateTimeOffset? NextPhaseChangeUtc,
    bool IsStale)
{
    /// <summary>True while counting, when the widgets show the days / hours / minutes segments.</summary>
    public bool ShowsSegments => Days is not null;

    /// <summary>The days segment, e.g. "13"; empty unless <see cref="ShowsSegments"/>.</summary>
    public string DaysText => Days?.ToString(CultureInfo.InvariantCulture) ?? "";

    /// <summary>The hours segment, e.g. "04"; empty unless <see cref="ShowsSegments"/>.</summary>
    public string HoursText => Hours?.ToString("00", CultureInfo.InvariantCulture) ?? "";

    /// <summary>The minutes segment, e.g. "07"; empty unless <see cref="ShowsSegments"/>.</summary>
    public string MinutesText => Minutes?.ToString("00", CultureInfo.InvariantCulture) ?? "";

    /// <summary>The big text on the smallest (2×1) widget: "13d 04h 07m", or a short word.</summary>
    public string CompactHeadline => ShowsSegments ? $"{DaysText}d {HoursText}h {MinutesText}m" : Phase switch
    {
        CountdownPhase.Live => "LIVE",
        CountdownPhase.AwaitingSchedule => "TBA",
        _ => Headline,
    };

    /// <summary>The caption under <see cref="CompactHeadline"/>.</summary>
    public string CompactCaption => ShowsSegments
        ? "TO GO"
        : Phase switch
        {
            CountdownPhase.RaceDay => "RACE DAY",
            CountdownPhase.Live => "RACE UNDERWAY",
            _ => Title.ToUpperInvariant(),
        };

    public static WidgetSnapshot Create(CountdownState state, string fallbackTitle)
    {
        var name = state.Event?.Name ?? fallbackTitle;
        var title = state.RaceLabel is { } raceLabel ? $"{name} · {raceLabel}" : name;
        var target = state.DescribeTarget(name);
        var inv = CultureInfo.InvariantCulture;

        return state.Phase switch
        {
            CountdownPhase.Counting => new WidgetSnapshot(
                state.Phase,
                title,
                target,
                state.Days,
                state.Hours,
                state.Minutes,
                Plural(state.Days, "day"),
                string.Format(inv, "{0:00}h {1:00}m", state.Hours, state.Minutes),
                string.Format(inv, "{0:00}h {1:00}m", state.Hours, state.Minutes),
                $"{Plural(state.Days, "day")}, {Plural(state.Hours, "hour")}, {Plural(state.Minutes, "minute")} until {target}",
                state.Session!.StartUtc,
                state.NextPhaseChangeUtc,
                state.IsStale),

            CountdownPhase.RaceDay => new WidgetSnapshot(
                state.Phase,
                title,
                target,
                Days: null,
                Hours: null,
                Minutes: null,
                string.Format(inv, "{0:00}:{1:00}", (int)state.Remaining.TotalHours, state.Minutes),
                "RACE DAY",
                "RACE DAY",
                $"Race day: {Plural((int)state.Remaining.TotalHours, "hour")}, {Plural(state.Minutes, "minute")} until {target}",
                state.Session!.StartUtc,
                state.NextPhaseChangeUtc,
                state.IsStale),

            CountdownPhase.Live => new WidgetSnapshot(
                state.Phase,
                title,
                target,
                Days: null,
                Hours: null,
                Minutes: null,
                "RACE UNDERWAY",
                string.Format(inv, "Green flag {0}:{1:00} ago", (int)state.Elapsed.TotalHours, state.Elapsed.Minutes),
                "The green flag has dropped",
                state.DescribeLive(name),
                state.Session!.StartUtc,
                state.NextPhaseChangeUtc,
                state.IsStale),

            _ => new WidgetSnapshot(
                state.Phase,
                title,
                target,
                Days: null,
                Hours: null,
                Minutes: null,
                "TBA",
                DescribeDates(state.Event),
                DescribeDates(state.Event),
                state.DescribeAwaitingSchedule(name),
                TargetUtc: null,
                NextPhaseChangeUtc: null,
                state.IsStale),
        };
    }

    internal static string DescribeDates(RaceEvent? ev)
    {
        if (ev is null)
        {
            return CountdownDisplay.NoCalendarText;
        }

        if (ev.StartDate is not { } start || ev.EndDate is not { } end)
        {
            return "Start time to be announced";
        }

        var inv = CultureInfo.InvariantCulture;
        return start.Month == end.Month
            ? string.Format(inv, "{0:%d}–{1:d MMM yyyy}", start, end)
            : string.Format(inv, "{0:d MMM}–{1:d MMM yyyy}", start, end);
    }

    private static string Plural(int count, string unit) => count == 1 ? $"1 {unit}" : $"{count} {unit}s";
}
