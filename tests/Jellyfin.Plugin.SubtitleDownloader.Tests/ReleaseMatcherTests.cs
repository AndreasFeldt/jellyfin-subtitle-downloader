using Jellyfin.Plugin.SubtitleDownloader.Services;
using Xunit;

namespace Jellyfin.Plugin.SubtitleDownloader.Tests;

public class ReleaseMatcherTests
{
    [Theory]
    [InlineData("Polar.2019.1080p.NF.WEB-DL.DDP5.1.H264-EVO", "web", "nf", "evo")]
    [InlineData("Polar.2019.720p.WEBRip.x264-[YTS.AM].mp4", "web", null, "yts")]
    [InlineData("Polar.2019.1080p.WEBRip.x265-RARBG", "web", null, "rarbg")]
    [InlineData("Polar (2019) Bluray-1080p", "bluray", null, null)]
    [InlineData("Person of Interest - S01E15 - Blue Code Bluray-1080p.mkv", "bluray", null, null)]
    [InlineData("Movie.2021.2160p.UHD.BluRay.REMUX.HDR.HEVC.Atmos-FraMeSToR", "bluray", null, "framestor")]
    [InlineData("Show.S01E01.720p.HDTV.x264-KILLERS", "hdtv", null, "killers")]
    [InlineData("Polar.2019.NF.WEBRip", "web", "nf", null)]
    [InlineData("Polar (2019) WEBDL-1080p", "web", null, null)]
    public void ParsesReleaseNames(string name, string? source, string? service, string? group)
    {
        var info = ReleaseMatcher.Parse(name);
        Assert.Equal(source, info.Source);
        Assert.Equal(service, info.Service);
        Assert.Equal(group, info.Group);
    }

    [Theory]
    // Same group and source
    [InlineData("Polar.2019.1080p.NF.WEB-DL.DDP5.1.H264-EVO.mkv", "Polar.2019.1080p.NF.WEB-DL.DDP5.1.H264-EVO", ReleaseMatchLevel.Release)]
    [InlineData("Polar.2019.1080p.WEBRip.x265-RARBG.mkv", "Polar.2019.720p.WEBRip.x264-RARBG", ReleaseMatchLevel.Release)]
    // Only the resolution in common: not a match (the old behaviour called this a release match)
    [InlineData("Polar.2019.1080p.BluRay.x264-SPARKS.mkv", "Polar.2019.1080p.NF.WEB-DL.DDP5.1.H264-EVO", ReleaseMatchLevel.None)]
    // Different streaming services
    [InlineData("Polar.2019.1080p.AMZN.WEB-DL-NTb.mkv", "Polar.2019.1080p.NF.WEB-DL-EVO", ReleaseMatchLevel.None)]
    // Same source, different groups
    [InlineData("Polar.2019.1080p.NF.WEB-DL-NTb.mkv", "Polar.2019.1080p.NF.WEB-DL.DDP5.1.H264-EVO", ReleaseMatchLevel.Source)]
    // Radarr naming without group: only the source can be compared
    [InlineData("Polar (2019) Bluray-1080p.mkv", "Polar.2019.1080p.BluRay.x264-SPARKS", ReleaseMatchLevel.Source)]
    [InlineData("Polar (2019) Bluray-1080p.mkv", "Polar.2019.1080p.WEBRip.x265-RARBG", ReleaseMatchLevel.None)]
    [InlineData("Polar (2019) WEBDL-1080p.mkv", "Polar.2019.1080p.NF.WEB-DL.DDP5.1.H264-EVO", ReleaseMatchLevel.Source)]
    [InlineData("Polar.mkv", "Polar.2019.1080p.NF.WEB-DL-EVO", ReleaseMatchLevel.None)]
    [InlineData(null, "Polar.2019.1080p.NF.WEB-DL-EVO", ReleaseMatchLevel.None)]
    public void ComparesReleases(string? file, string sub, ReleaseMatchLevel expected)
    {
        Assert.Equal(expected, ReleaseMatcher.Compare(file, sub));
    }
}
