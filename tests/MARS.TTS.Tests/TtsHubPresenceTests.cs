using MARS.TTS.Api.Hub.Hubs;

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
        var hub = new TtsHub(presence);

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
        var hub = new TtsHub(presence);

        await hub.OnDisconnectedAsync(null);

        Assert.Equal(0, presence.ConnectedClients);

        await hub.OnConnectedAsync();
        Assert.Equal(1, presence.ConnectedClients);
    }
}
