using MARS.TTS.Api.Hub.Hubs;
using MARS.TTS.Application.Ports;
using Moq;

namespace MARS.TTS.Tests;

/// <summary>
/// Счётчик подключений к хабу TTS: от него зависит, синтезируется ли звук.
/// </summary>
public class TtsHubPresenceTests
{
    [Fact]
    public async Task ConnectionsAreCountedAndDisconnectsAreBalanced()
    {
        var presence = new TtsHubPresence();
        var hub = new TtsHub(presence, CreateQueue());

        await hub.OnConnectedAsync();
        await hub.OnConnectedAsync();
        Assert.Equal(2, presence.ConnectedClients);

        await hub.OnDisconnectedAsync(null);
        Assert.Equal(1, presence.ConnectedClients);

        await hub.OnDisconnectedAsync(null);
        Assert.Equal(0, presence.ConnectedClients);
    }

    /// <summary>
    /// SignalR может сообщить об отключении соединения, которое не доходило до
    /// <c>OnConnectedAsync</c>. Счётчик не должен уйти в минус: иначе синтез
    /// выключился бы навсегда.
    /// </summary>
    [Fact]
    public async Task DisconnectWithoutConnectDoesNotGoNegative()
    {
        var presence = new TtsHubPresence();
        var hub = new TtsHub(presence, CreateQueue());

        await hub.OnDisconnectedAsync(null);

        Assert.Equal(0, presence.ConnectedClients);

        await hub.OnConnectedAsync();
        Assert.Equal(1, presence.ConnectedClients);
    }

    /// <summary>
    /// Поздний слушатель (Discord подключается уже после запуска TTS) должен
    /// узнать об общем mute, а не проигрывать фразы, которые плеер заглушил.
    /// </summary>
    [Fact]
    public void GetStateReturnsCurrentPlaybackState()
    {
        var queue = new Mock<ITtsQueue>();
        queue.SetupGet(q => q.IsStopped).Returns(true);
        queue.SetupGet(q => q.Volume).Returns(0.75);
        var hub = new TtsHub(new TtsHubPresence(), queue.Object);

        var state = hub.GetState();

        Assert.True(state.IsStopped);
        Assert.Equal(0.75, state.Volume);
    }

    private static ITtsQueue CreateQueue() => new Mock<ITtsQueue>().Object;
}
