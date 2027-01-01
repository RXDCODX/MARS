using MARS.Steam.Infrastructure.Steam;
using MARS.Steam.Tests.Fakes;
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
