using RaceCountdown.Core.Models;

namespace RaceCountdown.Core.Countdown;

public enum CountdownPhase
{
    /// <summary>More than 24 hours before the start.</summary>
    Counting,

    /// <summary>The final 24 hours before the start.</summary>
    RaceDay,

    /// <summary>Between the start and the estimated finish.</summary>
    Live,

    /// <summary>No future race has a published start time; show "TBA" (plan D13).</summary>
    AwaitingSchedule,
}

/// <summary>
/// Everything the page and the widgets need to draw a countdown at one instant.
/// <para>
/// Plan §6 lists "Stale" as a state, but the countdown is still shown when the feed is stale,
/// so it is the <see cref="IsStale"/> flag on top of the other phases.
/// </para>
/// </summary>
/// <param name="Event">The event being counted down to, or for <see cref="CountdownPhase.AwaitingSchedule"/> the next round, whose times are not yet published, if one is known.</param>
/// <param name="Remaining">Time to the start, rounded up to whole seconds. Zero once live or when awaiting a schedule.</param>
/// <param name="Elapsed">Time since the start, rounded down to whole seconds. Zero unless live.</param>
public sealed record CountdownState(
    CountdownPhase Phase,
    RaceEvent? Event,
    Session? Session,
    Track? Track,
    TimeSpan Remaining,
    TimeSpan Elapsed,
    bool IsStale)
{
    /// <summary>
    /// Which race of the round, e.g. "Race 17": the session's name as the feed publishes it. Null when the round has
    /// only one race (Bathurst) or there is no session.
    /// </summary>
    public string? RaceLabel =>
        Session is not null && Event is not null && Event.Sessions.Count(s => s.Type == SessionType.Race) > 1
            ? Session.Name
            : null;

    public int Days => Remaining.Days;

    public int Hours => Remaining.Hours;

    public int Minutes => Remaining.Minutes;

    public int Seconds => Remaining.Seconds;

    /// <summary>
    /// What is being counted down to, for screen readers: "the Bathurst 1000", or "Race 17 of the ITM Taupō Super 440"
    /// when the round has more than one race.
    /// </summary>
    public string DescribeTarget(string title) => RaceLabel is null ? $"the {title}" : $"{RaceLabel} of the {title}";

    /// <summary>The sentence a screen reader hears while awaiting a schedule (shared by the page and widgets).</summary>
    public string DescribeAwaitingSchedule(string title) => Event is null
        ? "The next round has not been announced"
        : $"The next {title} start time has not been announced";

    /// <summary>The sentence a screen reader hears while a race is live.</summary>
    public string DescribeLive(string title) => $"{Capitalise(DescribeTarget(title))} is underway";

    /// <summary>Starts a sentence with a target phrase: "the Bathurst 1000" becomes "The Bathurst 1000".</summary>
    internal static string Capitalise(string text) =>
        text.Length == 0 ? text : $"{char.ToUpperInvariant(text[0])}{text[1..]}";

    /// <summary>
    /// When the phase next changes (start − 24h, start, estimated finish), so widgets can schedule a redraw.
    /// Null when awaiting a schedule.
    /// </summary>
    public DateTimeOffset? NextPhaseChangeUtc => Phase switch
    {
        CountdownPhase.Counting => Session!.StartUtc - CountdownCalculator.RaceDayWindow,
        CountdownPhase.RaceDay => Session!.StartUtc,
        CountdownPhase.Live => Session!.EndUtc,
        _ => null,
    };
}
