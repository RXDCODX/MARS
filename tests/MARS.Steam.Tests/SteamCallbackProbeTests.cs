using MARS.Steam.Infrastructure.Steam;
using MARS.Steam.Tests.Fakes;
using Microsoft.Extensions.Logging;
using SteamKit2;
using SteamKit2.Internal;

namespace MARS.Steam.Tests;

/// <summary>Обработчик сырых сообщений Steam: чужие пакеты молча пропускаются.</summary>
public sealed class SteamCallbackProbeTests
{
    [Fact]
    public void UnknownMessageIsIgnored()
    {
        var probe = new SteamCallbackProbe();
        var raised = false;
        probe.PersonaStateReceived += _ => raised = true;
        probe.LobbyDataReceived += _ => raised = true;
        probe.InviteToGameReceived += _ => raised = true;

        probe.HandleMsg(new FakePacketMessage(EMsg.Heartbeat));

        Assert.False(raised);
    }

    [Fact]
    public void IncomingMessageIsLoggedWithPayloadPreview()
    {
        var logger = new RecordingLogger<SteamCallbackProbe>();
        var probe = new SteamCallbackProbe(logger);
        var data = new byte[] { 1, 2, 3, 4, 5 };

        probe.HandleMsg(new FakePacketMessage(EMsg.Heartbeat, data));

        Assert.Contains(logger.Levels, level => level == LogLevel.Information);
        Assert.Contains(
            logger.Messages,
            message =>
                message.Contains("300", StringComparison.Ordinal)
                && message.Contains("5 bytes", StringComparison.Ordinal)
                && message.Contains(Convert.ToBase64String(data), StringComparison.Ordinal)
        );
    }

    [Fact]
    public void PayloadPreviewIsLimitedTo300Bytes()
    {
        var logger = new RecordingLogger<SteamCallbackProbe>();
        var probe = new SteamCallbackProbe(logger);
        var data = Enumerable.Range(0, 400).Select(index => (byte)index).ToArray();

        probe.HandleMsg(new FakePacketMessage(EMsg.Heartbeat, data));

        Assert.Contains(
            logger.Messages,
            message =>
                message.Contains("400 bytes", StringComparison.Ordinal)
                && message.Contains(Convert.ToBase64String(data, 0, 300), StringComparison.Ordinal)
                && !message.Contains(Convert.ToBase64String(data), StringComparison.Ordinal)
        );
    }

    [Fact]
    public void InviteToGameMessageRaisesEventWithBody()
    {
        const ulong sender = 76561197960287930;
        var probe = new SteamCallbackProbe();
        CMsgClientInviteToGame? received = null;
        probe.InviteToGameReceived += body => received = body;

        var message = new ClientMsgProtobuf<CMsgClientInviteToGame>(EMsg.ClientInviteToGame);
        message.Body.steam_id_dest = 0;
        message.Body.steam_id_src = sender;
        message.Body.connect_string = "+connect_lobby 55";
        var packet = new PacketClientMsgProtobuf(EMsg.ClientInviteToGame, message.Serialize());

        probe.HandleMsg(packet);

        Assert.NotNull(received);
        Assert.Equal(sender, received.steam_id_src);
        Assert.Equal("+connect_lobby 55", received.connect_string);
    }
}
