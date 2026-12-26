using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Application.Services.Entitys.Commands;
using MARS.Platform.Infrastructure.Grpc;
using Moq;

namespace MARS.Commands.Tests.Commands;

/// <summary>
/// !srlist принимает количество первым и URL вторым: позиционный разбор обязан
/// класть URL в playlistQuery, а не пытаться разобрать его как число.
/// </summary>
public class SrlistCommandTests
{
    private const string PlaylistUrl = "https://youtube.com/playlist?list=PL1";

    [Fact]
    public void ParsesCountAndPlaylistUrl()
    {
        var parameters = CreateCommand().ParseParameters($"5 {PlaylistUrl}");

        Assert.Equal(5, parameters["tracksCount"]);
        Assert.Equal(PlaylistUrl, parameters["playlistQuery"]);
    }

    [Fact]
    public void UrlWithoutCountReportsIntegerFormatWithUsage()
    {
        var error = Assert.Throws<CommandParameterException>(() =>
            CreateCommand().ParseParameters(PlaylistUrl)
        );

        Assert.Equal(
            "Параметр 'tracksCount' должен быть целым числом. Использование: srlist <tracksCount> <playlistQuery>",
            error.Message
        );
    }

    [Fact]
    public void MissingPlaylistUrlReportsUsage()
    {
        var error = Assert.Throws<CommandParameterException>(() =>
            CreateCommand().ParseParameters("10")
        );

        Assert.Equal(
            "Не хватает параметра 'playlistQuery'. Использование: srlist <tracksCount> <playlistQuery>",
            error.Message
        );
    }

    private static SrlistCommand CreateCommand() => new(new Mock<IMarsGrpcClient>().Object);
}
