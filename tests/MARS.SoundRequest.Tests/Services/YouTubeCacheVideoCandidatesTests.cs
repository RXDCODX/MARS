using MARS.Platform.Infrastructure.YouTube;
using MARS.SoundRequest.Infrastructure.Services.YouTubeCache;

namespace MARS.SoundRequest.Tests.Services;

public sealed class YouTubeCacheVideoCandidatesTests
{
    [Fact]
    public void BuildsCandidatesByHeightDescendingWithBestStreamPerHeight()
    {
        var streams = new[]
        {
            new YouTubeVideoStream("137", "mp4", 1920, 1080, 5_000_000),
            new YouTubeVideoStream("299", "mp4", 1920, 1080, 8_000_000),
            new YouTubeVideoStream("136", "mp4", 1280, 720, 2_500_000),
            new YouTubeVideoStream("247", "webm", 1280, 720, 2_000_000),
            new YouTubeVideoStream("22", "mp4", 1280, 720, 1_500_000, HasAudio: true),
            new YouTubeVideoStream("135", "mp4", 854, 480, 1_000_000),
            new YouTubeVideoStream("18", "mp4", 640, 360, 500_000, HasAudio: true),
            new YouTubeVideoStream("140", "m4a", 0, 0, 128_000, HasAudio: true),
        };

        var candidates = YouTubeCacheWindowWorker.BuildVideoCandidates(streams, 1080);

        Assert.Equal(new[] { "299", "22", "135", "18" }, candidates.Select(s => s.FormatId));
        Assert.Equal(new[] { 1080, 720, 480, 360 }, candidates.Select(s => s.Height));
    }

    [Theory]
    [InlineData(0, "299")]
    [InlineData(1, "22")]
    [InlineData(2, "135")]
    [InlineData(3, "18")]
    [InlineData(10, "18")]
    public void SelectVideoCandidateByAttemptFallsBackToLast(int attempt, string expectedFormatId)
    {
        var candidates = new[]
        {
            new YouTubeVideoStream("299", "mp4", 1920, 1080, 8_000_000),
            new YouTubeVideoStream("22", "mp4", 1280, 720, 1_500_000, true),
            new YouTubeVideoStream("135", "mp4", 854, 480, 1_000_000),
            new YouTubeVideoStream("18", "mp4", 640, 360, 500_000, true),
        };

        var selected = YouTubeCacheWindowWorker.SelectVideoCandidate(candidates, attempt);

        Assert.NotNull(selected);
        Assert.Equal(expectedFormatId, selected.FormatId);
    }

    [Fact]
    public void RespectsVideoMaxHeightWithoutHigherFormats()
    {
        var streams = new[]
        {
            new YouTubeVideoStream("137", "mp4", 1920, 1080, 5_000_000),
            new YouTubeVideoStream("136", "mp4", 1280, 720, 2_500_000),
            new YouTubeVideoStream("135", "mp4", 854, 480, 1_000_000),
        };

        var candidates = YouTubeCacheWindowWorker.BuildVideoCandidates(streams, 720);

        Assert.Equal(new[] { "136", "135" }, candidates.Select(s => s.FormatId));
    }

    [Fact]
    public void ZeroMaxHeightDisablesLimitButStillSkipsUnknownHeight()
    {
        var streams = new[]
        {
            new YouTubeVideoStream("137", "mp4", 1920, 1080, 5_000_000),
            new YouTubeVideoStream("136", "mp4", 1280, 720, 2_500_000),
            new YouTubeVideoStream("unknown", "mp4", 0, 0, 1_000_000),
        };

        var candidates = YouTubeCacheWindowWorker.BuildVideoCandidates(streams, 0);

        Assert.Equal(new[] { "137", "136" }, candidates.Select(s => s.FormatId));
    }

    [Fact]
    public void FallsBackToAllStreamsWhenNoneWithinMaxHeight()
    {
        var streams = new[]
        {
            new YouTubeVideoStream("137", "mp4", 1920, 1080, 5_000_000),
            new YouTubeVideoStream("400", "mp4", 2560, 1440, 9_000_000),
        };

        var candidates = YouTubeCacheWindowWorker.BuildVideoCandidates(streams, 720);

        Assert.Equal(new[] { "400", "137" }, candidates.Select(s => s.FormatId));
    }

    [Fact]
    public void EmptyStreamsProduceNoCandidates()
    {
        Assert.Empty(YouTubeCacheWindowWorker.BuildVideoCandidates([], 1080));
        Assert.Null(YouTubeCacheWindowWorker.SelectVideoCandidate([], 0));
    }
}
