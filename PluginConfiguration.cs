using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.TrendingPlaylists.Configuration;

/// <summary>
/// Plugin configuration.
/// </summary>
public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>
    /// Gets or sets the Last.fm API key.
    /// </summary>
    public string LastFmApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the country code for local trending (e.g. "united states", "germany").
    /// Uses Last.fm geo.getTopTracks country name format.
    /// </summary>
    public string LocalCountry { get; set; } = "united states";

    /// <summary>
    /// Gets or sets the number of tracks to include in each playlist.
    /// </summary>
    public int PlaylistSize { get; set; } = 50;

    /// <summary>
    /// Gets or sets the name for the global trending playlist.
    /// </summary>
    public string GlobalPlaylistName { get; set; } = "🌍 Global Trending";

    /// <summary>
    /// Gets or sets the name for the local trending playlist.
    /// </summary>
    public string LocalPlaylistName { get; set; } = "📍 Local Trending";

    /// <summary>
    /// Gets or sets the hour of day (0-23) at which the task should run.
    /// </summary>
    public int ScheduledHour { get; set; } = 3;
}
