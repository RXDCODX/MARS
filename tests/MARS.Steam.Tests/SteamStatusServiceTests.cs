using MARS.Shared.Constants.Steam;
using MARS.Steam.Application.Services;
using MARS.Steam.Domain.Entities;
using MARS.Steam.Tests.Fakes;

namespace MARS.Steam.Tests;

/// <summary>Снимок и состояния целей для хаба и <c>GET state</c>.</summary>
public sealed class SteamStatusServiceTests
{
    [Fact]
    public async Task StatesAreOrderedAndCarryStreamerLogin()
    {
        var accounts = new InMemoryAccountRepository();
        var targets = new InMemoryTargetRepository();
        targets.Items.Add(
            new SteamTarget
            {
                Id = 2,
                SteamId64 = "76561197960287931",
                Streamer = new SteamStreamer { TwitchLogin = "second" },
            }
        );
        targets.Items.Add(
            new SteamTarget
            {
                Id = 1,
                SteamId64 = "76561197960287930",
                Streamer = new SteamStreamer { TwitchLogin = "first" },
            }
        );

        var session = new FakeSteamSession();
        session.AddFriend("76561197960287930");
        var service = new SteamStatusService(
            accounts,
            targets,
            new SteamTargetStateFactory(session)
        );

        var states = await service.GetTargetStatesAsync(TestContext.Current.CancellationToken);

        Assert.Equal([1L, 2L], states.Select(state => state.TargetId));
        Assert.Equal("first", states[0].StreamerTwitchLogin);
        Assert.Equal(SteamTargetStatus.NotInLobby, states[0].Status);
        Assert.Equal(SteamTargetStatus.NotFriend, states[1].Status);
    }

    [Fact]
    public async Task SnapshotWithoutAccountIsStillValid()
    {
        var service = new SteamStatusService(
            new InMemoryAccountRepository(),
            new InMemoryTargetRepository(),
            new SteamTargetStateFactory(new FakeSteamSession())
        );

        var snapshot = await service.GetSnapshotAsync(TestContext.Current.CancellationToken);

        Assert.Null(snapshot.Account);
        Assert.Empty(snapshot.Targets);
    }
}
