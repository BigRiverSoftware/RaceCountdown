using System.Text.Json;
using System.Text.Json.Serialization;
using RaceCountdown.Core.Feed;
using RaceCountdown.Core.Models;

namespace EventFeedBuilder;

/// <summary>
/// The hand-curated <c>feed/overrides.json</c>: optional corrections. It holds the series, the Bathurst track,
/// and any other track or event that must replace what the builder works out from the scraped pages (other
/// rounds' tracks are derived from their location, so they need no entry here; one with the same id as a derived
/// track replaces it, and the scraped pages have no coordinates). An override event replaces the scraped event with the same id completely, or is added if there is none.
/// </summary>
public sealed record FeedOverrides(
    IReadOnlyList<Series> Series,
    IReadOnlyList<Track> Tracks,
    IReadOnlyList<RaceEvent> Events)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(), new UtcDateTimeOffsetConverter() },
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static FeedOverrides Parse(string json) =>
        JsonSerializer.Deserialize<FeedOverrides>(json, Options)
            ?? throw new JsonException("overrides.json is empty.");

    public static FeedOverrides Load(string path) => Parse(File.ReadAllText(path));
}
