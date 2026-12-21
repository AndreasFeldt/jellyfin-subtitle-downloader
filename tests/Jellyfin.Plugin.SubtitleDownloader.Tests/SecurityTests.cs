using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.SubtitleDownloader.Models;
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

    private sealed class FakeProvider : ISubtitleSourceProvider
    {
        public FakeProvider(string name, bool enabled)
        {
            Name = name;
            IsEnabled = enabled;
        }

        public string Name { get; }

        public bool IsEnabled { get; }

        public Task<List<SubtitleSearchResult>> SearchAsync(SubtitleSearchQuery query, CancellationToken cancellationToken)
            => Task.FromResult(new List<SubtitleSearchResult>());

        public Task<byte[]> DownloadAsync(DownloadSubtitleRequest request, CancellationToken cancellationToken)
            => Task.FromResult(Array.Empty<byte>());

        public Task<ProviderTestResult> TestConnectionAsync(CancellationToken cancellationToken)
            => Task.FromResult(new ProviderTestResult());
    }

    [Theory]
    [InlineData("OpenSubtitles", "os:1", null)]       // switched off: never used
    [InlineData("opensubtitles", "anything", null)]
    [InlineData("SubDL", "subdl:abc", "SubDL")]
    [InlineData("Open Subtitles", "jf:xyz", "Jellyfin")] // Jellyfin results carry the inner provider's name
    [InlineData("SubDL", "os:1", null)]                // the id prefix decides, and that provider is off
    [InlineData("Unknown", "x", null)]                 // no guessing "the first enabled provider"
    [InlineData(null, null, null)]
    public void DownloadsOnlyUseEnabledProviders(string? name, string? id, string? expected)
    {
        var providers = new ISubtitleSourceProvider[]
        {
            new FakeProvider("OpenSubtitles", enabled: false),
            new FakeProvider("SubDL", enabled: true),
            new FakeProvider("Jellyfin", enabled: true),
        };

        Assert.Equal(expected, SubtitleAggregatorService.ResolveProvider(providers, name, id)?.Name);
    }

    [Theory]
    [InlineData("https://www.opensubtitles.com/download/ABC/subfile/x.srt", true)]
    [InlineData("http://www.opensubtitles.com/download/x.srt", false)]
    [InlineData("https://127.0.0.1/x.srt", false)]
    [InlineData("https://10.1.0.101/redfish/v1", false)]
    [InlineData("https://[::1]/x.srt", false)]
    [InlineData("https://localhost/x.srt", false)]
    [InlineData("https://nas/x.srt", false)]
    [InlineData("https://nas.local/x.srt", false)]
    [InlineData("https://www.opensubtitles.com:8443/x.srt", false)]
    [InlineData("https://user:pass@www.opensubtitles.com/x.srt", false)]
    [InlineData("file:///etc/passwd", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void OpenSubtitlesDownloadLinkMustBeAPublicHttpsAddress(string? link, bool allowed)
    {
        Assert.Equal(allowed, OpenSubtitlesProvider.IsAllowedDownloadLink(link, out _));
    }

    [Theory]
    [InlineData("123", "os:999", "123")]
    [InlineData(null, "os:456", "456")]
    [InlineData("", "789", "789")]
    [InlineData("12 ", "os:1", "")]
    [InlineData("abc", "os:1", "")]
    [InlineData("-5", "os:1", "")]
    [InlineData("0", "os:1", "")]
    public void OpenSubtitlesFileIdIsNumeric(string? fileId, string subtitleId, string expected)
    {
        Assert.Equal(expected, OpenSubtitlesProvider.FileIdOf(new DownloadSubtitleRequest { FileId = fileId, SubtitleId = subtitleId }));
    }

    [Fact]
    public void HistoryKeyIgnoresFieldsTheProviderDoesNotDownloadBy()
    {
        var subdl = new SubdlProvider(null!, null!);
        var a = new DownloadSubtitleRequest { SubtitleId = "subdl:1", DownloadUrl = "https://dl.subdl.com/subtitle/1.zip", FileId = "a" };
        var b = new DownloadSubtitleRequest { SubtitleId = "subdl:2", DownloadUrl = "https://dl.subdl.com/subtitle/1.zip", FileId = "b" };
        Assert.Equal(SubtitleAggregatorService.HistoryKeyFor(subdl, a), SubtitleAggregatorService.HistoryKeyFor(subdl, b));

        var os = new OpenSubtitlesProvider(null!, null!);
        var c = new DownloadSubtitleRequest { SubtitleId = "os:7", FileId = "7", DownloadUrl = "x" };
        var d = new DownloadSubtitleRequest { SubtitleId = "os:7", FileId = "7", DownloadUrl = "y" };
        Assert.Equal(SubtitleAggregatorService.HistoryKeyFor(os, c), SubtitleAggregatorService.HistoryKeyFor(os, d));
        // Same key as the search result gets, so "already downloaded" still shows
        Assert.Equal(DownloadHistory.KeyFor("OpenSubtitles", "7", null, "os:7"), SubtitleAggregatorService.HistoryKeyFor(os, c));
    }

    [Fact]
    public void CountsOnlyTheSubtitlesOfThatVideo()
    {
        string dir = Path.Combine(Path.GetTempPath(), "subdl-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            foreach (var name in new[] { "Movie.sv.srt", "Movie.en.subdl.2.srt", "Movie.mkv", "Movie 2.sv.srt", "Other.sv.srt" })
            {
                File.WriteAllText(Path.Combine(dir, name), "x");
            }

            Assert.Equal(2, SubtitleAggregatorService.CountSubtitleFiles(dir, "Movie"));
            Assert.Equal(0, SubtitleAggregatorService.CountSubtitleFiles(Path.Combine(dir, "missing"), "Movie"));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}
