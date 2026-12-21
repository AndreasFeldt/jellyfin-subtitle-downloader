using System.IO.Compression;
using Jellyfin.Plugin.SubtitleDownloader.Models;
using Jellyfin.Plugin.SubtitleDownloader.Providers;
using Jellyfin.Plugin.SubtitleDownloader.Services;
using Xunit;

namespace Jellyfin.Plugin.SubtitleDownloader.Tests;

public class SeasonPackTests
{
    private static SubtitleSearchResult Pack(string name) => new()
    {
        ReleaseName = name, Provider = "SubDL", Language = "sv", DownloadUrl = name, IsSeasonPack = true
    };

    private static SeasonPack Archive(params string[] names)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var name in names)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                writer.Write(name);
            }
        }

        return new SeasonPack(Pack("Show.S01.WEB-DL-GROUP"), buffer.ToArray());
    }

    [Fact]
    public void RanksAgainstMissingEpisodesInsteadOfFirstEpisode()
    {
        var web = Pack("Show.S01.WEB-DL-GROUP");
        var bluray = Pack("Show.S01.BluRay-BDTEAM");
        var videos = new[] { "S01E01.BluRay-BDTEAM", "S01E02.WEB-DL-GROUP", "S01E03.WEB-DL-GROUP" };
        Assert.Same(web, SeasonDownloadService.RankPacks(new[] { bluray, web }, videos).First());
    }

    [Theory]
    [InlineData("WEB-DL-GROUP", true, false, false, true)]
    [InlineData("BluRay-BDTEAM", false, true, false, false)]
    [InlineData("WEB-DL-OTHER", true, false, false, false)]
    [InlineData("WEB-DL-GROUP", false, false, true, false)]
    [InlineData("WEB-DL-GROUP", false, true, false, true)]
    public void RanksEachEpisodeIndependently(string video, bool release, bool source, bool hash, bool usePack)
    {
        using var pack = Archive("Show.S01E01.srt");
        var match = pack.Find(1, 1, video, false, false)!;
        var single = new SubtitleSearchResult
        {
            Language = "sv", IsReleaseMatch = release, IsSourceMatch = source, IsHashMatch = hash
        };

        var ranked = SeasonDownloadService.SelectCandidates(new[] { single, match }, "sv", false, false, Array.Empty<string>());
        Assert.Same(usePack ? match : single, ranked.First());
    }

    [Fact]
    public async Task ExtractsOnlyTheWinningVariantWithoutHttp()
    {
        const string wanted = "Show.S01E02.BluRay-BDTEAM.srt";
        using var pack = Archive("Show.S01E02.WEB-DL-GROUP.srt", wanted, "Show.S02E02.srt");
        var match = pack.Find(1, 2, "S01E02.BluRay-BDTEAM.mkv", false, false)!;
        Assert.True(match.IsReleaseMatch);
        var provider = new SubdlProvider(null!, null!);
        var bytes = await provider.DownloadAsync(new DownloadSubtitleRequest { PackEntry = match.Entry }, default);
        Assert.Equal(wanted, System.Text.Encoding.UTF8.GetString(bytes));
        Assert.False(pack.Find(1, 2, "S01E02.HDTV-OTHER", false, false)!.IsSourceMatch);
    }

    [Fact]
    public void DoesNotGuessMissingEpisodesOrIgnoreFlags()
    {
        using var pack = Archive("Season 1/E01.forced.srt", "S02/E01.srt", "S01E02.sdh.srt", "E03.srt");
        Assert.Null(pack.Find(1, 1, null, false, true));
        Assert.NotNull(pack.Find(2, 1, null, false, true));
        Assert.Null(pack.Find(1, 2, null, true, false));
        Assert.Null(pack.Find(1, 3, null, false, false));
        Assert.Null(pack.Find(1, 4, null, false, false));
    }

    [Fact]
    public void KeepsPackAsFallbackAfterThreeBetterCandidates()
    {
        using var pack = Archive("S01E01.srt");
        var match = pack.Find(1, 1, "BluRay", false, false)!;
        var singles = Enumerable.Range(1, 4)
            .Select(i => new SubtitleSearchResult { Id = i.ToString(), Language = "sv", IsSourceMatch = true });
        var candidates = SeasonDownloadService.SelectCandidates(singles.Append(match), "sv", false, false, Array.Empty<string>());
        Assert.Equal(4, candidates.Count);
        Assert.Same(match, candidates.Last());
    }
}
