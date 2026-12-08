using MARS.TTS.Application.Ports;
using MARS.TTS.Application.Services;
using Moq;

namespace MARS.TTS.Tests;

/// <summary>
/// Решение «есть ли кому играть TTS».
///
/// Раньше очередь смотрела только на счётчик подключений браузерного хаба и
/// выбрасывала сообщения, даже когда бот Discord сидел в голосовом канале.
/// Теперь второй источник слушателей — активный голосовой релей.
/// </summary>
public class TtsPlaybackAvailabilityTests
{
    private readonly Mock<ITtsHubPresence> _hub = new();
    private readonly Mock<ITtsDiscordRelay> _discord = new();

    [Fact]
    public async Task HubPlayerIsEnoughAndDiscordIsNotAsked()
    {
        _hub.SetupGet(presence => presence.ConnectedClients).Returns(1);

        Assert.True(Create().HasBrowserPlayers);
        Assert.True(await Create().HasListenersAsync(TestContext.Current.CancellationToken));

        _discord.Verify(relay => relay.IsActiveAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ActiveDiscordRelayCountsAsListener()
    {
        _hub.SetupGet(presence => presence.ConnectedClients).Returns(0);
        _discord
            .Setup(relay => relay.IsActiveAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        Assert.False(Create().HasBrowserPlayers);
        Assert.True(await Create().HasListenersAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task NoHubPlayersAndInactiveDiscordMeansNoListeners()
    {
        _hub.SetupGet(presence => presence.ConnectedClients).Returns(0);
        _discord
            .Setup(relay => relay.IsActiveAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        Assert.False(await Create().HasListenersAsync(TestContext.Current.CancellationToken));

        _discord.Verify(relay => relay.IsActiveAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    private TtsPlaybackAvailability Create() => new(_hub.Object, _discord.Object);
}
