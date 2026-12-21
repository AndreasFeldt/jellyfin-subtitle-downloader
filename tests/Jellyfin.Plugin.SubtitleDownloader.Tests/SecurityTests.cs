using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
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

    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly Func<Uri, HttpResponseMessage> _respond;

        public FakeHandler(Func<Uri, HttpResponseMessage> respond) => _respond = respond;

        public List<string> Requested { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requested.Add(request.RequestUri!.AbsoluteUri);
            return Task.FromResult(_respond(request.RequestUri!));
        }
    }

    private static HttpResponseMessage Redirect(string to)
    {
        var response = new HttpResponseMessage(HttpStatusCode.Found);
        response.Headers.Location = new Uri(to, UriKind.RelativeOrAbsolute);
        return response;
    }

    [Theory]
    [InlineData("http://127.0.0.1:8096/System/Info")]
    [InlineData("https://192.168.1.1/admin")]
    [InlineData("https://nas/secret")]
    [InlineData("http://dl.subdl.com/x.zip")]
    [InlineData("file:///etc/passwd")]
    public async Task RedirectsToTheLocalNetworkAreNotFollowed(string target)
    {
        var handler = new FakeHandler(_ => Redirect(target));
        using var client = new HttpClient(handler);

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            SafeDownloader.GetBytesAsync(client, new Uri("https://dl.subdl.com/subtitle/1.zip"), 1024, CancellationToken.None));

        Assert.Equal(new[] { "https://dl.subdl.com/subtitle/1.zip" }, handler.Requested);
    }

    [Fact]
    public async Task RedirectsToPublicHttpsAreFollowed()
    {
        var second = new FakeHandler(uri => uri.AbsolutePath == "/subtitle/1.zip"
            ? Redirect("https://cdn.example.com/1.zip")
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[] { 1, 2, 3 }) });
        using var client = new HttpClient(second);

        var bytes = await SafeDownloader.GetBytesAsync(client, new Uri("https://dl.subdl.com/subtitle/1.zip"), 1024, CancellationToken.None);

        Assert.Equal(new byte[] { 1, 2, 3 }, bytes);
        Assert.Equal(new[] { "https://dl.subdl.com/subtitle/1.zip", "https://cdn.example.com/1.zip" }, second.Requested);
    }

    [Fact]
    public async Task EndlessRedirectsStop()
    {
        var handler = new FakeHandler(_ => Redirect("https://dl.subdl.com/again.zip"));
        using var client = new HttpClient(handler);

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            SafeDownloader.GetBytesAsync(client, new Uri("https://dl.subdl.com/subtitle/1.zip"), 1024, CancellationToken.None));

        Assert.True(handler.Requested.Count <= 6);
    }

    [Fact]
    public async Task TooLargeDownloadsAreRefused()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[2048]) });
        using var client = new HttpClient(handler);

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            SafeDownloader.GetBytesAsync(client, new Uri("https://dl.subdl.com/subtitle/1.zip"), 1024, CancellationToken.None));
    }

    [Theory]
    [InlineData(200, "{\"status\":true,\"subtitles\":[]}", true)]
    [InlineData(200, "{\"status\":false,\"error\":\"Invalid api key\"}", false)]
    [InlineData(403, "{\"status\":false}", false)]
    [InlineData(401, "", false)]
    [InlineData(500, "<html>", false)]
    [InlineData(200, "", true)]
    public void SubdlTestReadsTheAnswerNotOnlyTheStatusCode(int status, string body, bool expected)
    {
        Assert.Equal(expected, SubdlProvider.DescribeTestResponse(status, body).Success);
    }

    [Fact]
    public void SearchResultAndDownloadShareOneHistoryKey()
    {
        // Jellyfin's own providers return their inner name; the download goes through "Jellyfin"
        var result = new SubtitleSearchResult { Id = "jf:opensubtitles_123", FileId = "opensubtitles_123", Provider = "Open Subtitles" };
        var request = new DownloadSubtitleRequest { SubtitleId = result.Id, FileId = result.FileId, Provider = result.Provider };
        Assert.Equal(
            SubtitleAggregatorService.HistoryKeyFor(new JellyfinInternalProvider(null!, null!, null!), request),
            SubtitleAggregatorService.HistoryKeyFor(result));

        var subdl = new SubtitleSearchResult { Id = "subdl:1", Provider = "SubDL", DownloadUrl = "https://dl.subdl.com/subtitle/1.zip" };
        Assert.Equal(
            SubtitleAggregatorService.HistoryKeyFor(new SubdlProvider(null!, null!), new DownloadSubtitleRequest { SubtitleId = subdl.Id, DownloadUrl = subdl.DownloadUrl, FileId = "x" }),
            SubtitleAggregatorService.HistoryKeyFor(subdl));
    }

    [Theory]
    [InlineData("Movie.sv.srt", "opensubtitles|1", "sv", "OpenSubtitles", false, false)]
    [InlineData("Movie.en.forced.sdh.subdl.2.srt", "subdl|https://dl.subdl.com/1.zip", "en", "SubDL", true, true)]
    [InlineData("Movie.pt-br.sdh.srt", "jellyfin|x", "pt-br", "Jellyfin", false, true)]
    public void DescribesASavedSubtitleFromItsFileName(string file, string key, string language, string provider, bool forced, bool sdh)
    {
        var d = SubtitleAggregatorService.DescribeDownloaded(new DownloadHistory.Entry { Key = key, Path = Path.Combine("media", file) }, "Movie");

        Assert.Equal((file, language, provider, forced, sdh), (d.FileName, d.Language, d.Provider, d.Forced, d.HearingImpaired));
    }

    [Fact]
    public void HistoryListsAndForgetsEntries()
    {
        string file = Path.Combine(Path.GetTempPath(), "subdl-history-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var history = new DownloadHistory(file);
            var id = Guid.NewGuid();
            history.Add(id, "a", "/m/Movie.sv.srt");
            history.Add(id, "b", "/m/Movie.en.srt");

            Assert.Equal(2, history.EntriesFor(id, _ => true).Count);
            history.Remove(id, "/m/Movie.sv.srt");
            Assert.Equal(new[] { "b" }, history.EntriesFor(id, _ => true).ConvertAll(e => e.Key));
            Assert.Empty(new DownloadHistory(file).EntriesFor(id, _ => false));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void DownloadsNeedPermissionUnlessTheAdministratorSaysOtherwise()
    {
        Assert.True(new Jellyfin.Plugin.SubtitleDownloader.Configuration.PluginConfiguration().RequireSubtitleManagementPermission);
    }
}
