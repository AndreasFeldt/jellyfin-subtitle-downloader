using System;
using System.IO;
using Jellyfin.Plugin.SubtitleDownloader.Services;
using Xunit;

namespace Jellyfin.Plugin.SubtitleDownloader.Tests;

public sealed class DownloadHistoryTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "subdl-tests-" + Guid.NewGuid().ToString("N"));

    public DownloadHistoryTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void KeyPrefersFileIdThenUrlThenId()
    {
        Assert.Equal("opensubtitles|123", DownloadHistory.KeyFor("OpenSubtitles", "123", "https://x", "os:123"));
        Assert.Equal("subdl|https://dl.subdl.com/a.zip", DownloadHistory.KeyFor("SubDL", null, "https://dl.subdl.com/a.zip", "subdl:1"));
        Assert.Equal("jellyfin|jf:9", DownloadHistory.KeyFor("Jellyfin", "", null, "jf:9"));
    }

    [Fact]
    public void RemembersAcrossInstancesAndForgetsMissingFiles()
    {
        var item = Guid.NewGuid();
        var file = Path.Combine(_dir, "Movie.sv.srt");
        File.WriteAllText(file, "1");
        var historyFile = Path.Combine(_dir, "history.json");

        new DownloadHistory(historyFile).Add(item, "opensubtitles|1", file);

        var reloaded = new DownloadHistory(historyFile);
        Assert.Equal(file, reloaded.Find(item, "opensubtitles|1", File.Exists));
        Assert.Contains("opensubtitles|1", reloaded.KeysFor(item, File.Exists));
        Assert.Null(reloaded.Find(item, "opensubtitles|2", File.Exists));
        Assert.Null(reloaded.Find(Guid.NewGuid(), "opensubtitles|1", File.Exists));

        File.Delete(file);
        Assert.Null(reloaded.Find(item, "opensubtitles|1", File.Exists));
        Assert.Empty(new DownloadHistory(historyFile).KeysFor(item, _ => true));
    }

    [Fact]
    public void DamagedHistoryFileIsIgnored()
    {
        var historyFile = Path.Combine(_dir, "history.json");
        File.WriteAllText(historyFile, "{ not json");
        var history = new DownloadHistory(historyFile);
        Assert.Empty(history.KeysFor(Guid.NewGuid(), _ => true));
        history.Add(Guid.NewGuid(), "k", "p");
    }

    [Fact]
    public void OnlyReusesSubtitlesBesideTheSameVideo()
    {
        var video = Path.Combine(_dir, "Movie (2019).mkv");
        var sub = Path.Combine(_dir, "Movie (2019).sv.srt");
        var other = Path.Combine(_dir, "Other.sv.srt");
        File.WriteAllText(video, "");
        File.WriteAllText(sub, "1");
        File.WriteAllText(other, "1");

        Assert.True(SubtitleAggregatorService.IsBesideVideo(sub, video));
        Assert.False(SubtitleAggregatorService.IsBesideVideo(other, video));
        Assert.False(SubtitleAggregatorService.IsBesideVideo(Path.Combine(_dir, "missing.srt"), video));
        Assert.False(SubtitleAggregatorService.IsBesideVideo(sub, Path.Combine(_dir, "sub", "Movie (2019).mkv")));
    }
}
