using MARS.Steam.Application.Models;
using MARS.Steam.Application.Ports;
using MARS.Steam.Infrastructure.Steam;
using Microsoft.Extensions.Logging.Abstractions;
using SteamKit2;
using SteamKit2.Internal;

namespace MARS.Steam.Tests;

/// <summary>
/// Соединение со Steam: presence, друзья, ожидание данных лобби и исход входа.
/// </summary>
/// <remarks>
/// Сеть не нужна: клиент SteamKit2 создаётся, но не подключается, а presence и
/// ответы лобби подаются теми же protobuf-сообщениями, что присылает Steam.
/// </remarks>
public sealed class SteamSessionTests
{
    private const ulong SteamId = 76561197960287930;

    [Fact]
    public void FreshSessionIsDisconnectedAndHasNoFriends()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);

        Assert.False(session.IsConnected);
        Assert.False(session.IsFriend("76561197960287930"));
        Assert.False(session.IsFriend("not-a-steam-id"));
        Assert.Null(session.SteamId64);
    }

    [Fact]
    public void FriendsRegistryDrivesFriendshipCheck()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);

        session.Friends.Replace([SteamId]);

        Assert.True(session.IsFriend("76561197960287930"));
    }

    [Fact]
    public async Task LogOnWithoutAccountNameAsksForReLogin()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);

        var result = await session.LogOnAsync(null, "token", TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.True(result.RequiresReLogin);
        Assert.Contains(
            "Войдите в Steam заново",
            result.Error ?? string.Empty,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task LogOnWithoutTokenAsksForReLogin()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);

        var result = await session.LogOnAsync(
            "mars",
            string.Empty,
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Success);
        Assert.True(result.RequiresReLogin);
    }

    [Fact]
    public async Task PersonaStateFillsPresenceCache()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);
        var state = new CMsgClientPersonaState();
        state.friends.Add(
            new CMsgClientPersonaState.Friend
            {
                friendid = SteamId,
                game_played_app_id = 730,
                game_lobby_id = 55,
            }
        );
        state.friends.Add(new CMsgClientPersonaState.Friend { friendid = 76561197960287931 });

        session.OnPersonaState(state);

        var presences = await session.RequestPresenceAsync(
            ["76561197960287930", "76561197960287931", "bad"],
            TestContext.Current.CancellationToken
        );

        Assert.Equal(2, presences.Count);
        Assert.Equal(730, presences[0].AppId);
        Assert.Equal("55", presences[0].LobbyId);
        Assert.Null(presences[1].LobbyId);
    }

    [Fact]
    public async Task PresenceRequestWithoutConnectionReturnsCache()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);

        var presences = await session.RequestPresenceAsync(
            ["76561197960287930"],
            TestContext.Current.CancellationToken
        );

        Assert.Empty(presences);
    }

    [Fact]
    public async Task LobbyDataCompletesPendingWaiter()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);
        var waiter = new TaskCompletionSource<CMsgClientMMSLobbyData>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        session.LobbyWaiters[77] = waiter;

        session.OnLobbyData(
            new CMsgClientMMSLobbyData
            {
                steam_id_lobby = 77,
                num_members = 3,
                max_members = 10,
                steam_id_owner = SteamId,
                lobby_type = 0,
            }
        );

        var message = await waiter.Task;

        Assert.Equal(77UL, message.steam_id_lobby);
    }

    [Fact]
    public void LobbyDataWithoutWaiterIsIgnored()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);

        session.OnLobbyData(new CMsgClientMMSLobbyData { steam_id_lobby = 99 });

        Assert.Empty(session.LobbyWaiters);
    }

    [Fact]
    public async Task LobbyDetailsWithoutConnectionAreUnknown()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);

        Assert.Null(
            await session.GetLobbyDetailsAsync(730, "55", TestContext.Current.CancellationToken)
        );
        Assert.Null(
            await session.GetLobbyDetailsAsync(
                730,
                "not-a-lobby",
                TestContext.Current.CancellationToken
            )
        );
        Assert.Null(
            await ((ISteamLobbyDetailsProvider)session).GetAsync(
                730,
                "55",
                TestContext.Current.CancellationToken
            )
        );
    }

    [Theory]
    [InlineData(EResult.LoggedInElsewhere, true)]
    [InlineData(EResult.LogonSessionReplaced, true)]
    [InlineData(EResult.OK, false)]
    [InlineData(EResult.RemoteDisconnect, false)]
    public void LoggedOffMarksOnlySessionReplacement(EResult result, bool replaced)
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);

        session.OnLoggedOff(result);

        Assert.Equal(replaced, session.IsSessionReplaced);
    }

    [Fact]
    public async Task DisconnectCancelsPendingLobbyAndClearsPresence()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);
        var state = new CMsgClientPersonaState();
        state.friends.Add(new CMsgClientPersonaState.Friend { friendid = SteamId });
        session.OnPersonaState(state);

        var waiter = new TaskCompletionSource<CMsgClientMMSLobbyData>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        session.LobbyWaiters[1] = waiter;

        await session.DisconnectAsync();

        Assert.True(waiter.Task.IsCanceled);
        Assert.Empty(session.LobbyWaiters);
        Assert.False(session.IsConnected);
    }

    [Fact]
    public void RefreshFriendsWithoutClientKeepsRegistry()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);

        session.RefreshFriends();

        Assert.False(session.IsFriend("76561197960287930"));
    }

    [Fact]
    public void AttachHandlersKeepsBuiltInAuthTicketHandler()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);
        var client = new SteamClient(
            SteamConfiguration.Create(configurator =>
                configurator.WithProtocolTypes(ProtocolTypes.Tcp)
            )
        );

        session.AttachHandlers(client);

        Assert.NotNull(client.GetHandler<SteamAuthTicket>());
        Assert.NotNull(client.GetHandler<SteamCallbackProbe>());
    }

    [Fact]
    public async Task RefreshFriendsReadsEmptySteamList()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance)
        {
            Client = new SteamClient(
                SteamConfiguration.Create(configurator =>
                    configurator.WithProtocolTypes(ProtocolTypes.Tcp)
                )
            ),
        };

        try
        {
            session.RefreshFriends();

            Assert.False(session.IsFriend("76561197960287930"));
        }
        finally
        {
            await session.DisconnectAsync();
        }
    }

    [Theory]
    [InlineData(EResult.OK, true, false)]
    [InlineData(EResult.InvalidPassword, false, true)]
    [InlineData(EResult.Revoked, false, true)]
    [InlineData(EResult.ServiceUnavailable, false, false)]
    public void LogonResultIsMapped(EResult result, bool success, bool reLogin)
    {
        var mapped = SteamSession.MapLogonResult(result, EResult.Invalid);

        Assert.Equal(success, mapped.Success);
        Assert.Equal(reLogin, mapped.RequiresReLogin);
    }

    [Fact]
    public void LogonResultFailureCarriesSteamCode()
    {
        var mapped = SteamSession.MapLogonResult(EResult.AccessDenied, EResult.Blocked);

        Assert.False(mapped.Success);
        Assert.Contains("AccessDenied", mapped.Error ?? string.Empty, StringComparison.Ordinal);
        Assert.Contains("Blocked", mapped.Error ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PumpStopsWhenTokenIsCancelled()
    {
        var client = new SteamClient(
            SteamConfiguration.Create(configurator =>
                configurator.WithProtocolTypes(ProtocolTypes.Tcp)
            )
        );
        var callbacks = new CallbackManager(client);
        var session = new SteamSession(NullLogger<SteamSession>.Instance);

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await session.PumpAsync(callbacks, cancellation.Token);
    }
}
