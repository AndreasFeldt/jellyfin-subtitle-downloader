using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.SubtitleDownloader.Configuration;

/// <summary>
/// Plugin configuration for Subtitle Downloader.
/// </summary>
public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>
    /// Gets or sets a value indicating whether OpenSubtitles provider is enabled.
    /// </summary>
    public bool OpenSubtitlesEnabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the OpenSubtitles.com API key.
    /// Defaults to the official Jellyfin client API key.
    /// </summary>
    public string OpenSubtitlesApiKey { get; set; } = "gUCLWGoAg2PmyseoTM0INFFVPcDCeDlT";

    /// <summary>
    /// Gets or sets the OpenSubtitles.com account username.
    /// </summary>
    public string OpenSubtitlesUsername { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the OpenSubtitles.com account password.
    /// </summary>
    public string OpenSubtitlesPassword { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether SubDL provider is enabled.
    /// </summary>
    public bool SubdlEnabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the SubDL API key.
    /// </summary>
    public string SubdlApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether internal Jellyfin subtitle providers are enabled.
    /// </summary>
    public bool JellyfinInternalEnabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the comma-separated default search languages (e.g. "sv,en"), used when a user has
    /// neither chosen languages in the player nor set a subtitle language in their Jellyfin profile.
    /// </summary>
    public string PreferredLanguages { get; set; } = "en";

    /// <summary>
    /// Gets or sets a value indicating whether only users with Jellyfin's "Allow subtitle management"
    /// permission (and administrators) may download subtitles. On by default, like Jellyfin's own subtitle download.
    /// </summary>
    public bool RequireSubtitleManagementPermission { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether searching needs the same permission as downloading.
    /// Every search uses the server's API keys and their rate limits.
    /// </summary>
    public bool RequirePermissionToSearch { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether subtitles for the deaf and hard of hearing are hidden
    /// until a user changes the filter.
    /// </summary>
    public bool HideSdhByDefault { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether forced (foreign parts only) subtitles are hidden
    /// until a user changes the filter.
    /// </summary>
    public bool HideForcedByDefault { get; set; }

    /// <summary>
    /// Gets or sets how many whole-season downloads one user may have running at the same time (1-10).
    /// </summary>
    public int MaxSeasonDownloadsPerUser { get; set; } = 2;

    /// <summary>
    /// Gets or sets a value indicating whether the subtitle buttons are left out of the web client
    /// (the plugin then adds nothing to the player or the detail pages).
    /// </summary>
    public bool DisableScriptInjectionMiddleware { get; set; } = false;
}
