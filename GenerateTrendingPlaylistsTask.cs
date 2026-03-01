using Jellyfin.Plugin.TrendingPlaylists.Configuration;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.TrendingPlaylists.ScheduledTasks;

/// <summary>
/// Scheduled task that generates trending playlists from Last.fm data.
/// </summary>
public class GenerateTrendingPlaylistsTask : IScheduledTask
{
    private readonly LastFmClient _lastFmClient;
    private readonly PlaylistManager _playlistManager;
    private readonly ILogger<GenerateTrendingPlaylistsTask> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="GenerateTrendingPlaylistsTask"/> class.
    /// </summary>
    public GenerateTrendingPlaylistsTask(
        LastFmClient lastFmClient,
        PlaylistManager playlistManager,
        ILogger<GenerateTrendingPlaylistsTask> logger)
    {
        _lastFmClient = lastFmClient;
        _playlistManager = playlistManager;
        _logger = logger;
    }

    /// <inheritdoc />
    public string Name => "Generate Trending Playlists";

    /// <inheritdoc />
    public string Key => "TrendingPlaylistsGenerate";

    /// <inheritdoc />
    public string Description => "Fetches trending tracks from Last.fm and creates matching playlists from your library.";

    /// <inheritdoc />
    public string Category => "Trending Playlists";

    /// <inheritdoc />
    public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        var config = Plugin.Instance?.Configuration ?? new PluginConfiguration();

        if (string.IsNullOrWhiteSpace(config.LastFmApiKey))
        {
            _logger.LogError("Last.fm API key is not configured. Please configure the plugin.");
            return;
        }

        progress.Report(0);

        // --- Step 1: Fetch Global Trending ---
        _logger.LogInformation("Fetching global trending tracks from Last.fm");
        var globalTracks = await _lastFmClient.GetGlobalTopTracksAsync(
            config.LastFmApiKey,
            config.PlaylistSize,
            cancellationToken).ConfigureAwait(false);

        progress.Report(25);

        // --- Step 2: Create Global Playlist ---
        _logger.LogInformation("Creating global trending playlist: {Name}", config.GlobalPlaylistName);
        await _playlistManager.CreateOrUpdatePlaylistAsync(
            config.GlobalPlaylistName,
            globalTracks,
            cancellationToken).ConfigureAwait(false);

        progress.Report(50);

        // --- Step 3: Fetch Local Trending ---
        _logger.LogInformation("Fetching local trending tracks for country: {Country}", config.LocalCountry);
        var localTracks = await _lastFmClient.GetLocalTopTracksAsync(
            config.LastFmApiKey,
            config.LocalCountry,
            config.PlaylistSize,
            cancellationToken).ConfigureAwait(false);

        progress.Report(75);

        // --- Step 4: Create Local Playlist ---
        _logger.LogInformation("Creating local trending playlist: {Name}", config.LocalPlaylistName);
        await _playlistManager.CreateOrUpdatePlaylistAsync(
            config.LocalPlaylistName,
            localTracks,
            cancellationToken).ConfigureAwait(false);

        progress.Report(100);
        _logger.LogInformation("Trending playlists generation complete");
    }

    /// <inheritdoc />
    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
    {
        var config = Plugin.Instance?.Configuration ?? new PluginConfiguration();

        return
        [
            new TaskTriggerInfo
            {
                Type = TaskTriggerInfoType.DailyTrigger,
                TimeOfDayTicks = TimeSpan.FromHours(config.ScheduledHour).Ticks
            }
        ];
    }
}
