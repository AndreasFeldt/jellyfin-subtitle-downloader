using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Jellyfin.Plugin.SubtitleDownloader.Models;

/// <summary>
/// State of a whole-season download.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SeasonJobState
{
    /// <summary>Still working through the episodes.</summary>
    Running,

    /// <summary>All episodes handled.</summary>
    Done,

    /// <summary>Stopped by the user.</summary>
    Cancelled
}

/// <summary>
/// State of one episode in a whole-season download.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SeasonEpisodeState
{
    /// <summary>Not handled yet.</summary>
    Pending,

    /// <summary>Searching or downloading now.</summary>
    Working,

    /// <summary>Subtitle downloaded and saved.</summary>
    Done,

    /// <summary>The same subtitle was already downloaded and was reused.</summary>
    Reused,

    /// <summary>Already had a subtitle in the language.</summary>
    Skipped,

    /// <summary>No subtitle found in the language.</summary>
    NotFound,

    /// <summary>Found, but every download attempt failed.</summary>
    Failed
}

/// <summary>
/// One episode in a whole-season download.
/// </summary>
public class SeasonJobEpisode
{
    public Guid ItemId { get; set; }

    public string Label { get; set; } = string.Empty;

    public SeasonEpisodeState State { get; set; }

    public string? Message { get; set; }

    public string? Provider { get; set; }

    public string? ReleaseName { get; set; }
}

/// <summary>
/// Progress of a whole-season download.
/// </summary>
public class SeasonJobStatus
{
    public Guid Id { get; set; }

    public SeasonJobState State { get; set; }

    public string? SeriesName { get; set; }

    public int? SeasonNumber { get; set; }

    public string Language { get; set; } = string.Empty;

    public string LanguageName { get; set; } = string.Empty;

    public List<string> Notes { get; set; } = new();

    public List<SeasonJobEpisode> Episodes { get; set; } = new();
}

/// <summary>
/// Request to download subtitles for a whole season.
/// </summary>
public class SeasonDownloadRequest
{
    /// <summary>Gets or sets the season, or any episode of it.</summary>
    public Guid ItemId { get; set; }

    /// <summary>Gets or sets the language code.</summary>
    public string Language { get; set; } = "en";

    /// <summary>Gets or sets a value indicating whether SDH subtitles are skipped.</summary>
    public bool NoSdh { get; set; }

    /// <summary>Gets or sets a value indicating whether forced subtitles are skipped.</summary>
    public bool NoForced { get; set; }
}
