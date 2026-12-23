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

    private static TwitchControlGrpcService CreateService(
        ITwitchClient client,
        IDbContextFactory<TwitchDbContext>? twitchDbContextFactory = null,
        IEmoteCatalogCache? emoteCatalogCache = null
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
            Mock.Of<ITwitchAPI>(),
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
