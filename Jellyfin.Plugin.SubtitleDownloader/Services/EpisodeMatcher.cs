using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.SubtitleDownloader.Services;

/// <summary>
/// Finds one episode's subtitle inside a season pack, and recognises season packs by name.
/// </summary>
public static class EpisodeMatcher
{
    // S01E15, s1e15, S01.E15, S01 E15
    private static readonly Regex SeasonEpisode = new(@"(?<![a-z0-9])s(\d{1,2})[ ._-]*e(\d{1,3})(?!\d)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // 1x15, 01x15
    private static readonly Regex CrossFormat = new(@"(?<!\d)(\d{1,2})x(\d{2,3})(?!\d)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // E15, Ep15, Ep.15, Episode 15 (no season)
    private static readonly Regex EpisodeOnly = new(@"(?<![a-z0-9])(?:e|ep|episode)[ ._-]*(\d{1,3})(?!\d)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex SeasonFolder = new(@"(?:^|/)(?:s|season)[ ._-]*(\d{1,2})/", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // "S01" without an episode, "Season 1", "Complete", "S01-S05"
    private static readonly Regex PackHint = new(@"(?<![a-z0-9])(?:s\d{1,2}(?![ ._-]*e\d)|season[ ._-]*\d+|complete)(?![a-z])", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// Reads season and episode from a file name.
    /// </summary>
    /// <param name="name">File name.</param>
    /// <returns>Season (null when only the episode is given) and episode, or null.</returns>
    public static (int? Season, int Episode)? Parse(string name)
    {
        var path = name.Replace('\\', '/');
        var file = Path.GetFileName(path);

        var m = SeasonEpisode.Match(file);
        if (m.Success)
        {
            return (int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value));
        }

        m = CrossFormat.Match(file);
        if (m.Success)
        {
            return (int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value));
        }

        m = EpisodeOnly.Match(file);
        if (m.Success)
        {
            var folder = SeasonFolder.Match(path);
            return (folder.Success ? int.Parse(folder.Groups[1].Value) : null, int.Parse(m.Groups[1].Value));
        }

        return null;
    }

    /// <summary>
    /// True when a release name looks like a whole season (or several) rather than one episode.
    /// </summary>
    /// <param name="releaseName">Release name.</param>
    /// <returns>Whether it is a pack.</returns>
    public static bool LooksLikeSeasonPack(string? releaseName)
    {
        if (string.IsNullOrWhiteSpace(releaseName))
        {
            return false;
        }

        return !SeasonEpisode.IsMatch(releaseName) && !CrossFormat.IsMatch(releaseName) && PackHint.IsMatch(releaseName);
    }

    /// <summary>
    /// Picks the entry for one episode from a list of file names in an archive.
    /// </summary>
    /// <param name="names">Subtitle file names in the archive.</param>
    /// <param name="season">Wanted season.</param>
    /// <param name="episode">Wanted episode.</param>
    /// <returns>Index of the matching name, or -1 when the archive has no file for that episode.</returns>
    public static int PickEpisode(IReadOnlyList<string> names, int? season, int episode)
    {
        var parsed = names.Select(Parse).ToList();

        // 1. Exact season + episode
        for (int i = 0; i < names.Count; i++)
        {
            if (parsed[i] is { } p && p.Episode == episode && p.Season is not null && (season is null || p.Season == season))
            {
                return i;
            }
        }

        // 2. Episode number only ("E15.srt"), but only when no file in the archive names a season,
        //    otherwise a multi-season pack could hand back E15 of the wrong season
        if (parsed.All(p => p is null || p.Value.Season is null))
        {
            for (int i = 0; i < names.Count; i++)
            {
                if (parsed[i] is { } p && p.Episode == episode)
                {
                    return i;
                }
            }
        }

        return -1;
    }
}
