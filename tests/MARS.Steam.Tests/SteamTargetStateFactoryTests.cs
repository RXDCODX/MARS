using MARS.Shared.Constants.Steam;
using MARS.Steam.Application.Models;
using MARS.Steam.Application.Ports;
using MARS.Steam.Application.Services;
using MARS.Steam.Domain.Entities;
using MARS.Steam.Tests.Fakes;

namespace MARS.Steam.Tests;

/// <summary>
/// Статус цели — наблюдаемое состояние: офлайн аккаунта и отсутствие дружбы не
/// должны выглядеть как «просто не в лобби».
/// </summary>
public sealed class SteamTargetStateFactoryTests
{
    private const string SteamId = "76561197960287930";

    [Fact]
    public void FriendInLobbyIsReportedAsInLobby()
    {
        var session = new FakeSteamSession();
        session.AddFriend(SteamId);

        var state = Create(session, new SteamTarget { LastAppId = 730, LastLobbyId = "55" });

        Assert.Equal(SteamTargetStatus.InLobby, state.Status);
        Assert.Equal(730, state.AppId);
        Assert.Equal("55", state.LobbyId);
    }

    [Fact]
    public void FriendWithoutLobbyIsReportedAsNotInLobby()
    {
        var session = new FakeSteamSession();
        session.AddFriend(SteamId);

        var state = Create(session, new SteamTarget());

        Assert.Equal(SteamTargetStatus.NotInLobby, state.Status);
    }

    [Fact]
    public void StrangerIsReportedAsNotFriend()
    {
        var session = new FakeSteamSession();

        var state = Create(session, new SteamTarget());

        Assert.Equal(SteamTargetStatus.NotFriend, state.Status);
    }

    [Fact]
    public void OfflineAccountDoesNotInventLobbyState()
    {
        var session = new FakeSteamSession { IsConnected = false };
        session.AddFriend(SteamId);

        var state = Create(session, new SteamTarget { LastAppId = 730, LastLobbyId = "55" });

        Assert.Equal(SteamTargetStatus.AccountOffline, state.Status);
    }

    [Fact]
    public void StateCarriesStreamerLoginForUi()
    {
        var session = new FakeSteamSession();
        session.AddFriend(SteamId);

        var state = Create(
            session,
            new SteamTarget { Streamer = new SteamStreamer { TwitchLogin = "streamer" } }
        );

        Assert.Equal("streamer", state.StreamerTwitchLogin);
        Assert.Equal(SteamId, state.SteamId64);
    }

    private static SteamTargetStateDto Create(ISteamSession session, SteamTarget target)
    {
        target.SteamId64 = string.IsNullOrEmpty(target.SteamId64) ? SteamId : target.SteamId64;

        return new SteamTargetStateFactory(session).Create(target);
    }
}
