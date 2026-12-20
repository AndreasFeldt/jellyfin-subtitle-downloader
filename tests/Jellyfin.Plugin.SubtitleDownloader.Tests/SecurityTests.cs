using System.Collections.Generic;
using System.IO;
using Jellyfin.Plugin.SubtitleDownloader.Providers;
using Jellyfin.Plugin.SubtitleDownloader.Services;
using Xunit;

namespace Jellyfin.Plugin.SubtitleDownloader.Tests;

public class SecurityTests
{
    [Theory]
    [InlineData("https://dl.subdl.com/subtitle/123-456.zip", true)]
    [InlineData("https://DL.SUBDL.COM/subtitle/1.zip", true)]
    [InlineData("http://dl.subdl.com/subtitle/1.zip", false)]
    [InlineData("https://dl.subdl.com.evil.example/x.zip", false)]
    [InlineData("https://evil.example/?dl.subdl.com", false)]
    [InlineData("https://user:pass@dl.subdl.com/x.zip", false)]
    [InlineData("https://dl.subdl.com:8443/x.zip", false)]
    [InlineData("https://10.1.0.101/redfish/v1", false)]
    [InlineData("file:///etc/passwd", false)]
    [InlineData("/subtitle/1.zip", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void SubdlDownloadUrlIsRestrictedToSubdlHost(string? url, bool allowed)
    {
        Assert.Equal(allowed, SubdlProvider.IsAllowedDownloadUrl(url, out _));
    }

    [Theory]
    [InlineData("sv", "sv")]
    [InlineData("swe", "sv")]
    [InlineData("Swedish", "sv")]
    [InlineData("pt-br", "pt-br")]
    [InlineData("xx", "xx")]
    [InlineData("xx-yy", "xx-yy")]
    [InlineData("../../config", "und")]
    [InlineData("sv/../../x", "und")]
    [InlineData("sv\\..\\x", "und")]
    [InlineData("en.srt", "und")]
    [InlineData("", "und")]
    [InlineData(null, "und")]
    public void FileNameLanguageIsSafe(string? input, string expected)
    {
        Assert.Equal(expected, LanguageCodes.SafeFileCode(input));
    }

    [Fact]
    public void ExistingSubtitlesAreNotOverwritten()
    {
        string dir = Path.Combine("media", "Movie (2010)");
        var existing = new HashSet<string>
        {
            Path.Combine(dir, "Movie.sv.srt"),
            Path.Combine(dir, "Movie.sv.opensubtitles.srt"),
            Path.Combine(dir, "Movie.sv.opensubtitles.2.srt"),
        };

        string path = SubtitleAggregatorService.GetAvailableSubtitlePath(dir, "Movie", "sv", string.Empty, "OpenSubtitles", existing.Contains);

        Assert.Equal(Path.Combine(dir, "Movie.sv.opensubtitles.3.srt"), path);
    }

    [Fact]
    public void FirstSubtitleGetsThePlainNameWithFlags()
    {
        string path = SubtitleAggregatorService.GetAvailableSubtitlePath("dir", "Movie", "sv", ".forced", "OpenSubtitles", _ => false);

        Assert.Equal(Path.Combine("dir", "Movie.sv.forced.srt"), path);
    }
}
