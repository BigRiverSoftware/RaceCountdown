using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace EventFeedBuilder;

/// <summary>A round as listed on a racingcalendar.net championship season page. Dates are track-local.</summary>
public sealed record SeasonRound(string CircuitSlug, string CircuitName, string Country, string EventName, DateOnly StartDate, DateOnly EndDate);

/// <summary>A circuit as described on its racingcalendar.net page. <see cref="Location"/> is "Town, Region".</summary>
public sealed record CircuitInfo(string Location, string Country, double Latitude, double Longitude);

/// <summary>
/// Turns racingcalendar.net pages into source records. The site lists each round's dates, circuit and name, but no
/// session times. Anything it cannot read throws <see cref="FormatException"/> so a layout change fails the build
/// instead of publishing a partial calendar.
/// </summary>
public static partial class RacingCalendarParser
{
    private const string EmptySeasonMessage = "No events for this season yet";

    [GeneratedRegex("""<tr\b.*?</tr>""", RegexOptions.Singleline)]
    private static partial Regex TableRow();

    [GeneratedRegex("""
        rc-table-date-td['"]>\s*<span[^>]*>(?<dates>[^<]+)</span>
        .*?alt=['"]Flag\ of\ (?<country>[^'"]+)['"]
        .*?href=['"]/circuit/(?<slug>[^'"]+)['"][^>]*>(?<circuit>[^<]+)</a>
        .*?class=['"]eventname['"]>(?<event>[^<]+)</span>
        """, RegexOptions.Singleline | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Round();

    // "26–28 Feb", "31 Jul–2 Aug", "5 Mar".
    [GeneratedRegex(@"^(?<d1>\d{1,2})(?:\s+(?<m1>[A-Za-z]{3,}))?(?:\s*[–—-]\s*(?<d2>\d{1,2})\s+(?<m2>[A-Za-z]{3,}))?$")]
    private static partial Regex DateRange();

    // Circuit slugs become track and event ids, so they must already match the feed schema's id pattern.
    // \A and \z, not ^ and $: in .NET, $ also matches before a trailing line break.
    [GeneratedRegex(@"\A[a-z0-9]+(?:-[a-z0-9]+)*\z")]
    private static partial Regex Slug();

    // Runs of whitespace or control characters, collapsed to one space. The site is community-edited, and scraped
    // text reaches the job log, where a line break could start a workflow command.
    [GeneratedRegex(@"[\s\p{Cc}]+")]
    private static partial Regex SpaceOrControl();

    [GeneratedRegex("""page-intro-description-subrow[^>]*>(?<place>[^<]*)<a[^>]*>(?<country>[^<]+)</a>""")]
    private static partial Regex CircuitPlace();

    [GeneratedRegex(@"Latitude:</b>\s*(?<lat>-?\d+(?:\.\d+)?).*?Longitude:</b>\s*(?<lon>-?\d+(?:\.\d+)?)", RegexOptions.Singleline)]
    private static partial Regex Coordinates();

    /// <summary>The season's rounds in date order, or none when the site says the season has no events yet.</summary>
    public static IReadOnlyList<SeasonRound> ParseSeason(string html, int year)
    {
        var rows = TableRow().Matches(html).Select(m => m.Value).Where(r => r.Contains("rc-table-date-td")).ToList();
        if (rows.Count == 0)
        {
            return html.Contains(EmptySeasonMessage, StringComparison.Ordinal)
                ? []
                : throw new FormatException($"The {year} season page has no rounds and no empty-season message. The page layout has probably changed.");
        }

        return rows.Select(row => ParseRound(row, year)).OrderBy(r => r.StartDate).ToList();
    }

    public static CircuitInfo ParseCircuit(string html)
    {
        var place = CircuitPlace().Match(html);
        var coordinates = Coordinates().Match(html);
        if (!place.Success || !coordinates.Success)
        {
            throw new FormatException("The circuit page has no location or coordinates. The page layout has probably changed.");
        }

        var location = Text(place.Groups["place"].Value).TrimEnd(',', ' ');
        return new CircuitInfo(
            location,
            Text(place.Groups["country"].Value),
            double.Parse(coordinates.Groups["lat"].Value, CultureInfo.InvariantCulture),
            double.Parse(coordinates.Groups["lon"].Value, CultureInfo.InvariantCulture));
    }

    private static SeasonRound ParseRound(string row, int year)
    {
        var match = Round().Match(row);
        if (!match.Success)
        {
            throw new FormatException($"A {year} round could not be read. The page layout has probably changed.");
        }

        var slug = match.Groups["slug"].Value;
        if (!Slug().IsMatch(slug))
        {
            throw new FormatException($"A {year} round has a circuit link that isn't a plain slug.");
        }

        var (start, end) = ParseDates(Text(match.Groups["dates"].Value), year);
        return new SeasonRound(
            slug,
            Text(match.Groups["circuit"].Value),
            Text(match.Groups["country"].Value),
            Text(match.Groups["event"].Value),
            start,
            end);
    }

    private static (DateOnly Start, DateOnly End) ParseDates(string text, int year)
    {
        var match = DateRange().Match(text);
        if (!match.Success || (!match.Groups["m1"].Success && !match.Groups["m2"].Success))
        {
            throw new FormatException($"Unexpected {year} round dates '{text}'.");
        }

        var endMonth = Month(match.Groups["m2"].Success ? match.Groups["m2"].Value : match.Groups["m1"].Value, text);
        var startMonth = match.Groups["m1"].Success ? Month(match.Groups["m1"].Value, text) : endMonth;
        var startDay = int.Parse(match.Groups["d1"].Value, CultureInfo.InvariantCulture);
        var endDay = match.Groups["d2"].Success ? int.Parse(match.Groups["d2"].Value, CultureInfo.InvariantCulture) : startDay;

        try
        {
            var start = new DateOnly(year, startMonth, startDay);
            // A round that runs over New Year ends in the next year.
            var end = new DateOnly(endMonth < startMonth ? year + 1 : year, endMonth, endDay);
            return end < start ? throw new FormatException($"Round dates '{text}' end before they start.") : (start, end);
        }
        catch (ArgumentOutOfRangeException)
        {
            throw new FormatException($"Round dates '{text}' are not a real date.");
        }
    }

    private static int Month(string name, string text) =>
        DateTime.TryParseExact(name[..3], "MMM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date.Month
            : throw new FormatException($"Unknown month in round dates '{text}'.");

    private static string Text(string html) => SpaceOrControl().Replace(WebUtility.HtmlDecode(html), " ").Trim();
}
