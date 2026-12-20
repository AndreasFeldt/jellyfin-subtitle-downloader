using System;
using System.Collections.Generic;
using Jellyfin.Plugin.SubtitleDownloader.Models;
using Jellyfin.Plugin.SubtitleDownloader.Services;
using MediaBrowser.Model.Entities;
using Xunit;

namespace Jellyfin.Plugin.SubtitleDownloader.Tests;

public class SeasonDownloadTests
{
    private static SubtitleSearchResult R(string id, string lang, string provider = "SubDL", bool hi = false, bool forced = false, bool downloaded = false)
        => new() { Id = id, Language = lang, Provider = provider, HearingImpaired = hi, Forced = forced, AlreadyDownloaded = downloaded };

    [Fact]
    public void PicksBestMatchesInTheLanguageAndRespectsFilters()
    {
        var results = new List<SubtitleSearchResult>
        {
            R("1", "en"),
            R("2", "sv", hi: true),
            R("3", "sv", forced: true),
            R("4", "sv", provider: "OpenSubtitles"),
            R("5", "sv"),
            R("6", "sv"),
            R("7", "sv"),
        };

        var picked = SeasonDownloadService.SelectCandidates(results, "sv", noSdh: true, noForced: true, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "opensubtitles" });

        Assert.Equal(new[] { "5", "6", "7" }, picked.ConvertAll(r => r.Id));
    }

    [Fact]
    public void AlreadyDownloadedComesFirst()
    {
        var results = new List<SubtitleSearchResult> { R("1", "sv"), R("2", "sv", downloaded: true) };
        var picked = SeasonDownloadService.SelectCandidates(results, "sv", false, false, new HashSet<string>());
        Assert.Equal("2", picked[0].Id);
    }

    [Fact]
    public void DetectsExistingSubtitleTracks()
    {
        var streams = new List<MediaStream>
        {
            new() { Type = MediaStreamType.Audio, Language = "swe" },
            new() { Type = MediaStreamType.Subtitle, Language = "eng" },
        };
        Assert.True(SeasonDownloadService.HasSubtitle(streams, "en"));
        Assert.False(SeasonDownloadService.HasSubtitle(streams, "sv"));
        Assert.False(SeasonDownloadService.HasSubtitle(null, "sv"));
    }

    [Theory]
    [InlineData("OpenSubtitles: the daily download limit has been reached (HTTP 406)", true)]
    [InlineData("OpenSubtitles: the service is having problems (HTTP 503)", false)]
    [InlineData(null, false)]
    public void RecognisesQuotaErrors(string? message, bool expected)
    {
        Assert.Equal(expected, SeasonDownloadService.IsQuotaError(message));
    }

    [Fact]
    public void DownloadCacheKeepsNewestEntries()
    {
        var cache = new DownloadCache(2, TimeSpan.FromMinutes(5));
        cache.Set("a", new byte[] { 1 });
        cache.Set("b", new byte[] { 2 });
        cache.Set("c", new byte[] { 3 });
        Assert.False(cache.TryGet("a", out _));
        Assert.True(cache.TryGet("c", out var data));
        Assert.Equal(3, data[0]);

        var expired = new DownloadCache(2, TimeSpan.Zero);
        expired.Set("x", new byte[] { 1 });
        Assert.False(expired.TryGet("x", out _));
    }
}
