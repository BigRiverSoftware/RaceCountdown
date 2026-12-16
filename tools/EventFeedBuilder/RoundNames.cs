using System.Text.RegularExpressions;

namespace EventFeedBuilder;

/// <summary>Derives display names and stable keys for rounds.</summary>
public static partial class RoundNames
{
    [GeneratedRegex(@"^\d{4}\s+")]
    private static partial Regex LeadingYear();

    [GeneratedRegex(@"^\d{4}-")]
    private static partial Regex LeadingYearSlug();

    /// <summary>
    /// The title without its leading year: "2026 ITM Taupō Super 440" gives "ITM Taupō Super 440". The sponsor is
    /// part of the round's name and is kept.
    /// </summary>
    public static string Derive(string title)
    {
        var trimmed = title.Trim();
        var name = LeadingYear().Replace(trimmed, "");
        return name.Length == 0 ? trimmed : name;
    }

    /// <summary>The slug without its leading year, so the same round matches across seasons.</summary>
    public static string SlugKey(string slug) => LeadingYearSlug().Replace(slug, "");
}
