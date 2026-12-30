using System.Diagnostics.CodeAnalysis;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using MARS.Shared.Contracts.Twitch.Control;
using MARS.Shared.Kernel.Observability;
using MARS.Twitch.Api.Grpc;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Data;
using MARS.Twitch.Infrastructure.Services;
using MARS.Twitch.Infrastructure.Services.AutoMessages;
using MARS.Twitch.Infrastructure.Services.BlackList;
using MARS.Twitch.Infrastructure.Services.Connection;
using MARS.Twitch.Infrastructure.Services.Emotes;
using MARS.Twitch.Infrastructure.Services.EventSub;
using MARS.Twitch.Infrastructure.Services.HelloVideos;
using MARS.Twitch.Infrastructure.Services.Management;
using MARS.Twitch.Infrastructure.Services.MiniGamesStats;
using MARS.Twitch.Infrastructure.Services.PuntoSwitcher;
using MARS.Twitch.Infrastructure.Services.Rewards;
using MARS.Twitch.Infrastructure.Services.StreamManagement;
using MARS.Twitch.Tests.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TwitchLib.Api.Interfaces;
using TwitchLib.Client.Interfaces;

namespace MARS.Twitch.Tests.Grpc;

[ExcludeFromCodeCoverage]
public class TwitchControlGrpcServiceTests
{
    [Fact]
    public async Task GetConnectionStateReportsEventSubAndChat()
    {
        var eventSub = new Mock<EventSubService>(
            Mock.Of<ITwitchAPI>(),
            NullLogger<EventSubService>.Instance,
            TwitchTokenServiceStub.WithoutToken(),
            Mock.Of<IHostApplicationLifetime>(),
            OfflineEventSub.Create()
        );
        eventSub.SetupGet(service => service.IsWebSocketConnected).Returns(true);
        var connection = new Mock<ITwitchConnectionState>();
        connection.SetupGet(service => service.IsConnected).Returns(false);
        var service = new TwitchControlGrpcService(
            Mock.Of<ITwitchAPI>(),
            Mock.Of<ITwitchClient>(),
            TwitchTokenServiceStub.WithoutToken(),
            Mock.Of<ILeaderboardService>(),
            eventSub.Object,
            connection.Object,
            null,
            null, // TwitchBlackListService
            null, // AutoMessagesHandler
            null, // HelloVideoWorker
            null, // MiniGamesManager
            null, // PuntoSwitcherService
            null, // ITwitchAuthNotifier
            null, // ITwitchUserEnsureService
            null,
            null,
            Mock.Of<IBusinessActivityLogger>(),
            null, // IEmoteCatalogCache
            null, // PendingRedemptionRefunder
            NullLogger<TwitchControlGrpcService>.Instance
        );

        var response = await service.GetConnectionState(new Empty(), Mock.Of<ServerCallContext>());

        Assert.True(response.IsEventSubConnected);
        Assert.False(response.IsTwitchChatConnected);
    }

    [Fact]
    public async Task SendChatMessageRepliesToSourceMessage()
    {
        var client = new Mock<ITwitchClient>();
        client
            .Setup(item => item.SendReplyAsync("channel", "message-id", "ответ", false))
            .Returns(Task.CompletedTask);
        var service = CreateService(client.Object);

        var response = await service.SendChatMessage(
            new TwitchChatSendRequest
            {
                Channel = "channel",
                Message = "ответ",
                ReplyTo = "message-id",
            },
            Mock.Of<ServerCallContext>()
        );

        Assert.True(response.Success);
        client.Verify(
            item => item.SendReplyAsync("channel", "message-id", "ответ", false),
            Times.Once
        );
        client.Verify(
            item => item.SendMessageAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>()),
            Times.Never
        );
    }

    [Fact]
    public async Task GetEmoteCatalogFallsBackToDatabaseAndWarmsCache()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var factory = new TwitchTestDbContextFactory();
        await using (var db = await factory.CreateDbContextAsync(cancellationToken))
        {
            db.Emotes.Add(
                new ChatEmote
                {
                    Provider = "twitch",
                    Scope = "global",
                    EmoteId = "25",
                    Name = "Kappa",
                    ContentType = "image/png",
                    ImageBytes = [1, 2, 3],
                }
            );
            await db.SaveChangesAsync(cancellationToken);
        }
        var cache = new InMemoryEmoteCatalogCache();
        var service = CreateService(Mock.Of<ITwitchClient>(), factory, cache);

        var response = await service.GetEmoteCatalog(new Empty(), Mock.Of<ServerCallContext>());

        var entry = Assert.Single(response.Entries);
        Assert.Equal("twitch", entry.Provider);
        Assert.Equal("Kappa", entry.Name);
        Assert.NotNull(cache.Catalog);
        Assert.Equal("25", Assert.Single(cache.Catalog!).EmoteId);
    }

    [Fact]
    public async Task GetStoredUserByLoginReadsOnlyTwitchUsersTable()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var factory = new TwitchTestDbContextFactory();
        await using (var db = await factory.CreateDbContextAsync(cancellationToken))
        {
            db.TwitchUsers.Add(
                new TwitchUserEntity
                {
                    TwitchId = "9000000001",
                    UserLogin = "stored-test-user",
                    DisplayName = "Stored User",
                    ProfileImageUrl = "https://example.org/stored.png",
                    ChatColor = "#123456",
                    LastUpdated = DateTime.UtcNow,
                    CreatedAt = DateTime.UtcNow,
                }
            );
            await db.SaveChangesAsync(cancellationToken);
        }
        var api = new Mock<ITwitchAPI>(MockBehavior.Strict);
        var service = CreateService(Mock.Of<ITwitchClient>(), factory, api: api.Object);

        var response = await service.GetStoredUserByLogin(
            new GetUserByLoginRequest { Login = " @STORED-TEST-USER " },
            Mock.Of<ServerCallContext>()
        );

        Assert.Equal("9000000001", response.TwitchId);
        Assert.Equal("stored-test-user", response.UserLogin);
        Assert.Equal("Stored User", response.DisplayName);
        Assert.Equal("#123456", response.ChatColor);
        Assert.Equal("https://example.org/stored.png", response.ProfileImageUrl);
        api.VerifyNoOtherCalls();
        await using var check = await factory.CreateDbContextAsync(cancellationToken);
        Assert.Equal(
            1,
            await check.TwitchUsers.CountAsync(
                item => item.TwitchId == "9000000001",
                cancellationToken
            )
        );
    }

    [Fact]
    public async Task GetStoredUserByLoginReturnsNotFoundForMissingUser()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var factory = new TwitchTestDbContextFactory();
        var api = new Mock<ITwitchAPI>(MockBehavior.Strict);
        var service = CreateService(Mock.Of<ITwitchClient>(), factory, api: api.Object);

        var exception = await Assert.ThrowsAsync<RpcException>(() =>
            service.GetStoredUserByLogin(
                new GetUserByLoginRequest { Login = "absent-stored-user" },
                Mock.Of<ServerCallContext>()
            )
        );

        Assert.Equal(StatusCode.NotFound, exception.StatusCode);
        api.VerifyNoOtherCalls();
        await using var check = await factory.CreateDbContextAsync(cancellationToken);
        Assert.False(
            await check.TwitchUsers.AnyAsync(
                item => item.UserLogin == "absent-stored-user",
                cancellationToken
            )
        );
    }

    [Fact]
    public async Task GetStoredUserByLoginRejectsBlankLogin()
    {
        await using var factory = new TwitchTestDbContextFactory();
        var service = CreateService(Mock.Of<ITwitchClient>(), factory);

        var exception = await Assert.ThrowsAsync<RpcException>(() =>
            service.GetStoredUserByLogin(
                new GetUserByLoginRequest { Login = "  " },
                Mock.Of<ServerCallContext>()
            )
        );

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
    }

    private static TwitchControlGrpcService CreateService(
        ITwitchClient client,
        IDbContextFactory<TwitchDbContext>? twitchDbContextFactory = null,
        IEmoteCatalogCache? emoteCatalogCache = null,
        ITwitchAPI? api = null
    )
    {
        var eventSub = new Mock<EventSubService>(
            Mock.Of<ITwitchAPI>(),
            NullLogger<EventSubService>.Instance,
            TwitchTokenServiceStub.WithoutToken(),
            Mock.Of<IHostApplicationLifetime>(),
            OfflineEventSub.Create()
        );
        var connection = new Mock<ITwitchConnectionState>();

        return new TwitchControlGrpcService(
            api ?? Mock.Of<ITwitchAPI>(),
            client,
            TwitchTokenServiceStub.WithoutToken(),
            Mock.Of<ILeaderboardService>(),
            eventSub.Object,
            connection.Object,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null, // TwitchUserInfoService
            twitchDbContextFactory,
            Mock.Of<IBusinessActivityLogger>(),
            emoteCatalogCache,
            null, // PendingRedemptionRefunder
            NullLogger<TwitchControlGrpcService>.Instance
        );
    }
}
