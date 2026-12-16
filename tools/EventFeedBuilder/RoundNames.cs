using System.Text.RegularExpressions;

namespace EventFeedBuilder;

/// <summary>
/// Derives display names and stable keys for rounds. Sponsors are matched word by word, not as a whole string,
/// because the source's sponsor names are often logo labels ("Penrite Event Logo", "bp - event sponsor").
/// </summary>
public static partial class RoundNames
{
    [GeneratedRegex(@"^\d{4}\s+")]
    private static partial Regex LeadingYear();

    [GeneratedRegex(@"^\d{4}-")]
    private static partial Regex LeadingYearSlug();

    /// <summary>The title without its leading year and leading sponsor words.</summary>
    public static string Derive(string title, string? sponsorName)
    {
        var withoutYear = LeadingYear().Replace(title, "").Trim();

        var titleWords = Split(withoutYear);
        var sponsorWords = Split(sponsorName);

        var matched = 0;
        while (matched < titleWords.Length && matched < sponsorWords.Length
               && string.Equals(titleWords[matched], sponsorWords[matched], StringComparison.OrdinalIgnoreCase))
        {
            matched++;
        }

        var name = string.Join(' ', titleWords.Skip(matched));
        return name.Length == 0 ? withoutYear : name;
    }

    /// <summary>The slug without its leading year, so the same round matches across seasons.</summary>
    public static string SlugKey(string slug) => LeadingYearSlug().Replace(slug, "");

    private static string[] Split(string? text) =>
        (text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
}
