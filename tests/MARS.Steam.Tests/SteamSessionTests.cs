using MARS.Steam.Application.Models;
using MARS.Steam.Application.Ports;
using MARS.Steam.Infrastructure.Steam;
using MARS.Steam.Tests.Fakes;
using Microsoft.Extensions.Logging;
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
    private const uint GameDataFlags =
        (uint)EClientPersonaStateFlag.Presence | (uint)EClientPersonaStateFlag.GameDataBlob;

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
        var state = new CMsgClientPersonaState { status_flags = GameDataFlags };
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
    public async Task PartialPersonaStateDoesNotOverwriteGameData()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);
        var full = new CMsgClientPersonaState { status_flags = GameDataFlags };
        full.friends.Add(
            new CMsgClientPersonaState.Friend
            {
                friendid = SteamId,
                game_played_app_id = 730,
                game_lobby_id = 55,
            }
        );
        session.OnPersonaState(full);

        // Ответ Steam на RequestFriendData: флаги без GameDataBlob, поля игры пустые.
        var partial = new CMsgClientPersonaState
        {
            status_flags = (uint)(
                EClientPersonaStateFlag.Presence | EClientPersonaStateFlag.GameExtraInfo
            ),
        };
        partial.friends.Add(new CMsgClientPersonaState.Friend { friendid = SteamId });
        session.OnPersonaState(partial);

        var presences = await session.RequestPresenceAsync(
            ["76561197960287930"],
            TestContext.Current.CancellationToken
        );

        Assert.Equal(730, Assert.Single(presences).AppId);
        Assert.Equal("55", presences[0].LobbyId);

        // Полное обновление с пустыми полями игры (выход из лобби) снимок очищает.
        var cleared = new CMsgClientPersonaState { status_flags = GameDataFlags };
        cleared.friends.Add(new CMsgClientPersonaState.Friend { friendid = SteamId });
        session.OnPersonaState(cleared);

        presences = await session.RequestPresenceAsync(
            ["76561197960287930"],
            TestContext.Current.CancellationToken
        );

        Assert.Equal(0, Assert.Single(presences).AppId);
        Assert.Null(presences[0].LobbyId);
    }

    [Fact]
    public void FullPersonaStateSetsOnlineAndFullSnapshot()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);
        var state = new CMsgClientPersonaState
        {
            status_flags = GameDataFlags | (uint)EClientPersonaStateFlag.Status,
        };
        state.friends.Add(
            new CMsgClientPersonaState.Friend
            {
                friendid = SteamId,
                persona_state = 1,
                game_played_app_id = 730,
                game_lobby_id = 55,
            }
        );

        session.OnPersonaState(state);

        var snapshot = session.GetPresenceSnapshot(SteamId.ToString());

        Assert.True(snapshot.HasFullState);
        Assert.True(snapshot.IsOnline);
        Assert.Equal(730, snapshot.AppId);
    }

    [Fact]
    public void StatusOnlyMessageUpdatesOnlineWithoutLosingGame()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);
        var game = new CMsgClientPersonaState { status_flags = GameDataFlags };
        game.friends.Add(
            new CMsgClientPersonaState.Friend
            {
                friendid = SteamId,
                game_played_app_id = 730,
                game_lobby_id = 55,
            }
        );
        session.OnPersonaState(game);

        var status = new CMsgClientPersonaState
        {
            status_flags = (uint)EClientPersonaStateFlag.Status,
        };
        status.friends.Add(
            new CMsgClientPersonaState.Friend { friendid = SteamId, persona_state = 1 }
        );
        session.OnPersonaState(status);

        var snapshot = session.GetPresenceSnapshot(SteamId.ToString());

        Assert.True(snapshot.HasFullState);
        Assert.True(snapshot.IsOnline);
        Assert.Equal(730, snapshot.AppId);
    }

    [Fact]
    public void OfflineStatusWithFullStateReportsOffline()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);
        var state = new CMsgClientPersonaState
        {
            status_flags = (uint)EClientPersonaStateFlag.Status,
        };
        state.friends.Add(
            new CMsgClientPersonaState.Friend { friendid = SteamId, persona_state = 0 }
        );

        session.OnPersonaState(state);

        var snapshot = session.GetPresenceSnapshot(SteamId.ToString());

        Assert.True(snapshot.HasFullState);
        Assert.False(snapshot.IsOnline);
    }

    [Fact]
    public void PartialPersonaStateDoesNotMarkFullStateOrOnline()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);
        var partial = new CMsgClientPersonaState
        {
            status_flags = (uint)(
                EClientPersonaStateFlag.Presence
                | EClientPersonaStateFlag.PlayerName
                | EClientPersonaStateFlag.GameExtraInfo
            ),
        };
        partial.friends.Add(
            new CMsgClientPersonaState.Friend { friendid = SteamId, persona_state = 1 }
        );

        session.OnPersonaState(partial);

        var snapshot = session.GetPresenceSnapshot(SteamId.ToString());

        Assert.False(snapshot.HasFullState);
        Assert.False(snapshot.IsOnline);
        Assert.Equal(0, snapshot.AppId);
    }

    [Fact]
    public void PartialPersonaStateDoesNotOverwriteOnlineOrFullState()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);
        var full = new CMsgClientPersonaState
        {
            status_flags = GameDataFlags | (uint)EClientPersonaStateFlag.Status,
        };
        full.friends.Add(
            new CMsgClientPersonaState.Friend
            {
                friendid = SteamId,
                persona_state = 1,
                game_played_app_id = 730,
                game_lobby_id = 55,
            }
        );
        session.OnPersonaState(full);

        var partial = new CMsgClientPersonaState
        {
            status_flags = (uint)(
                EClientPersonaStateFlag.Presence | EClientPersonaStateFlag.GameExtraInfo
            ),
        };
        partial.friends.Add(
            new CMsgClientPersonaState.Friend { friendid = SteamId, persona_state = 0 }
        );
        session.OnPersonaState(partial);

        var snapshot = session.GetPresenceSnapshot(SteamId.ToString());

        Assert.True(snapshot.HasFullState);
        Assert.True(snapshot.IsOnline);
        Assert.Equal(730, snapshot.AppId);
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
    public void ChatInviteLobbyWithKnownPresenceEnqueuesInvite()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);
        AddFullPresence(session, appId: 1778820, lobbyId: 0);

        session.OnChatInvite(EChatRoomType.Lobby, 109775241030330158, SteamId);

        var invite = Assert.Single(session.TakePendingInvites());

        Assert.Equal("76561197960287930", invite.SenderSteamId64);
        Assert.Equal(1778820, invite.AppId);
        Assert.Equal("109775241030330158", invite.LobbyId);
        Assert.Null(invite.OwnerSteamId64);
    }

    [Fact]
    public void ChatInviteAcceptsAppIdWhenCachedLobbyDiffers()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);
        AddFullPresence(session, appId: 1778820, lobbyId: 55);

        session.OnChatInvite(EChatRoomType.Lobby, 109775241030330158, SteamId);

        var invite = Assert.Single(session.TakePendingInvites());

        Assert.Equal(1778820, invite.AppId);
        Assert.Equal("109775241030330158", invite.LobbyId);
    }

    [Fact]
    public void ChatInviteIgnoresNonLobbyRoomType()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);
        AddFullPresence(session, appId: 1778820, lobbyId: 55);

        session.OnChatInvite(EChatRoomType.Friend, 109775241030330158, SteamId);
        session.OnChatInvite(EChatRoomType.MUC, 109775241030330158, SteamId);

        Assert.Empty(session.TakePendingInvites());
    }

    [Fact]
    public void ChatInviteWithoutKnownAppIdIsSkipped()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);

        session.OnChatInvite(EChatRoomType.Lobby, 109775241030330158, SteamId);

        Assert.Empty(session.TakePendingInvites());
    }

    [Fact]
    public void ChatInviteWithZeroLobbyIdIsSkipped()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);
        AddFullPresence(session, appId: 1778820, lobbyId: 55);

        session.OnChatInvite(EChatRoomType.Lobby, 0, SteamId);

        Assert.Empty(session.TakePendingInvites());
    }

    [Fact]
    public void ChatInviteLogsInformationWithSenderLobbyAndApp()
    {
        var logger = new RecordingLogger<SteamSession>();
        var session = new SteamSession(logger);
        AddFullPresence(session, appId: 1778820, lobbyId: 0);

        session.OnChatInvite(EChatRoomType.Lobby, 109775241030330158, SteamId);

        Assert.Contains(logger.Levels, level => level == LogLevel.Information);
        Assert.Contains(
            logger.Messages,
            message =>
                message.Contains("76561197960287930", StringComparison.Ordinal)
                && message.Contains("109775241030330158", StringComparison.Ordinal)
                && message.Contains("1778820", StringComparison.Ordinal)
        );
    }

    [Fact]
    public void FriendInviteGameLogsInformationWithMetadataOnly()
    {
        var logger = new RecordingLogger<SteamSession>();
        var session = new SteamSession(logger);
        const string rawText =
            "[lobbyinvite appid=\"1778820\" lobbyid=\"109775241234567890\"]x[/lobbyinvite]";

        session.OnFriendMessage(EChatEntryType.InviteGame, SteamId, rawText);

        Assert.Contains(logger.Levels, level => level == LogLevel.Information);
        Assert.Contains(
            logger.Messages,
            message =>
                message.Contains("76561197960287930", StringComparison.Ordinal)
                && message.Contains(
                    rawText.Length.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    StringComparison.Ordinal
                )
        );
        Assert.DoesNotContain(
            logger.Messages,
            message => message.Contains(rawText, StringComparison.Ordinal)
        );
    }

    [Fact]
    public void InviteToGameWithKnownPresenceEnqueuesInvite()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);
        var state = new CMsgClientPersonaState
        {
            status_flags = GameDataFlags | (uint)EClientPersonaStateFlag.Status,
        };
        state.friends.Add(
            new CMsgClientPersonaState.Friend
            {
                friendid = SteamId,
                persona_state = 1,
                game_played_app_id = 730,
                game_lobby_id = 55,
            }
        );
        session.OnPersonaState(state);

        session.OnInviteToGame(
            new CMsgClientInviteToGame
            {
                steam_id_dest = 0,
                steam_id_src = SteamId,
                connect_string = "+connect_lobby 55",
            }
        );

        var invite = Assert.Single(session.TakePendingInvites());

        Assert.Equal("76561197960287930", invite.SenderSteamId64);
        Assert.Equal(730, invite.AppId);
        Assert.Equal("55", invite.LobbyId);
        Assert.Null(invite.OwnerSteamId64);
    }

    [Fact]
    public void InviteToGameAcceptsAppIdWhenCachedLobbyDiffers()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);
        var state = new CMsgClientPersonaState
        {
            status_flags = GameDataFlags | (uint)EClientPersonaStateFlag.Status,
        };
        state.friends.Add(
            new CMsgClientPersonaState.Friend
            {
                friendid = SteamId,
                persona_state = 1,
                game_played_app_id = 730,
                game_lobby_id = 55,
            }
        );
        session.OnPersonaState(state);

        session.OnInviteToGame(
            new CMsgClientInviteToGame
            {
                steam_id_src = SteamId,
                connect_string = "+connect_lobby 77",
            }
        );

        var invite = Assert.Single(session.TakePendingInvites());

        Assert.Equal(730, invite.AppId);
        Assert.Equal("77", invite.LobbyId);
    }

    [Fact]
    public void InviteToGameWithoutKnownAppIdIsSkipped()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);

        session.OnInviteToGame(
            new CMsgClientInviteToGame
            {
                steam_id_src = SteamId,
                connect_string = "+connect_lobby 55",
            }
        );

        Assert.Empty(session.TakePendingInvites());
    }

    [Fact]
    public void InviteToGameLogsInformationWithoutRawConnectString()
    {
        var logger = new RecordingLogger<SteamSession>();
        var session = new SteamSession(logger);
        var state = new CMsgClientPersonaState
        {
            status_flags = GameDataFlags | (uint)EClientPersonaStateFlag.Status,
        };
        state.friends.Add(
            new CMsgClientPersonaState.Friend
            {
                friendid = SteamId,
                persona_state = 1,
                game_played_app_id = 730,
            }
        );
        session.OnPersonaState(state);

        session.OnInviteToGame(
            new CMsgClientInviteToGame
            {
                steam_id_src = SteamId,
                connect_string = "+connect_lobby 55 +secret_arg value",
            }
        );

        Assert.Contains(logger.Levels, level => level == LogLevel.Information);
        Assert.Contains(
            logger.Messages,
            message =>
                message.Contains("76561197960287930", StringComparison.Ordinal)
                && message.Contains("55", StringComparison.Ordinal)
                && message.Contains("730", StringComparison.Ordinal)
        );
        Assert.DoesNotContain(
            logger.Messages,
            message => message.Contains("+connect_lobby 55", StringComparison.Ordinal)
        );
    }

    [Fact]
    public void FriendInviteGameEnqueuesParsedInvite()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);

        session.OnFriendMessage(
            EChatEntryType.InviteGame,
            SteamId,
            "[lobbyinvite appid=\"1778820\" lobbyid=\"109775241234567890\"]x[/lobbyinvite]"
        );

        var invite = Assert.Single(session.TakePendingInvites());

        Assert.Equal("76561197960287930", invite.SenderSteamId64);
        Assert.Equal(1778820, invite.AppId);
        Assert.Equal("109775241234567890", invite.LobbyId);
        Assert.Null(invite.OwnerSteamId64);
        Assert.Empty(session.TakePendingInvites());
    }

    [Fact]
    public void FriendChatMessageWithJoinLobbyLinkEnqueuesInvite()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);

        session.OnFriendMessage(
            EChatEntryType.ChatMsg,
            SteamId,
            "заходи steam://joinlobby/730/55/76561197960287930"
        );

        var invite = Assert.Single(session.TakePendingInvites());

        Assert.Equal(730, invite.AppId);
        Assert.Equal("55", invite.LobbyId);
        Assert.Equal("76561197960287930", invite.OwnerSteamId64);
    }

    [Fact]
    public void FriendChatMessageWithoutLinkIsIgnored()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);

        session.OnFriendMessage(EChatEntryType.ChatMsg, SteamId, "просто привет");

        Assert.Empty(session.TakePendingInvites());
    }

    [Fact]
    public void UnrecognizedInviteGameIsLoggedOnDebugWithoutRawText()
    {
        var logger = new RecordingLogger<SteamSession>();
        var session = new SteamSession(logger);
        const string rawText = "секретное приватное сообщение пользователя";

        session.OnFriendMessage(EChatEntryType.InviteGame, SteamId, rawText);

        Assert.Empty(session.TakePendingInvites());
        Assert.Contains(logger.Levels, level => level == LogLevel.Debug);
        Assert.Contains(
            logger.Messages,
            message =>
                message.Contains("76561197960287930", StringComparison.Ordinal)
                && message.Contains("InviteGame", StringComparison.Ordinal)
                && message.Contains(
                    rawText.Length.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    StringComparison.Ordinal
                )
        );
        Assert.DoesNotContain(
            logger.Messages,
            message => message.Contains(rawText, StringComparison.Ordinal)
        );
    }

    [Fact]
    public async Task DisconnectClearsPendingInvites()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);
        session.OnFriendMessage(EChatEntryType.InviteGame, SteamId, "steam://joinlobby/730/55");

        await session.DisconnectAsync();

        Assert.Empty(session.TakePendingInvites());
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
    public async Task InviteFriendWithoutConnectionFails()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);

        var result = await session.InviteFriendAsync(
            "76561197960287930",
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Success);
        Assert.Contains(
            "MARS.Steam не подключён к Steam",
            result.Message,
            StringComparison.Ordinal
        );
        Assert.Empty(session.FriendInviteWaiters);
    }

    [Fact]
    public async Task InviteFriendRejectsMalformedSteamId()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);

        var result = await session.InviteFriendCoreAsync(
            CreateFriends(),
            "12345",
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Success);
        Assert.Contains("SteamID64", result.Message, StringComparison.Ordinal);
        Assert.Empty(session.FriendInviteWaiters);
    }

    [Fact]
    public async Task InviteFriendSkipsExistingFriend()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);
        session.Friends.Replace([SteamId]);

        var result = await session.InviteFriendCoreAsync(
            CreateFriends(),
            "76561197960287930",
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Success);
        Assert.Contains("уже в друзьях", result.Message, StringComparison.Ordinal);
        Assert.Empty(session.FriendInviteWaiters);
    }

    [Theory]
    [InlineData(EResult.OK, true, "отправлен")]
    [InlineData(EResult.DuplicateRequest, true, "уже отправлен")]
    [InlineData(EResult.LimitedUserAccount, false, "ограничен")]
    [InlineData(EResult.AccountLimitExceeded, false, "лимит")]
    [InlineData(EResult.RateLimitExceeded, false, "частот")]
    [InlineData(EResult.Blocked, false, "заблокировал")]
    [InlineData(EResult.Ignored, false, "игнорирует")]
    [InlineData(EResult.Timeout, false, "таймаут")]
    [InlineData(EResult.Fail, false, "Fail")]
    public void FriendInviteResultIsMapped(EResult result, bool success, string fragment)
    {
        var mapped = SteamSession.MapFriendInviteResult(result);

        Assert.Equal(success, mapped.Success);
        Assert.Contains(fragment, mapped.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task FriendAddedCallbackCompletesInviteWaiterAndClearsIt()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);
        var waiter = new TaskCompletionSource<SteamFriendInviteResult>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        session.FriendInviteWaiters[SteamId] = waiter;

        session.OnFriendAdded(EResult.OK, SteamId);

        var result = await waiter.Task.WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Success);
        Assert.Contains("отправлен", result.Message, StringComparison.Ordinal);
        Assert.Empty(session.FriendInviteWaiters);
    }

    [Fact]
    public async Task ConcurrentInvitesShareSingleWaiter()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);
        var friends = CreateFriends();
        var cancellationToken = TestContext.Current.CancellationToken;

        var first = session.InviteFriendCoreAsync(
            friends,
            "76561197960287930",
            cancellationToken,
            TimeSpan.FromSeconds(5)
        );
        var second = session.InviteFriendCoreAsync(
            friends,
            "76561197960287930",
            cancellationToken,
            TimeSpan.FromSeconds(5)
        );

        Assert.Single(session.FriendInviteWaiters);

        session.OnFriendAdded(EResult.OK, SteamId);

        var results = await Task.WhenAll(first, second);

        Assert.All(results, result => Assert.True(result.Success));
        Assert.Empty(session.FriendInviteWaiters);
    }

    [Fact]
    public async Task InviteFriendTimeoutFailsAndClearsWaiter()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);

        var result = await session.InviteFriendCoreAsync(
            CreateFriends(),
            "76561197960287930",
            TestContext.Current.CancellationToken,
            TimeSpan.FromMilliseconds(30)
        );

        Assert.False(result.Success);
        Assert.Contains("таймаут", result.Message, StringComparison.Ordinal);
        Assert.Empty(session.FriendInviteWaiters);
    }

    [Fact]
    public async Task InviteFriendCancellationThrowsAndClearsWaiter()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);
        var friends = CreateFriends();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            session.InviteFriendCoreAsync(
                friends,
                "76561197960287930",
                cancellation.Token,
                TimeSpan.FromSeconds(5)
            )
        );

        Assert.Empty(session.FriendInviteWaiters);
    }

    [Fact]
    public async Task DisconnectCancelsPendingInviteWaiter()
    {
        var session = new SteamSession(NullLogger<SteamSession>.Instance);
        var waiter = new TaskCompletionSource<SteamFriendInviteResult>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        session.FriendInviteWaiters[SteamId] = waiter;

        await session.DisconnectAsync();

        Assert.True(waiter.Task.IsCanceled);
        Assert.Empty(session.FriendInviteWaiters);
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

    private static void AddFullPresence(SteamSession session, uint appId, ulong lobbyId)
    {
        var state = new CMsgClientPersonaState
        {
            status_flags = GameDataFlags | (uint)EClientPersonaStateFlag.Status,
        };
        state.friends.Add(
            new CMsgClientPersonaState.Friend
            {
                friendid = SteamId,
                persona_state = 1,
                game_played_app_id = appId,
                game_lobby_id = lobbyId,
            }
        );
        session.OnPersonaState(state);
    }

    private static SteamFriends CreateFriends()
    {
        var client = new SteamClient(
            SteamConfiguration.Create(configurator =>
                configurator.WithProtocolTypes(ProtocolTypes.Tcp)
            )
        );

        return client.GetHandler<SteamFriends>()!;
    }
}
