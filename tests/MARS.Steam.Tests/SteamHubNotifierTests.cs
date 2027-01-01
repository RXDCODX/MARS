using MARS.Steam.Api.Hubs;
using MARS.Steam.Application.Models;
using Microsoft.AspNetCore.SignalR;
using Moq;

namespace MARS.Steam.Tests;

/// <summary>Дельты состояния уходят всем подключённым клиентам хаба.</summary>
public sealed class SteamHubNotifierTests
{
    [Fact]
    public async Task TargetStateIsBroadcastToAllClients()
    {
        var clients = new Mock<ISteamHubClient>();
        var state = new SteamTargetStateDto(
            1,
            "76561197960287930",
            "streamer",
            null,
            null,
            "не в лобби",
            DateTime.UtcNow,
            new SteamTargetCheckDto(
                true,
                MARS.Shared.Constants.Steam.SteamTargetCheckConstants.OkCode,
                MARS.Shared.Constants.Steam.SteamTargetCheckConstants.OkMessage
            )
        );
        clients.Setup(client => client.TargetStateChanged(state)).Returns(Task.CompletedTask);
        var notifier = Create(clients);

        await notifier.TargetStateChangedAsync(state, TestContext.Current.CancellationToken);

        clients.Verify(client => client.TargetStateChanged(state), Times.Once);
    }

    [Fact]
    public async Task AccountStatusIsBroadcastToAllClients()
    {
        var clients = new Mock<ISteamHubClient>();
        var account = new SteamAccountDto(1, null, "mars", DateTime.UtcNow, null, null, true);
        clients.Setup(client => client.AccountStatusChanged(account)).Returns(Task.CompletedTask);
        var notifier = Create(clients);

        await notifier.AccountStatusChangedAsync(account, TestContext.Current.CancellationToken);

        clients.Verify(client => client.AccountStatusChanged(account), Times.Once);
    }

    private static SteamHubNotifier Create(Mock<ISteamHubClient> clients)
    {
        var hubClients = new Mock<IHubClients<ISteamHubClient>>();
        hubClients.SetupGet(all => all.All).Returns(clients.Object);
        var context = new Mock<IHubContext<SteamHub, ISteamHubClient>>();
        context.SetupGet(hub => hub.Clients).Returns(hubClients.Object);

        return new SteamHubNotifier(context.Object);
    }
}
