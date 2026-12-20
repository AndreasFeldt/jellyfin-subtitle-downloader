using System.IO;
using Jellyfin.Plugin.SubtitleDownloader.Models;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;

namespace Jellyfin.Plugin.SubtitleDownloader.Services;

/// <summary>
/// Builds the provider search query for a video (file hash, release name, ids, episode numbers).
/// </summary>
public static class SearchQueryBuilder
{
    /// <summary>
    /// Builds a search query.
    /// </summary>
    /// <param name="item">The video.</param>
    /// <param name="queryText">Title typed by the user, or null to use the item's own title.</param>
    /// <param name="language">Normalized language list ("sv,en" or "all").</param>
    /// <param name="season">Season override.</param>
    /// <param name="episode">Episode override.</param>
    /// <param name="year">Year override.</param>
    /// <returns>The query.</returns>
    public static SubtitleSearchQuery Build(Video item, string? queryText, string language, int? season = null, int? episode = null, int? year = null)
    {
        string cleanTitle = !string.IsNullOrWhiteSpace(queryText) ? queryText.Trim() : item.Name;

        string? mediaPath = item.Path;
        string? movieHash = null;
        string? releaseName = null;

        if (!string.IsNullOrEmpty(mediaPath) && File.Exists(mediaPath))
        {
            movieHash = MovieHashCalculator.ComputeHash(mediaPath);
            releaseName = Path.GetFileNameWithoutExtension(mediaPath);
        }

        bool isSeries = false;
        string? seriesName = null;
        int? seasonNumber = season;
        int? episodeNumber = episode;

        if (item is Episode ep)
        {
            isSeries = true;
            seriesName = ep.SeriesName;
            seasonNumber ??= ep.ParentIndexNumber;
            episodeNumber ??= ep.IndexNumber;
            if (string.IsNullOrWhiteSpace(queryText) && !string.IsNullOrWhiteSpace(ep.SeriesName))
            {
                cleanTitle = ep.SeriesName;
            }
        }

        item.ProviderIds.TryGetValue("Imdb", out string? imdbId);
        item.ProviderIds.TryGetValue("Tmdb", out string? tmdbId);

        return new SubtitleSearchQuery
        {
            ItemId = item.Id,
            MediaFilePath = mediaPath,
            MovieHash = movieHash,
            CleanTitle = cleanTitle,
            OriginalTitle = item.OriginalTitle,
            ProductionYear = year ?? item.ProductionYear,
            IsSeries = isSeries,
            SeriesName = seriesName,
            SeasonNumber = seasonNumber,
            EpisodeNumber = episodeNumber,
            ImdbId = imdbId,
            TmdbId = tmdbId,
            Language = language,
            ReleaseName = releaseName
        };
    }
}
