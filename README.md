# Jellyfin Trending Playlists Plugin

A Jellyfin 10.11 plugin that generates daily trending playlists by matching Last.fm chart data against your local library.

## Features

- **Global Trending Playlist** — sourced from `chart.gettoptracks` (Last.fm worldwide charts)
- **Local Trending Playlist** — sourced from `geo.gettoptracks` (country-specific charts)
- Tracks are matched against your Jellyfin library by artist + title (case-insensitive, normalized)
- Only songs you actually own are included — no orphaned entries
- Playlists are created fresh daily; existing playlists are updated in-place
- Configurable playlist names, size, country, and daily run time

## Requirements

- Jellyfin 10.11
- .NET 9 SDK (for building)
- A free [Last.fm API key](https://www.last.fm/api/account/create)

## Building

```bash
cd Jellyfin.Plugin.TrendingPlaylists
dotnet build -c Release
```

## Installation

1. Build the plugin (see above)
2. Create the plugin directory in Jellyfin:
   ```
   /var/lib/jellyfin/plugins/TrendingPlaylists_1.0.0.0/
   ```
3. Copy `bin/Release/net9.0/Jellyfin.Plugin.TrendingPlaylists.dll` into that folder
4. Restart Jellyfin
5. Go to **Dashboard → Plugins → Trending Playlists**
6. Enter your Last.fm API key and configure options
7. Save. The task will run at the scheduled hour, or you can trigger it manually from **Dashboard → Scheduled Tasks**

## Configuration Options

| Option | Default | Description |
|--------|---------|-------------|
| Last.fm API Key | _(required)_ | Your personal Last.fm API key |
| Local Country | `united states` | Country name for geo charts (Last.fm format) |
| Playlist Size | `50` | How many tracks to fetch from Last.fm (10–200) |
| Global Playlist Name | `🌍 Global Trending` | Name of the global playlist in Jellyfin |
| Local Playlist Name | `📍 Local Trending` | Name of the local playlist in Jellyfin |
| Daily Run Hour | `3` | Hour (0–23, server time) when the task auto-runs |

## How Matching Works

For each Last.fm track the plugin:
1. Normalizes both the Last.fm title/artist and each library track's metadata (trim, lowercase, smart-quote normalization)
2. Tries an **exact match** on title + artist
3. Falls back to a **partial artist match** (one string contains the other) with exact title

Tracks with no match are silently skipped. Match counts are logged at `Information` level.

## Project Structure

```
Jellyfin.Plugin.TrendingPlaylists/
├── Plugin.cs                          # Plugin entry point & metadata
├── PluginServiceRegistrator.cs        # DI registration
├── LastFmClient.cs                    # Last.fm API client
├── PlaylistManager.cs                 # Library matching & playlist CRUD
├── Configuration/
│   ├── PluginConfiguration.cs         # Config model
│   └── configPage.html                # Admin web UI
└── ScheduledTasks/
    └── GenerateTrendingPlaylistsTask.cs  # Daily scheduled task
```
