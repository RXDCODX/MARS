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

namespace MARS.Alerts.Application.TwitchRewards._4_FrogRoll;

/// <summary>
/// Обработчик reward-события <c>RewardFrogRoll</c>.
/// </summary>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class FrogRollHandler(
    ILogger<FrogRollHandler> logger,
    IMarsGrpcClient grpcClient,
    RickRollerService rickRollerService,
    IHubContext<AlertsHub, IAlertsHub> hubContext,
    ITwitchEventValidationService validator,
    IHostApplicationLifetime lifetime,
    IRewardEventManager rewardEventManager
) : RewardHandlerBase
{
    public override int RewardCost { get; } = 4;
    public override string AlertDisplayName { get; set; } = "🐸 Frog Roulette";
    public override string AlertDescription { get; set; } = "Крути рулетку лягушек! ♪";
    public override Color Color { get; set; } = Color.FromArgb(76, 175, 80);
    public override int Cost { get; init; } = 4;

    public override IRewardActivationPolicy Activation => new DayOfWeekPolicy(DayOfWeek.Wednesday);

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        SubscribeOnStart(
            lifetime,
            rewardEventManager,
            onRedeem: ValidatedRedeem(validator, OnRewardRedeemedAsync, Cost, Activation)
        );
        return Task.CompletedTask;
    }

    public override Type? CommandPayloadType => typeof(FrogRollAlertCommandPayload);

    public override async Task<string> InvokeFromCommandAsync(
        AlertCommandPayload payload,
        CancellationToken cancellationToken = default
    )
    {
        if (payload is not FrogRollAlertCommandPayload rollPayload)
        {
            return "Неверный тип параметров для frog roll.";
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

        MARS.WaifuGacha.Models.FrogRollResultDto? result = null;
        try
        {
            result = await grpcClient.WaifuGacha.RollFrogManualAsync(twitchId, cancellationToken);
        }
        catch (RpcException ex)
        {
            logger.LogWarning(ex, "FrogRoll manual: RPC failed for {TwitchId}", twitchId);
            return "Не удалось выполнить frog roll.";
        }

        if (result?.Frog is null)
        {
            logger.LogWarning("FrogRoll manual: no frog for {TwitchId}", twitchId);
            return "Не удалось выполнить frog roll.";
        }

        await hubContext.Clients.All.FrogRoll(
            new FrogRollEvent { Frog = result.Frog, User = user }
        );
        return "Frog roll выполнен.";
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

        await rickRollerService
            .TryRickRollAsync(
                user,
                async () =>
                {
                    MARS.WaifuGacha.Models.FrogRollResultDto? result = null;
                    try
                    {
                        result = await grpcClient
                            .WaifuGacha.RollFrogFullAsync(user.TwitchId, ct)
                            .ConfigureAwait(false);
                    }
                    catch (RpcException ex)
                    {
                        logger.LogWarning(
                            ex,
                            "FrogRoll: RPC failed for {UserName}",
                            rewardEvent.UserName
                        );
                        return;
                    }

                    if (result?.Frog is null)
                    {
                        if (result is { IsCooldown: true, RemainingSeconds: > 0 })
                        {
                            var minutes = Math.Max(1, (result.RemainingSeconds + 59) / 60);
                            await grpcClient
                                .Twitch.SendChatMessageAsync(
                                    new MARS.Shared.Contracts.Twitch.Control.TwitchChatSendRequest
                                    {
                                        Message =
                                            $"@{rewardEvent.UserName}, кулдаун на FrogRoll! Подожди ещё {minutes} мин.",
                                    },
                                    ct
                                )
                                .ConfigureAwait(false);
                        }

                        logger.LogWarning(
                            "FrogRoll: no frog returned for {UserName}",
                            rewardEvent.UserName
                        );
                        return;
                    }

                    await hubContext
                        .Clients.All.FrogRoll(
                            new FrogRollEvent
                            {
                                Frog = result.Frog is null
                                    ? null
                                    : new MARS.WaifuGacha.Models.FrogDto
                                    {
                                        Pid = result.Frog.Pid,
                                        CommonName = result.Frog.CommonName,
                                        ScientificName = result.Frog.ScientificName,
                                        Family = result.Frog.Family,
                                        RussianName = result.Frog.RussianName,
                                        ThumbnailUrl = result.Frog.ThumbnailUrl,
                                        Size = result.Frog.Size,
                                        Status = result.Frog.Status,
                                        Category = result.Frog.Category,
                                        Habits = result.Frog.Habits,
                                        WhenAdded = result.Frog.WhenAdded,
                                        LastOrder = result.Frog.LastOrder,
                                        OrderCount = result.Frog.OrderCount,
                                    },
                                User = user,
                            }
                        )
                        .ConfigureAwait(false);
                }
            )
            .ConfigureAwait(false);

        logger.LogInformation("FrogRoll activated by {UserName}", rewardEvent.UserName);
    }
}
