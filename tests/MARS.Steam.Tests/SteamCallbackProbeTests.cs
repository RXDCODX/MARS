using MARS.Steam.Infrastructure.Steam;
using MARS.Steam.Tests.Fakes;
using SteamKit2;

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

        probe.HandleMsg(new FakePacketMessage(EMsg.Heartbeat));

        Assert.False(raised);
    }
}
