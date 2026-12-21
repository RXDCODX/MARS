using System.Reflection;
using MARS.Shared.Constants.Twitch;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Extensions;
using MARS.Twitch.Infrastructure.Services;
using MARS.Twitch.Infrastructure.Services.TwitchFollowers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TwitchLib.Api.Interfaces;
using TwitchLib.EventSub.Core.EventArgs.Channel;
using TwitchLib.EventSub.Core.Models;
using TwitchLib.EventSub.Core.SubscriptionTypes.Channel;

namespace MARS.Twitch.Tests.Services;

/// <summary>
/// События EventSub добавляют новых зрителей в кеш.
///
/// Фоловеры, VIP и модераторы приходят тремя разными событиями, и каждый должен
/// попасть в кеш: иначе человек, которого только что назначили модератором,
/// остался бы без прав в чате до конца стрима.
/// <summary>
/// События EventSub добавляют новых зрителей в кеш.
///
/// Фоловеры, VIP и модераторы приходят тремя разными событиями, и каждый должен
/// попасть в кеш: иначе человек, которого только что назначили модератором,
/// остался бы без прав в чате до конца стрима.
/// </summary>
public class RxdcodxEventHandlersTests
{
    private readonly TwitchTestDbContextFactory _factory = new();
    private readonly StartedLifetime _lifetime = new();

    /// <summary>
    /// Новый фоловер попадает в кеш сразу после события: иначе до обновления по
    /// таймеру человек считался бы чужим.
    /// </summary>
    [Fact]
    public async Task FollowEventAddsFollower()
    {
        var service = Create();

        await HandleAsync(
            service,
            "WsClientOnChannelFollow",
            new ChannelFollowArgs
            {
                Payload = new EventSubNotificationPayload<ChannelFollow>
                {
                    Event = new ChannelFollow
                    {
                        BroadcasterUserId = TwitchConstants.ChannelId,
                        UserId = "123456789",
                        UserName = "зритель",
                    },
                },
            }
        );

        Assert.Contains(
            (await service.GetAllFollowersInfo(useCash: true))!,
            follower => follower.UserId == "123456789"
        );
    }

    /// <summary>
    /// Событие чужого канала игнорируется: иначе кеш наполнялся бы фолловерами
    /// других стримов.
    /// </summary>
    [Fact]
    public async Task FollowEventOfForeignChannelIsIgnored()
    {
        await using (
            var cleanup = await _factory.CreateDbContextAsync(TestContext.Current.CancellationToken)
        )
        {
            await cleanup.Database.ExecuteSqlRawAsync(
                @"TRUNCATE twitch.""FollowersEntitys"", twitch.""TwitchUsers"" CASCADE;",
                TestContext.Current.CancellationToken
            );
            await cleanup.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var service = Create();

        await HandleAsync(
            service,
            "WsClientOnChannelFollow",
            new ChannelFollowArgs
            {
                Payload = new EventSubNotificationPayload<ChannelFollow>
                {
                    Event = new ChannelFollow
                    {
                        BroadcasterUserId = "other-channel",
                        UserId = "987654321",
                        UserName = "чужой",
                    },
                },
            }
        );

        // Кеш пуст — сервис возвращает null, а не пустой список: это разные состояния.
        Assert.True((await service.GetAllFollowersInfo(useCash: true)) is null);
    }

    /// <summary>
    /// Назначенный модератор попадает в кеш: без этого он не смог бы удалять
    /// сообщения в чате.
    /// </summary>
    [Fact]
    public async Task ModeratorEventAddsModerator()
    {
        var service = Create();

        await HandleAsync(
            service,
            "WsClientOnChannelModeratorAdd",
            new ChannelModeratorArgs
            {
                Payload = new EventSubNotificationPayload<ChannelModerator>
                {
                    Event = new ChannelModerator
                    {
                        BroadcasterUserId = TwitchConstants.ChannelId,
                        UserId = "555000111",
                        UserName = "модератор",
                    },
                },
            }
        );

        Assert.Contains(
            (await service.GetAllFollowersInfo(useCash: true))!,
            follower => follower.UserId == "555000111"
        );
    }

    /// <summary>
    /// Новый VIP попадает в кеш вместе с остальными зрителями: иначе ему не
    /// досталось бы эмоут в чате.
    /// </summary>
    [Fact]
    public async Task VipEventAddsVip()
    {
        var service = Create();

        await HandleAsync(
            service,
            "WsClientOnChannelVipAdd",
            new ChannelVipArgs
            {
                Payload = new EventSubNotificationPayload<ChannelVip>
                {
                    Event = new ChannelVip
                    {
                        BroadcasterUserId = TwitchConstants.ChannelId,
                        UserId = "777000222",
                        UserName = "vip",
                    },
                },
            }
        );

        Assert.Contains(
            (await service.GetAllFollowersInfo(useCash: true))!,
            follower => follower.UserId == "777000222"
        );
    }

    private RxdcodxViewersService Create() =>
        new(
            Mock.Of<ITwitchAPI>(),
            TwitchTokenServiceStub.Create(_factory),
            OfflineEventSub.Create(),
            _lifetime,
            NullLogger<RxdcodxViewersService>.Instance,
            new FollowerDbService(
                _factory,
                new FakeUserEnsureService(_factory),
                NullLogger<FollowerDbService>.Instance
            )
        );

    private static async Task HandleAsync(RxdcodxViewersService service, string name, object args)
    {
        var method = typeof(RxdcodxViewersService).GetMethod(
            name,
            BindingFlags.Instance | BindingFlags.NonPublic
        )!;

        await (Task)method.Invoke(service, [null, args])!;
    }

    /// <summary>
    /// Старт приложения происходит по отмене токена: так регистрируются и
    /// подписки <see cref="IHostApplicationLifetime"/>.
    /// </summary>
    private sealed class StartedLifetime : IHostApplicationLifetime
    {
        private readonly CancellationTokenSource _started = new();
        private readonly CancellationTokenSource _stopping = new();

        public CancellationToken ApplicationStarted => _started.Token;

        public CancellationToken ApplicationStopping => _stopping.Token;

        public CancellationToken ApplicationStopped => _stopping.Token;

        public Task StartAsync() => _started.CancelAsync();

        public void StopApplication() => _stopping.Cancel();
    }
}
