using System.Reflection.Metadata;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Audio;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Playlists;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Tasks;
using MediaBrowser.Model.Playlists;
using Microsoft.Extensions.Logging;

using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Database.Implementations.Enums;
using Jellyfin.Data.Enums;
using Jellyfin.Data;

namespace Jellyfin.Plugin.TrendingPlaylists;

/// <summary>
/// Manages creating and updating Jellyfin playlists.
/// </summary>
public class PlaylistManager
{
    private readonly ILibraryManager _libraryManager;
    private readonly IPlaylistManager _jellyfinPlaylistManager;
    private readonly IUserManager _userManager;
    private readonly ILogger<PlaylistManager> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="PlaylistManager"/> class.
    /// </summary>
    public PlaylistManager(
        ILibraryManager libraryManager,
        IPlaylistManager jellyfinPlaylistManager,
        IUserManager userManager,
        ILogger<PlaylistManager> logger)
    {
        _libraryManager = libraryManager;
        _jellyfinPlaylistManager = jellyfinPlaylistManager;
        _userManager = userManager;
        _logger = logger;
    }

    /// <summary>
    /// Creates or updates a playlist from the given Last.fm tracks.
    /// Only tracks that exist in the Jellyfin library will be included.
    /// </summary>
    /// <param name="playlistName">The name of the playlist to create or update.</param>
    /// <param name="lastFmTracks">Ordered list of Last.fm tracks (rank ascending).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task CreateOrUpdatePlaylistAsync(
        string playlistName,
        List<LastFmTrack> lastFmTracks,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation("Building playlist '{PlaylistName}' from {Count} Last.fm tracks", playlistName, lastFmTracks.Count);

        _logger.LogInformation("Last.fm tracks: {Tracks}", string.Join(", ", lastFmTracks.Select(t => $"{t.Artist} - {t.Name}")));
        // Match Last.fm tracks to Jellyfin library items
        var matchedItems = MatchTracksToLibrary(lastFmTracks);
        _logger.LogInformation("Matched {Matched}/{Total} tracks to library for '{PlaylistName}'", matchedItems.Count, lastFmTracks.Count, playlistName);

        if (matchedItems.Count == 0)
        {
            _logger.LogWarning("No tracks matched for playlist '{PlaylistName}', skipping", playlistName);
            return;
        }

        var adminUser = _userManager.Users.FirstOrDefault(u => u.HasPermission(PermissionKind.IsAdministrator));
        if (adminUser is null)
        {
            _logger.LogError("No administrator user found, cannot create playlist");
            return;
        }

        // Check if playlist already exists
        var existingPlaylist = _libraryManager
            .GetItemList(new InternalItemsQuery
            {
                IncludeItemTypes = [BaseItemKind.Playlist],
                Name = playlistName,
                User = adminUser
            })
            .OfType<Playlist>()
            .FirstOrDefault();

        if (existingPlaylist is not null)
        {
            _logger.LogInformation("Updating existing playlist '{PlaylistName}' (Id: {Id})", playlistName, existingPlaylist.Id);
            await UpdatePlaylistAsync(existingPlaylist, matchedItems, adminUser, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            _logger.LogInformation("Creating new playlist '{PlaylistName}'", playlistName);
            await CreatePlaylistAsync(playlistName, matchedItems, adminUser, cancellationToken).ConfigureAwait(false);
        }
    }

    private List<Audio> MatchTracksToLibrary(List<LastFmTrack> lastFmTracks)
    {
        // Fetch all audio items from library once
        var allAudio = _libraryManager
            .GetItemList(new InternalItemsQuery
            {
                IncludeItemTypes = [BaseItemKind.Audio],
                IsVirtualItem = false
            })
            .OfType<Audio>()
            .ToList();

        _logger.LogDebug("Library contains {Count} audio tracks", allAudio.Count);

        var matched = new List<Audio>();

        foreach (var lfmTrack in lastFmTracks)
        {
            var found = FindBestMatch(allAudio, lfmTrack);
            if (found is not null)
            {
                matched.Add(found);
            }
            else
            {
                _logger.LogDebug("No library match for: {Artist} - {Track}", lfmTrack.Artist, lfmTrack.Name);
            }
        }

        return matched;
    }

    private static Audio? FindBestMatch(List<Audio> library, LastFmTrack lfmTrack)
    {
        var trackName = Normalize(lfmTrack.Name);
        var artistName = Normalize(lfmTrack.Artist);

        // First pass: exact normalized match on both title and artist
        var exact = library.FirstOrDefault(a =>
            Normalize(a.Name) == trackName &&
            a.Artists.Any(ar => Normalize(ar) == artistName));

        if (exact is not null)
        {
            return exact;
        }

        // Second pass: title exact, artist contains
        var loose = library.FirstOrDefault(a =>
            Normalize(a.Name) == trackName &&
            a.Artists.Any(ar => Normalize(ar).Contains(artistName) || artistName.Contains(Normalize(ar))));

        return loose;
    }

    private static string Normalize(string input)
        => input.Trim().ToLowerInvariant()
                .Replace("'", "'", StringComparison.Ordinal)
                .Replace("`", "'", StringComparison.Ordinal);

    private async Task CreatePlaylistAsync(string name, List<Audio> tracks, User adminUser, CancellationToken cancellationToken)
    {
        var request = new PlaylistCreationRequest
        {
            Name = name,
            ItemIdList = tracks.Select(t => t.Id).ToArray(),
            UserId = adminUser.Id,
            MediaType = MediaType.Audio
        };

        var result = await _jellyfinPlaylistManager.CreatePlaylist(request).ConfigureAwait(false);

        if (_libraryManager.GetItemById(result.Id) is Playlist playlist)
        {
            playlist.OpenAccess = true;
            playlist.Tags = ["trending"];
            await _libraryManager.UpdateItemAsync(playlist, playlist.GetParent(), ItemUpdateType.MetadataEdit, CancellationToken.None);
        }

        _logger.LogInformation("Created playlist '{Name}' with Id: {Id}", name, result.Id);
    }

    private async Task UpdatePlaylistAsync(Playlist playlist, List<Audio> tracks, User adminUser, CancellationToken cancellationToken)
    {
        // Remove all existing items
        var linkedChildren = playlist.LinkedChildren;
        if (linkedChildren.Length > 0)
        {
            var entryIds = linkedChildren
                .Where(c => c.ItemId.HasValue)
                .Select(c => c.ItemId!.Value.ToString("N"))
                .ToArray();

            foreach (var entryId in entryIds)
            {
                await _jellyfinPlaylistManager.RemoveItemFromPlaylistAsync(
                    playlist.Id.ToString("N"),
                    new[] { entryId })
                    .ConfigureAwait(false);
            }
        }

        // Add new items in order
        if (tracks.Count > 0)
        {
            await _jellyfinPlaylistManager.AddItemToPlaylistAsync(
                playlist.Id,
                tracks.Select(t => t.Id).ToArray(),
                adminUser.Id)
                .ConfigureAwait(false);
        }

        playlist.OpenAccess = true;
        playlist.Tags = ["trending"];
        await _libraryManager.UpdateItemAsync(playlist, playlist.GetParent(), ItemUpdateType.MetadataEdit, cancellationToken).ConfigureAwait(false);

        _logger.LogInformation("Updated playlist '{Name}' with {Count} tracks", playlist.Name, tracks.Count);
    }
}
