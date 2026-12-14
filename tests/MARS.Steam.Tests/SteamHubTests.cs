using MARS.Steam.Api.Hubs;
using MARS.Steam.Application.Models;
using MARS.Steam.Tests.Fakes;
using Microsoft.AspNetCore.SignalR;
using Moq;

namespace MARS.Steam.Tests;

/// <summary>Хаб состояния Steam: при подключении клиент получает снимок.</summary>
public sealed class SteamHubTests
{
    [Fact]
    public async Task ConnectedClientReceivesSnapshot()
    {
        var snapshot = new SteamSnapshotDto(null, []);
        var status = new StubStatusService { Snapshot = snapshot };
        var caller = new Mock<ISteamHubClient>();
        caller
            .Setup(client => client.Snapshot(It.IsAny<SteamSnapshotDto>()))
            .Returns(Task.CompletedTask);
        var clients = new Mock<IHubCallerClients<ISteamHubClient>>();
        clients.SetupGet(all => all.Caller).Returns(caller.Object);

        var hub = new SteamHub(status)
        {
            Context = new FakeHubCallerContext(TestContext.Current.CancellationToken),
            Clients = clients.Object,
        };

        await hub.OnConnectedAsync();

        caller.Verify(client => client.Snapshot(snapshot), Times.Once);
    }
}
