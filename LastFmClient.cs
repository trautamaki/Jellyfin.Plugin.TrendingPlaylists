using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.TrendingPlaylists;

/// <summary>
/// Represents a track returned by Last.fm.
/// </summary>
public record LastFmTrack(string Name, string Artist, int Rank, long? Listeners);

/// <summary>
/// Client for interacting with the Last.fm API.
/// </summary>
public class LastFmClient
{
    private const string BaseUrl = "https://ws.audioscrobbler.com/2.0/";
    private readonly HttpClient _httpClient;
    private readonly ILogger<LastFmClient> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="LastFmClient"/> class.
    /// </summary>
    public LastFmClient(IHttpClientFactory httpClientFactory, ILogger<LastFmClient> logger)
    {
        _httpClient = httpClientFactory.CreateClient(nameof(LastFmClient));
        _logger = logger;
    }

    /// <summary>
    /// Gets the global top tracks from Last.fm.
    /// </summary>
    public async Task<List<LastFmTrack>> GetGlobalTopTracksAsync(string apiKey, int limit, CancellationToken cancellationToken)
    {
        var url = $"{BaseUrl}?method=chart.gettoptracks&api_key={apiKey}&format=json&limit={limit}";
        return await FetchTracksAsync(url, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the top tracks for a specific country from Last.fm.
    /// </summary>
    public async Task<List<LastFmTrack>> GetLocalTopTracksAsync(string apiKey, string country, int limit, CancellationToken cancellationToken)
    {
        var encodedCountry = Uri.EscapeDataString(country);
        var url = $"{BaseUrl}?method=geo.gettoptracks&country={encodedCountry}&api_key={apiKey}&format=json&limit={limit}";
        return await FetchTracksAsync(url, cancellationToken).ConfigureAwait(false);
    }

    private async Task<List<LastFmTrack>> FetchTracksAsync(string url, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogDebug("Fetching Last.fm tracks from: {Url}", url);
            var response = await _httpClient.GetStringAsync(url, cancellationToken).ConfigureAwait(false);
            return ParseTracks(response);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "HTTP error fetching Last.fm data");
            return [];
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "JSON parse error for Last.fm response");
            return [];
        }
    }

    private List<LastFmTrack> ParseTracks(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        // Handle error responses
        if (root.TryGetProperty("error", out _))
        {
            var message = root.TryGetProperty("message", out var msg) ? msg.GetString() : "Unknown error";
            _logger.LogError("Last.fm API error: {Message}", message);
            return [];
        }

        JsonElement tracksArray;

        // chart.gettoptracks: { "tracks": { "track": [...] } }
        if (root.TryGetProperty("tracks", out var tracksContainer))
        {
            if (!tracksContainer.TryGetProperty("track", out tracksArray))
            {
                return [];
            }
        }
        // geo.gettoptracks: { "toptracks": { "track": [...] } }
        else if (root.TryGetProperty("toptracks", out var topTracksContainer))
        {
            if (!topTracksContainer.TryGetProperty("track", out tracksArray))
            {
                return [];
            }
        }
        else
        {
            _logger.LogWarning("Unexpected Last.fm response structure");
            return [];
        }

        var result = new List<LastFmTrack>();
        var rank = 1;

        foreach (var trackEl in tracksArray.EnumerateArray())
        {
            var name = trackEl.TryGetProperty("name", out var n) ? n.GetString() : null;

            string? artist = null;
            if (trackEl.TryGetProperty("artist", out var artistEl))
            {
                // artist can be { "name": "..." } or just a string
                artist = artistEl.ValueKind == JsonValueKind.Object
                    ? (artistEl.TryGetProperty("name", out var an) ? an.GetString() : null)
                    : artistEl.GetString();
            }

            long? listeners = null;
            if (trackEl.TryGetProperty("listeners", out var listenersEl) &&
                listenersEl.ValueKind == JsonValueKind.String &&
                long.TryParse(listenersEl.GetString(), out var l))
            {
                listeners = l;
            }

            if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(artist))
            {
                result.Add(new LastFmTrack(name, artist, rank++, listeners));
            }
        }

        _logger.LogDebug("Parsed {Count} tracks from Last.fm", result.Count);
        return result;
    }
}
