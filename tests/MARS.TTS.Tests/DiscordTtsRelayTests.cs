using Grpc.Core;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Discord;
using MARS.TTS.Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.TTS.Tests;

/// <summary>
/// Доставка озвученной фразы в Discord.
///
/// TTS не должен зависеть от доступности Discord: ошибка доставки только
/// журналируется, обычное воспроизведение в браузере продолжается.
/// </summary>
public class DiscordTtsRelayTests
{
    private readonly Mock<IDiscordApi> _discord = new();
    private readonly DiscordTtsRelay _relay;

    public DiscordTtsRelayTests()
    {
        var client = new Mock<IMarsGrpcClient>();
        client.SetupGet(instance => instance.Discord).Returns(_discord.Object);
        _relay = new DiscordTtsRelay(client.Object, NullLogger<DiscordTtsRelay>.Instance);
    }

    [Fact]
    public async Task WavAndTextAreForwarded()
    {
        var wav = new byte[] { 1, 2, 3, 4 };

        await _relay.RelayAsync(wav, "привет", TestContext.Current.CancellationToken);

        _discord.Verify(
            instance => instance.PlaySpeechAsync(wav, "привет", It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task EmptyWavIsNotSent()
    {
        await _relay.RelayAsync([], "привет", TestContext.Current.CancellationToken);

        _discord.Verify(
            instance =>
                instance.PlaySpeechAsync(
                    It.IsAny<byte[]>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task DiscordFailureDoesNotPropagate()
    {
        _discord
            .Setup(instance =>
                instance.PlaySpeechAsync(
                    It.IsAny<byte[]>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new RpcException(new Status(StatusCode.Unavailable, "discord down")));

        await _relay.RelayAsync(new byte[] { 1 }, "текст", TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ActiveStateIsReported()
    {
        _discord
            .Setup(instance => instance.GetSpeechRoutingEnabledAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        Assert.True(await _relay.IsActiveAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ActiveStateIsCachedBetweenCalls()
    {
        _discord
            .Setup(instance => instance.GetSpeechRoutingEnabledAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        await _relay.IsActiveAsync(TestContext.Current.CancellationToken);
        await _relay.IsActiveAsync(TestContext.Current.CancellationToken);

        _discord.Verify(
            instance => instance.GetSpeechRoutingEnabledAsync(It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task StatusQueryFailureIsInactive()
    {
        _discord
            .Setup(instance => instance.GetSpeechRoutingEnabledAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RpcException(new Status(StatusCode.Unavailable, "discord down")));

        Assert.False(await _relay.IsActiveAsync(TestContext.Current.CancellationToken));
    }
}
