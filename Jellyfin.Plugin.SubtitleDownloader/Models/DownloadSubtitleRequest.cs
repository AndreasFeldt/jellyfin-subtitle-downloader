using System;

namespace Jellyfin.Plugin.SubtitleDownloader.Models;

/// <summary>
/// Request payload for downloading a subtitle.
/// </summary>
public class DownloadSubtitleRequest
{
    internal System.IO.Compression.ZipArchiveEntry? PackEntry { get; set; }

    public Guid ItemId { get; set; }

    public string SubtitleId { get; set; } = string.Empty;

    public string Provider { get; set; } = string.Empty;

    public string Language { get; set; } = "en";

    public string? DownloadUrl { get; set; }

    public string? FileId { get; set; }

    public bool Forced { get; set; }

    public bool HearingImpaired { get; set; }

    /// <summary>Gets or sets what the provider reported about this download (remaining quota, a failed login). Set by the server.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? ProviderNote { get; set; }

    /// <summary>Gets or sets the episode's season. Set by the server, used to pick the episode out of a season pack.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public int? SeasonNumber { get; set; }

    /// <summary>Gets or sets the episode number. Set by the server, used to pick the episode out of a season pack.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public int? EpisodeNumber { get; set; }
}
