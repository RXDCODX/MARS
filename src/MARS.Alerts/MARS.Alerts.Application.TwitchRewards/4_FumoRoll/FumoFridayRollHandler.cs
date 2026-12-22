using System.Drawing;
using System.Text.Json;
using Grpc.Core;
using MARS.Alerts.Application.TwitchRewards.Handlers;
using MARS.Alerts.Application.TwitchRewards.Policies;
using MARS.Alerts.Application.TwitchRewards.Routing;
using MARS.Alerts.Application.TwitchRewards.Services;
using MARS.Alerts.Application.TwitchRewards.Services.Validation;
using MARS.Alerts.Models.Overlay;
using MARS.Alerts.Presentation.Overlay.Hubs;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Shared.Contracts;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Contracts.Clients;
using MARS.Shared.Contracts.Messaging;
using MARS.Twitch.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MARS.Alerts.Application.TwitchRewards._4_FumoRoll;

/// <summary>
/// Обработчик reward-события <c>RewardFumoRoll</c>.
/// </summary>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class FumoFridayRollHandler(
    ILogger<FumoFridayRollHandler> logger,
    IMarsGrpcClient grpcClient,
    RickRollerService rickRollerService,
    IHubContext<AlertsHub, IAlertsHub> hubContext,
    ITwitchEventValidationService validator,
    IHostApplicationLifetime lifetime,
    IRewardEventManager rewardEventManager
) : RewardHandlerBase
{
    public override int RewardCost { get; } = 4;
    public override string AlertDisplayName { get; set; } = "🧸 Fumo Roulette";
    public override string AlertDescription { get; set; } = "Крути рулетку Fumo по пятницам! ♪";
    public override Color Color { get; set; } = Color.FromArgb(255, 182, 193);
    public override int Cost { get; init; } = 4;

    public override IRewardActivationPolicy Activation => new DayOfWeekPolicy(DayOfWeek.Friday);

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        SubscribeOnStart(
            lifetime,
            rewardEventManager,
            onRedeem: ValidatedRedeem(validator, OnRewardRedeemedAsync, Cost, Activation)
        );
        return Task.CompletedTask;
    }

    public override Type? CommandPayloadType => typeof(FumoRollAlertCommandPayload);

    public override async Task<string> InvokeFromCommandAsync(
        AlertCommandPayload payload,
        CancellationToken cancellationToken = default
    )
    {
        if (payload is not FumoRollAlertCommandPayload rollPayload)
        {
            return "Неверный тип параметров для fumo roll.";
        }

        var twitchId = (rollPayload.TwitchId ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(twitchId))
        {
            var ensured = await grpcClient.Twitch.EnsureUserByLoginAsync(
                rollPayload.Login,
                cancellationToken
            );
            twitchId = ensured?.TwitchId ?? string.Empty;
        }

        if (string.IsNullOrWhiteSpace(twitchId))
        {
            return "Не удалось определить Twitch ID пользователя.";
        }

        var login = string.IsNullOrWhiteSpace(rollPayload.Login)
            ? twitchId
            : rollPayload.Login.Trim().TrimStart('@');

        var restUser = await grpcClient.Twitch.GetFullUserByIdAsync(twitchId, cancellationToken);
        var user = new TwitchUserDto
        {
            TwitchId = twitchId,
            UserLogin = restUser?.UserLogin ?? login,
            DisplayName = restUser?.DisplayName ?? login,
            ProfileImageUrl = restUser?.ProfileImageUrl,
            ChatColor = rollPayload.Color ?? restUser?.ChatColor,
            IsModerator = restUser?.IsModerator ?? false,
            IsVip = restUser?.IsVip ?? false,
        };

        MARS.WaifuGacha.Models.FumoRollResultDto? result = null;
        try
        {
            result = await grpcClient.WaifuGacha.RollFumoManualAsync(twitchId, cancellationToken);
        }
        catch (RpcException ex)
        {
            logger.LogWarning(ex, "FumoRoll manual: RPC failed for {TwitchId}", twitchId);
            return "Не удалось выполнить fumo roll.";
        }

        if (result?.Fumo is null)
        {
            logger.LogWarning("FumoRoll manual: no fumo for {TwitchId}", twitchId);
            return "Не удалось выполнить fumo roll.";
        }

        await hubContext.Clients.All.FumoRoll(
            new FumoRollEvent
            {
                Fumo = result.Fumo,
                User = user,
                CollectedCount = result.CollectedCount,
                TotalCount = result.TotalCount,
            }
        );

        return "Fumo roll выполнен.";
    }

    protected override async Task OnRewardRedeemedAsync(
        RewardRedeemedEvent rewardEvent,
        CancellationToken ct
    )
    {
        var user = rewardEvent.User;
        if (user is null)
        {
            return;
        }

        await rickRollerService.TryRickRollAsync(
            user,
            async () =>
            {
                MARS.WaifuGacha.Models.FumoRollResultDto? result = null;
                try
                {
                    result = await grpcClient.WaifuGacha.RollFumoFullAsync(user.TwitchId, ct);
                }
                catch (RpcException ex)
                {
                    logger.LogWarning(
                        ex,
                        "FumoRoll: RPC failed for {UserName}",
                        rewardEvent.UserName
                    );
                    return;
                }
                if (result?.Fumo is null)
                {
                    if (result is { IsCooldown: true, RemainingSeconds: > 0 })
                    {
                        var minutes = Math.Max(1, (result.RemainingSeconds + 59) / 60);
                        await grpcClient.Twitch.SendChatMessageAsync(
                            new MARS.Shared.Contracts.Twitch.Control.TwitchChatSendRequest
                            {
                                Message =
                                    $"@{rewardEvent.UserName}, кулдаун на FumoRoll! Подожди ещё {minutes} мин.",
                            },
                            ct
                        );
                    }

                    logger.LogWarning(
                        "FumoRoll: no fumo returned for {UserName}",
                        rewardEvent.UserName
                    );
                    return;
                }

                await hubContext.Clients.All.FumoRoll(
                    new FumoRollEvent
                    {
                        Fumo = result.Fumo is null
                            ? null
                            : new MARS.WaifuGacha.Models.FumoDto
                            {
                                MfcId = result.Fumo.MfcId,
                                Name = result.Fumo.Name,
                                Character = result.Fumo.Character,
                                CharacterTranslit = result.Fumo.CharacterTranslit,
                                Origin = result.Fumo.Origin,
                                ThumbnailUrl = result.Fumo.ThumbnailUrl,
                                Rating = result.Fumo.Rating,
                                RatingCount = result.Fumo.RatingCount,
                                WhenAdded = result.Fumo.WhenAdded,
                                LastOrder = result.Fumo.LastOrder,
                                OrderCount = result.Fumo.OrderCount,
                            },
                        User = user,
                        CollectedCount = result.CollectedCount,
                        TotalCount = result.TotalCount,
                    }
                );
            }
        );

        logger.LogInformation("FumoRoll activated by {UserName}", rewardEvent.UserName);
    }
}
