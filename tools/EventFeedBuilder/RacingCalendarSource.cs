using System.Net;

namespace EventFeedBuilder;

/// <summary>Where the racingcalendar.net pages come from: the live site, or saved copies for offline runs.</summary>
public interface IRacingCalendarSource
{
    /// <summary>The championship's season page, or null when the site has no page for that year.</summary>
    Task<string?> GetSeasonAsync(int year, CancellationToken cancellationToken);

    /// <summary>The circuit page, or null when it does not exist.</summary>
    Task<string?> GetCircuitAsync(string slug, CancellationToken cancellationToken);
}

/// <summary>
/// Fetches the season and circuit pages, which robots.txt allows (it only disallows print views), with an honest
/// User-Agent and a pause between requests.
/// </summary>
public sealed class HttpRacingCalendarSource(HttpClient http) : IRacingCalendarSource
{
    public static readonly Uri BaseAddress = new("https://www.racingcalendar.net/");

    public const string ChampionshipPath = "championship/supercars-championship";

    private static readonly TimeSpan PauseBetweenRequests = TimeSpan.FromSeconds(2);

    private bool _hasRequested;

    /// <summary>A client for the site, with the same User-Agent as <see cref="HttpSupercarsSource"/>.</summary>
    public static HttpClient CreateClient()
    {
        var http = HttpSupercarsSource.CreateClient();
        http.BaseAddress = BaseAddress;
        return http;
    }

    public Task<string?> GetSeasonAsync(int year, CancellationToken cancellationToken) =>
        GetAsync($"{ChampionshipPath}/{year}", cancellationToken);

    public Task<string?> GetCircuitAsync(string slug, CancellationToken cancellationToken) =>
        GetAsync($"circuit/{Uri.EscapeDataString(slug)}", cancellationToken);

    private async Task<string?> GetAsync(string path, CancellationToken cancellationToken)
    {
        if (_hasRequested)
        {
            await Task.Delay(PauseBetweenRequests, cancellationToken);
        }

        _hasRequested = true;
        using var response = await http.GetAsync(path, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(cancellationToken);
    }
}

/// <summary>Reads <c>season-{year}.html</c> and <c>circuit-{slug}.html</c> from a folder.</summary>
public sealed class DirectoryRacingCalendarSource(string directory) : IRacingCalendarSource
{
    public Task<string?> GetSeasonAsync(int year, CancellationToken cancellationToken) =>
        ReadAsync($"season-{year}.html", cancellationToken);

    public Task<string?> GetCircuitAsync(string slug, CancellationToken cancellationToken) =>
        ReadAsync($"circuit-{slug}.html", cancellationToken);

    private async Task<string?> ReadAsync(string name, CancellationToken cancellationToken)
    {
        var path = Path.Combine(directory, name);
        return File.Exists(path) ? await File.ReadAllTextAsync(path, cancellationToken) : null;
    }
}
