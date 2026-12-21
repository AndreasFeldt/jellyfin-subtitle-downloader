using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.SubtitleDownloader.Services;

/// <summary>
/// How closely a subtitle's release name matches the video file.
/// </summary>
public enum ReleaseMatchLevel
{
    /// <summary>Nothing useful in common.</summary>
    None = 0,

    /// <summary>Same kind of source (e.g. both BluRay, or both the same streaming service); timing often matches.</summary>
    Source = 1,

    /// <summary>Same release group and source; timing almost always matches.</summary>
    Release = 2
}

/// <summary>
/// Parsed parts of a scene-style release name.
/// </summary>
/// <param name="Source">Source family: bluray, web, hdtv, dvd, hdrip, cam.</param>
/// <param name="Service">Streaming service, e.g. nf, amzn.</param>
/// <param name="Group">Release group.</param>
public sealed record ReleaseInfo(string? Source, string? Service, string? Group);

/// <summary>
/// Compares release names by source, streaming service and release group instead of single shared words.
/// </summary>
public static class ReleaseMatcher
{
    private static readonly (string Family, Regex Pattern)[] Sources =
    {
        ("bluray", new Regex(@"\b(blu-?ray|bdrip|brrip|bdremux|remux|bd25|bd50|uhd ?bd)\b", RegexOptions.Compiled)),
        ("web", new Regex(@"\b(web-?dl|webdl|web-?rip|webrip|web)\b", RegexOptions.Compiled)),
        ("hdtv", new Regex(@"\b(hdtv|pdtv|sdtv|dsr|tvrip)\b", RegexOptions.Compiled)),
        ("dvd", new Regex(@"\b(dvdrip|dvd-?r|dvd|dvd5|dvd9)\b", RegexOptions.Compiled)),
        ("hdrip", new Regex(@"\bhdrip\b", RegexOptions.Compiled)),
        ("cam", new Regex(@"\b(cam|hdcam|ts|telesync|hdts)\b", RegexOptions.Compiled)),
    };

    private static readonly (string Service, Regex Pattern)[] Services =
    {
        ("nf", new Regex(@"\b(nf|netflix)\b", RegexOptions.Compiled)),
        ("amzn", new Regex(@"\b(amzn|amazon)\b", RegexOptions.Compiled)),
        ("dsnp", new Regex(@"\b(dsnp|disney)\b", RegexOptions.Compiled)),
        ("atvp", new Regex(@"\b(atvp|atv)\b", RegexOptions.Compiled)),
        ("hmax", new Regex(@"\b(hmax|max)\b", RegexOptions.Compiled)),
        ("hulu", new Regex(@"\bhulu\b", RegexOptions.Compiled)),
        ("pcok", new Regex(@"\b(pcok|peacock)\b", RegexOptions.Compiled)),
        ("pmtp", new Regex(@"\b(pmtp|paramount)\b", RegexOptions.Compiled)),
        ("svtp", new Regex(@"\b(svtp|svt)\b", RegexOptions.Compiled)),
    };

    private static readonly Regex Extension = new(@"\.(mkv|mp4|avi|m4v|ts|wmv|mov|srt|ass|ssa|sub|vtt|zip)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // "-GROUP", "-[YTS.AM]", "-GROUP[rarbg]" at the end of the name
    private static readonly Regex GroupPattern = new(@"-\s*\[?([a-z0-9]+)(?:\.[a-z]{2,3})?\]?(?:\s*\[[^\]]*\])?\s*$", RegexOptions.Compiled);

    // Words that end a name after a dash but are not a group (e.g. Radarr's "Bluray-1080p")
    private static readonly string[] NotGroups =
    {
        "480p", "576p", "720p", "1080p", "1080i", "2160p", "4k", "uhd", "sd", "hd",
        "bluray", "remux", "webdl", "web", "webrip", "hdtv", "dvd", "dvdrip", "hdrip",
        "x264", "x265", "h264", "h265", "hevc", "avc", "proper", "repack", "internal",
        "dl", "rip", "sdh", "forced", "eng", "swe", "en", "sv",
    };

    /// <summary>
    /// Parses a release or file name.
    /// </summary>
    /// <param name="name">Release or file name.</param>
    /// <returns>The parsed parts; empty when nothing is recognised.</returns>
    public static ReleaseInfo Parse(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return new ReleaseInfo(null, null, null);
        }

        var lower = Extension.Replace(name.Trim(), string.Empty).ToLowerInvariant();

        string? group = null;
        var groupMatch = GroupPattern.Match(lower);
        if (groupMatch.Success)
        {
            var candidate = groupMatch.Groups[1].Value;
            if (!NotGroups.Contains(candidate) && !Regex.IsMatch(candidate, @"^\d+p?$"))
            {
                group = candidate;
            }
        }

        // Treat dots, underscores and brackets as word breaks so \b works on "Polar.2019.1080p.NF.WEB-DL"
        var words = Regex.Replace(lower, @"[._()\[\]{}+]", " ");

        string? source = Sources.FirstOrDefault(s => s.Pattern.IsMatch(words)).Family;
        string? service = Services.FirstOrDefault(s => s.Pattern.IsMatch(words)).Service;

        // A streaming service means the source is web even if "WEB" is missing
        if (source is null && service is not null)
        {
            source = "web";
        }

        return new ReleaseInfo(source, service, group);
    }

    /// <summary>
    /// Compares a subtitle's release name with the video file name.
    /// </summary>
    /// <param name="fileName">Video file name.</param>
    /// <param name="subtitleRelease">Release name the subtitle was made for.</param>
    /// <returns>The match level.</returns>
    public static ReleaseMatchLevel Compare(string? fileName, string? subtitleRelease)
    {
        return Compare(Parse(fileName), Parse(subtitleRelease));
    }

    internal static ReleaseMatchLevel Compare(ReleaseInfo file, ReleaseInfo sub)
    {
        // Different sources or different streaming services: different cuts/timing
        if (file.Source is not null && sub.Source is not null && file.Source != sub.Source)
        {
            return ReleaseMatchLevel.None;
        }

        if (file.Service is not null && sub.Service is not null && file.Service != sub.Service)
        {
            return ReleaseMatchLevel.None;
        }

        if (file.Group is not null && sub.Group is not null)
        {
            if (file.Group == sub.Group)
            {
                return ReleaseMatchLevel.Release;
            }

            // Both groups known but different: at most the same source
        }

        if (file.Source is not null && file.Source == sub.Source)
        {
            return ReleaseMatchLevel.Source;
        }

        return ReleaseMatchLevel.None;
    }
}
