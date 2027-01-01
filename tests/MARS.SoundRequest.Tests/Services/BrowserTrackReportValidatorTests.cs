using MARS.SoundRequest.Application.Models;
using MARS.SoundRequest.Application.Services;

namespace MARS.SoundRequest.Tests.Services;

public class BrowserTrackReportValidatorTests
{
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void Non_finite_duration_is_rejected(double duration)
    {
        var request = ValidRequest();
        request.DurationSeconds = duration;

        Assert.False(BrowserTrackReportValidator.TryValidate(request, out _, out _));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void Non_finite_position_is_rejected(double position)
    {
        var request = ValidRequest();
        request.PositionSeconds = position;

        Assert.False(BrowserTrackReportValidator.TryValidate(request, out _, out _));
    }

    [Fact]
    public void Valid_request_becomes_report()
    {
        var request = ValidRequest();

        Assert.True(
            BrowserTrackReportValidator.TryValidate(request, out var report, out var error)
        );
        Assert.Empty(error);
        Assert.NotNull(report);
        Assert.Equal("youtube", report!.Source);
        Assert.Equal("Song", report.Title);
        Assert.True(report.Playing);
    }

    private static BrowserTrackReportRequest ValidRequest() =>
        new()
        {
            Source = "youtube",
            Title = "Song",
            Playing = true,
            TabId = "tab-1",
            StartedAt = 1700000000000,
            PositionSeconds = 0,
        };
}
