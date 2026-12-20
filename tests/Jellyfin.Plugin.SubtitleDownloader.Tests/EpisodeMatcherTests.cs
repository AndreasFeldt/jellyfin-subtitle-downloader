using Jellyfin.Plugin.SubtitleDownloader.Services;
using Xunit;

namespace Jellyfin.Plugin.SubtitleDownloader.Tests;

public class EpisodeMatcherTests
{
    [Theory]
    [InlineData("Person.of.Interest.S01E15.720p.BluRay.x264-REWARD.srt", 1, 15)]
    [InlineData("Season 1/person.of.interest.s01e15.srt", 1, 15)]
    [InlineData("Person of Interest 1x15 Blue Code.srt", 1, 15)]
    [InlineData("S01.E15.srt", 1, 15)]
    public void ParsesSeasonAndEpisode(string name, int season, int episode)
    {
        var parsed = EpisodeMatcher.Parse(name);
        Assert.NotNull(parsed);
        Assert.Equal(season, parsed!.Value.Season);
        Assert.Equal(episode, parsed.Value.Episode);
    }

    [Theory]
    [InlineData("Episode 15.srt", 15)]
    [InlineData("E15.srt", 15)]
    [InlineData("Ep.15.eng.srt", 15)]
    public void ParsesEpisodeOnly(string name, int episode)
    {
        var parsed = EpisodeMatcher.Parse(name);
        Assert.NotNull(parsed);
        Assert.Null(parsed!.Value.Season);
        Assert.Equal(episode, parsed.Value.Episode);
    }

    [Theory]
    [InlineData("Movie.2019.1080p.x264.DDP5.1.srt")]
    [InlineData("Movie.2019.1080p.HEVC.EAC3.srt")]
    public void IgnoresNamesWithoutEpisodes(string name)
    {
        Assert.Null(EpisodeMatcher.Parse(name));
    }

    [Fact]
    public void PicksTheRightEpisodeNotTheBiggest()
    {
        var names = new[]
        {
            "Person.of.Interest.S01E01.srt",
            "Person.of.Interest.S01E15.srt",
            "Person.of.Interest.S01E16.srt",
        };
        Assert.Equal(1, EpisodeMatcher.PickEpisode(names, 1, 15));
        Assert.Equal(-1, EpisodeMatcher.PickEpisode(names, 1, 23));
    }

    [Fact]
    public void MultiSeasonPackUsesTheSeason()
    {
        var names = new[] { "S01/POI.S01E15.srt", "S02/POI.S02E15.srt" };
        Assert.Equal(1, EpisodeMatcher.PickEpisode(names, 2, 15));
        Assert.Equal(0, EpisodeMatcher.PickEpisode(names, 1, 15));
        Assert.Equal(-1, EpisodeMatcher.PickEpisode(names, 3, 15));
    }

    [Fact]
    public void EpisodeOnlyNamesNeedASingleSeasonArchive()
    {
        Assert.Equal(1, EpisodeMatcher.PickEpisode(new[] { "E14.srt", "E15.srt" }, 1, 15));
        // A file names a season, so a bare "E15" could be from any season: refuse to guess
        Assert.Equal(-1, EpisodeMatcher.PickEpisode(new[] { "S02E01.srt", "E15.srt" }, 1, 15));
    }

    [Theory]
    [InlineData("Person.of.Interest.S01.720p.BluRay.x264-REWARD", true)]
    [InlineData("Person.of.Interest.Season.1.Complete.720p.BluRay.x264-REWARD", true)]
    [InlineData("Person of Interest Complete Season 01-05.720p.BluRay.x264-REWARD", true)]
    [InlineData("Person.of.Interest.S01.480p.BluRay.X264-mRS (Complete Season 1)", true)]
    [InlineData("Person.of.Interest.S01E15.720p.BluRay.x264-REWARD", false)]
    [InlineData("Polar.2019.1080p.NF.WEB-DL.DDP5.1.H264-EVO", false)]
    public void RecognisesSeasonPacks(string name, bool expected)
    {
        Assert.Equal(expected, EpisodeMatcher.LooksLikeSeasonPack(name));
    }
}
