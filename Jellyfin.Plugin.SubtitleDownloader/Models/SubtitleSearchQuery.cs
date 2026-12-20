using System;
using System.Collections.Concurrent;

namespace Jellyfin.Plugin.SubtitleDownloader.Models;

/// <summary>
/// Search criteria passed to subtitle providers.
/// </summary>
public class SubtitleSearchQuery
{
    public Guid ItemId { get; set; }

    public string? MediaFilePath { get; set; }

    public string? MovieHash { get; set; }

    public string CleanTitle { get; set; } = string.Empty;

    public string? OriginalTitle { get; set; }

    public int? ProductionYear { get; set; }

    public bool IsSeries { get; set; }

    public string? SeriesName { get; set; }

    public int? SeasonNumber { get; set; }

    public int? EpisodeNumber { get; set; }

    public string? ImdbId { get; set; }

    public string? TmdbId { get; set; }

    public string Language { get; set; } = "en";

    public string? ReleaseName { get; set; }

    /// <summary>
    /// Gets provider errors collected during the search (shown in the player instead of a silent empty list).
    /// </summary>
    public ConcurrentBag<string> Errors { get; } = new();

    /// <summary>
    /// Records a provider error once.
    /// </summary>
    public void AddError(string message)
    {
        if (!string.IsNullOrWhiteSpace(message) && !Errors.Contains(message))
        {
            Errors.Add(message);
        }
    }
}
