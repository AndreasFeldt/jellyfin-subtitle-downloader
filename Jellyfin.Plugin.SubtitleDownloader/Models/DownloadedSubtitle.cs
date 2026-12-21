using System;

namespace Jellyfin.Plugin.SubtitleDownloader.Models;

/// <summary>
/// A subtitle this plugin saved beside a video.
/// </summary>
public class DownloadedSubtitle
{
    public string FileName { get; set; } = string.Empty;

    /// <summary>Gets or sets the history key; the same as <see cref="SubtitleSearchResult.HistoryKey"/> of the search result it came from.</summary>
    public string Key { get; set; } = string.Empty;

    public string Language { get; set; } = string.Empty;

    public string LanguageName { get; set; } = string.Empty;

    public string Provider { get; set; } = string.Empty;

    public bool Forced { get; set; }

    public bool HearingImpaired { get; set; }

    public DateTime DownloadedAt { get; set; }
}
