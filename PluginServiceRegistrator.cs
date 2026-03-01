using Jellyfin.Plugin.TrendingPlaylists.ScheduledTasks;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.TrendingPlaylists;

/// <summary>
/// Registers services with the Jellyfin DI container.
/// </summary>
public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    /// <inheritdoc />
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddHttpClient(nameof(LastFmClient));
        serviceCollection.AddSingleton<LastFmClient>();
        serviceCollection.AddSingleton<PlaylistManager>();
        serviceCollection.AddSingleton<GenerateTrendingPlaylistsTask>();
    }
}
