# Subtitle Downloader Plus (Jellyfin plugin)

Search and download subtitles from inside Jellyfin's web client: from the video player, and from movie, season and episode pages. Subtitles are saved as `.srt` files next to the video, so every Jellyfin client can use them.

Fork of [ghahramani/jellyfin-subtitle-downloader](https://github.com/ghahramani/jellyfin-subtitle-downloader) (MIT). It installs as its own plugin. **Uninstall the original first**: both use the same API routes and player button.

Requires Jellyfin 12 (the plugin is built against the 12.0 server libraries).

## Install

1. In Jellyfin, open **Dashboard → Plugins → Repositories** and add:

   ```
   https://raw.githubusercontent.com/AndreasFeldt/jellyfin-subtitle-downloader/main/manifest.json
   ```

2. Open the **Catalog**, install **Subtitle Downloader Plus** and restart Jellyfin.
3. Open **Dashboard → Plugins → Subtitle Downloader Plus** and go through the settings below.

## Set it up

| Setting | What to do |
| --- | --- |
| **OpenSubtitles API key** | Get your own free key at [opensubtitles.com/consumers](https://www.opensubtitles.com/en/consumers). The built-in key is shared with other Jellyfin servers and can stop working. |
| **OpenSubtitles username / password** | Optional. With an account you get more downloads per day. |
| **SubDL API key** | Free at [subdl.com](https://subdl.com). Without a key SubDL is not searched. |
| **Jellyfin's own subtitle providers** | Turn off if a Jellyfin subtitle plugin uses the same OpenSubtitles account: you would get the same results twice. |
| **Default subtitle languages** | Used until a user picks languages themselves. |

**Save and test** saves what you typed and checks the key or login.

## Who may do what

| | Default | Setting |
| --- | --- | --- |
| Search | Every signed-in user | *Searching needs the same permission* |
| Download | Administrators and users with **Allow subtitle management** | *Only users with "Allow subtitle management" may download subtitles* |
| Delete a downloaded subtitle | Administrators and users with **Allow subtitle management** | Always |
| Change settings, test providers | Administrators | Always |

You give a user the permission under **Dashboard → Users → (user) → Profile**.

Limits that always apply:

- A provider you have switched off is never used.
- A video gets at most 30 subtitle files; existing files are never overwritten.
- Each user can run a limited number of whole-season downloads at once (default 2).
- Only subtitles this plugin downloaded can be deleted through it.
- The server only fetches subtitle files over https from named internet hosts, also after redirects.

> **Upgrading from 1.12 or earlier:** downloads used to be open to every signed-in user, and your saved settings keep that. Tick *Only users with "Allow subtitle management" may download subtitles* if you want the new default.

## Use it

- **In the player:** the subtitle button with a small arrow, next to the normal subtitle button. Pick a result and the video continues with the new subtitle.
- **On a movie or episode page:** the subtitle button among the page buttons. Nothing starts playing.
- **On a season page**, or **Whole season** in the search window: downloads the best match for every episode that has no subtitle in the chosen language. It keeps running if you close the window.

In the search window:

- **Perfect sync** means the subtitle was made for exactly your file (file hash). **Release match** means the same release group and source. **Same source** often fits, but not always.
- Search several languages at once; your choice is remembered in the browser.
- Filters: best matches only, hide SDH, hide forced, and one per source.
- **Saved subtitles** lists what the plugin has already saved for the video. **Delete** removes the file from the server.
- A subtitle you already downloaded is used again without counting against your daily limit.

The window follows Jellyfin's display language: English, Swedish, Danish, Norwegian, German or Finnish.

## Sources

- **OpenSubtitles.com**: file hash matching. A daily download limit applies; it is larger with an account.
- **SubDL**: release matching and season packs. For a season download, one pack is fetched and each episode is taken from it when it is at least as good a match as a separate subtitle.
- **Jellyfin's own providers**: whatever subtitle plugins are installed in Jellyfin.

Files that are not UTF-8 are converted, using the usual Windows code page of the subtitle's language.

## Build

Requires the .NET 10 SDK, or Docker.

```bash
./build.sh
```

The zip ends up in `dist/`. To also copy the plugin into a local Jellyfin:

```bash
JELLYFIN_PLUGINS_DIR=/path/to/jellyfin/data/plugins ./build.sh
```

Run the tests:

```bash
dotnet test tests/Jellyfin.Plugin.SubtitleDownloader.Tests
```

## Release

Push a four-part version tag. The `Release` workflow tests and builds the plugin, attaches the zip to a GitHub release and adds the version to `manifest.json` on `main`:

```bash
git tag v1.13.0.0
```

```bash
git push origin v1.13.0.0
```

Jellyfin servers that use the repository above install whatever a release contains, so protect the repository: two-factor authentication on the account and branch protection on `main`.

## License

MIT. See [LICENSE](LICENSE).
