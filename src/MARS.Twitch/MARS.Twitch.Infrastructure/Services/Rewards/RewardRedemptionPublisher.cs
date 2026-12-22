using System;
using System.Threading;
using System.Threading.Tasks;
using Grpc.Core;
using MARS.MediaStorage.Models;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Contracts.Models;
using MARS.Shared.Kernel.Observability;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Data;
using MARS.Twitch.Infrastructure.Extensions;
using MARS.Twitch.Infrastructure.Services.Validation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SevenTV.Types.Rest;
using TwitchLib.EventSub.Core.EventArgs.Channel;
using TwitchLib.EventSub.Websockets;
using Wolverine;
using SharedTwitchUser = MARS.Twitch.Models.TwitchUserDto;

namespace MARS.Twitch.Infrastructure.Services.Rewards;

/// <summary>
/// Единственный издатель reward-событий RabbitMQ.
/// </summary>
/// <remarks>
/// В ветке микросервисов издатель был потерян: <c>TwitchMessagesPublisher</c>
/// публиковал только <c>twitch.message.received/deleted</c>, а
/// <c>twitch.reward.redeemed</c> и <c>twitch.reward.&lt;name&gt;</c> не
/// порождались нигде. Из-за этого ~33 обработчика наград в MARS.Alerts
/// (<c>RewardAlertConsumer</c>) и <c>TwitchMediaAlerts</c> получали пустой поток —
/// это блокер №4 из аудита PR.
/// <para>
/// Событие публикуется только из настоящего EventSub
/// <c>channel.channel_points_custom_reward_redemption.add</c> с непустым
/// <c>Reward.Id</c>. Прежний путь через <c>ClientKeyTriggerAlert</c>, который
/// запускал тот же алерт от обычного сообщения в чате (блокер №7), удалён
/// вместе с издателем и не восстанавливался.
/// </para>
/// </remarks>
public class RewardRedemptionPublisher(
    EventSubWebsocketClient eventSub,
    ITwitchEventValidationService validator,
    IServiceScopeFactory scopeFactory,
    ITwitchUserEnsureService userEnsureService,
    IMarsGrpcClient grpcClient,
    IDbContextFactory<TwitchDbContext> dbContextFactory,
    IHostApplicationLifetime lifetime,
    IBusinessActivityLogger businessActivity,
    ILogger<RewardRedemptionPublisher> logger
) : IHostedService
{
    private readonly CancellationToken _stoppingToken = lifetime.ApplicationStopping;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        lifetime.ApplicationStarted.Register(() =>
            eventSub.ChannelPointsCustomRewardRedemptionAdd += OnRedemptionAdd
        );

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        eventSub.ChannelPointsCustomRewardRedemptionAdd -= OnRedemptionAdd;

        return Task.CompletedTask;
    }

    private async Task OnRedemptionAdd(object? sender, ChannelPointsCustomRewardRedemptionArgs args)
    {
        try
        {
            var twitchEvent = args.Payload?.Event;

            if (twitchEvent?.Reward is null || string.IsNullOrWhiteSpace(twitchEvent.Reward.Id))
            {
                logger.LogWarning(
                    "Redemption without Reward.Id ignored (user {UserName})",
                    twitchEvent?.UserName
                );
                businessActivity.Log(
                    new BusinessActivity
                    {
                        Category = "twitch-reward",
                        Action = "reward-rejected",
                        Outcome = BusinessActivityOutcome.Rejected,
                        ActorType = "user",
                        ActorId = twitchEvent?.UserId,
                        ActorDisplayName = twitchEvent?.UserName,
                        Platform = "Twitch",
                        SubjectType = "reward",
                        Summary = "отклонил погашение награды без идентификатора",
                    }
                );
                return;
            }

            var redemptionValidator = validator
                .ForRedemption(args)
                .RequireBroadcasterUserId()
                .RequireBroadcasterUserLogin();

            var rewardRecord = await FindRewardRecordAsync(
                twitchEvent.Reward.Id,
                twitchEvent.Reward.Title,
                twitchEvent.Reward.Cost,
                _stoppingToken
            );

            if (rewardRecord?.RewardCode == "RandomSoundHandler")
            {
                redemptionValidator.RequireCost(10).RequireFollower();
            }

            var validation = await redemptionValidator.ValidateWithResponseAsync(
                twitchEvent.UserName
            );

            if (validation.IsInvalid)
            {
                businessActivity.Log(
                    new BusinessActivity
                    {
                        Category = "twitch-reward",
                        Action = "reward-rejected",
                        Outcome = BusinessActivityOutcome.Rejected,
                        ActorType = "user",
                        ActorId = twitchEvent.UserId,
                        ActorDisplayName = twitchEvent.UserName,
                        Platform = "Twitch",
                        SubjectType = "reward",
                        SubjectId = twitchEvent.Reward.Id,
                        Summary = "отклонил погашение награды после проверки",
                    }
                );
                return;
            }

            var rewardEvent = await BuildRewardEventAsync(args, _stoppingToken);

            await using var scope = scopeFactory.CreateAsyncScope();
            var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
            await bus.PublishAsync(rewardEvent);

            logger.LogInformation(
                "Reward redeemed published: reward={RewardTitle}, user={UserName}, media={HasMedia}",
                twitchEvent.Reward.Title,
                twitchEvent.UserName,
                rewardEvent.Media is not null
            );

            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "twitch-reward",
                    Action = "reward-redeemed",
                    Outcome = BusinessActivityOutcome.Succeeded,
                    ActorType = "user",
                    ActorId = twitchEvent.UserId,
                    ActorDisplayName = twitchEvent.UserName,
                    Platform = "Twitch",
                    SubjectType = "reward",
                    SubjectId = twitchEvent.Reward.Id,
                    Summary = $"погасил награду \"{twitchEvent.Reward.Title}\"",
                    Metadata = new Dictionary<string, string?>
                    {
                        ["rewardCode"] = rewardEvent.RewardCode,
                        ["cost"] = twitchEvent.Reward.Cost.ToString(),
                        ["hasMedia"] = (rewardEvent.Media is not null).ToString(),
                    },
                }
            );
        }
        catch (OperationCanceledException) when (_stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation("Reward redemption publishing cancelled during shutdown");
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Failed to publish reward redemption event");
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "twitch-reward",
                    Action = "reward-redeemed",
                    Outcome = BusinessActivityOutcome.Failed,
                    ActorType = "service",
                    ActorDisplayName = "MARS.Twitch",
                    Platform = "Twitch",
                    SubjectType = "reward",
                    Summary = "не удалось опубликовать погашение награды",
                    Level = BusinessActivityLevel.Error,
                },
                exception
            );
        }
    }

    private async Task<RewardRedeemedEvent> BuildRewardEventAsync(
        ChannelPointsCustomRewardRedemptionArgs args,
        CancellationToken cancellationToken
    )
    {
        var twitchEvent = args.Payload!.Event;

        var record = await FindRewardRecordAsync(
            twitchEvent.Reward.Id,
            twitchEvent.Reward.Title,
            twitchEvent.Reward.Cost,
            cancellationToken
        );

        MediaInfo? media = null;

        if (record?.MediaInfoId is { } mediaInfoId && mediaInfoId != Guid.Empty)
        {
            try
            {
                media = await grpcClient.MediaStorage.GetMediaInfoAsync(
                    mediaInfoId,
                    cancellationToken
                );
            }
            catch (RpcException ex)
            {
                logger.LogDebug(ex, "Failed to get media info for reward redemption");
                media = null;
            }
        }

        MARS.Twitch.Domain.Entities.TwitchUserEntity? user = null;

        try
        {
            user = await userEnsureService.EnsureUserExistsAsync(args, cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "Не удалось получить данные пользователя {UserId} для reward-события",
                twitchEvent.UserId
            );
        }

        var result = new RewardRedeemedEvent
        {
            RewardId = twitchEvent.Reward.Id,
            RewardCode = record?.RewardCode ?? string.Empty,
            RewardTitle = twitchEvent.Reward.Title,
            Cost = twitchEvent.Reward.Cost,
            UserId = twitchEvent.UserId,
            UserName = twitchEvent.UserName,
            BroadcasterUserId = twitchEvent.BroadcasterUserId ?? string.Empty,
            IsFollower = await IsFollowerAsync(twitchEvent.UserId, _stoppingToken),
            UserInput = twitchEvent.UserInput,
            RedeemedAt = DateTime.UtcNow,
            MessageId = twitchEvent.Id,
            User = ToSharedUser(user, args),
            Media = media,
        };

        return result;
    }

    /// <summary>
    /// Сущность <c>MARS.Twitch.Domain.Entities.TwitchUserEntity</c> и контрактный
    /// <see cref="SevenTV.Types.Rest.TwitchUser"/> в MARS.Shared — разные типы, поэтому конвертируем явно.
    /// </summary>
    private static SharedTwitchUser? ToSharedUser(
        MARS.Twitch.Domain.Entities.TwitchUserEntity? entity,
        ChannelPointsCustomRewardRedemptionArgs args
    )
    {
        SharedTwitchUser? result = null;

        if (entity is not null)
        {
            result = new SharedTwitchUser
            {
                TwitchId = entity.TwitchId,
                UserLogin = entity.UserLogin,
                DisplayName = entity.DisplayName,
                ProfileImageUrl = entity.ProfileImageUrl,
                ChatColor = entity.ChatColor,
                IsModerator = entity.IsModerator,
                IsVip = entity.IsVip,
            };
        }
        else if (!string.IsNullOrWhiteSpace(args.Payload?.Event?.UserId))
        {
            result = new SharedTwitchUser
            {
                TwitchId = args.Payload.Event.UserId,
                UserLogin = args.Payload.Event.UserName,
                DisplayName = args.Payload.Event.UserName,
            };
        }

        return result;
    }

    private async Task<bool> IsFollowerAsync(string userId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return false;
        }

        try
        {
            await using var dbContext = await dbContextFactory.CreateDbContextAsync(
                cancellationToken
            );
            return await dbContext
                .FollowersEntitys.AsNoTracking()
                .AnyAsync(f => f.UserId == userId, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to check follower status for user {UserId}", userId);
            return false;
        }
    }

    private async Task<ChannelRewardRecord?> FindRewardRecordAsync(
        string twitchRewardId,
        string rewardTitle,
        int cost,
        CancellationToken cancellationToken
    )
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var byTwitchId = await dbContext
            .ChannelRewards.AsNoTracking()
            .FirstOrDefaultAsync(
                record => record.TwitchRewardId == twitchRewardId,
                cancellationToken
            );

        if (byTwitchId is not null)
        {
            return byTwitchId;
        }

        var byTitle = await dbContext
            .ChannelRewards.AsNoTracking()
            .FirstOrDefaultAsync(
                record => record.Title == rewardTitle && !record.IsDeleted,
                cancellationToken
            );

        if (byTitle is not null)
        {
            return byTitle;
        }

        var normalizedEmoji =
            MARS.Shared.Contracts.Rewards.RewardEmojiExtractor.ExtractNormalizedLeadingEmoji(
                rewardTitle
            );
        if (string.IsNullOrWhiteSpace(normalizedEmoji))
        {
            return null;
        }

        return await dbContext
            .ChannelRewards.AsNoTracking()
            .FirstOrDefaultAsync(
                record =>
                    !record.IsDeleted
                    && record.Cost == cost
                    && record.NormalizedEmoji == normalizedEmoji,
                cancellationToken
            );
    }
}
