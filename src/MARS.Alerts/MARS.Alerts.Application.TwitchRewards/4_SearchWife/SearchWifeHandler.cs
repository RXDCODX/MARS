using System.Drawing;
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
using MARS.WaifuGacha.Domain.Entities;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MARS.Alerts.Application.TwitchRewards._4_SearchWife;

/// <summary>
/// Обработчик reward-события <c>RewardSearchWife</c>.
/// </summary>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class SearchWifeHandler(
    ILogger<SearchWifeHandler> logger,
    ITwitchEventValidationService validator,
    IHubContext<AlertsHub, IAlertsHub> hubContext,
    IMarsGrpcClient grpcClient,
    IHostApplicationLifetime lifetime,
    RickRollerService rickRollerService,
    IRewardEventManager rewardEventManager
) : RewardHandlerBase
{
    public override int RewardCost { get; } = 4;
    public override string AlertDisplayName { get; set; } = "🔍 Поиск супруга";
    public override string AlertDescription { get; set; } = "⠀";
    public override Color Color { get; set; } = Color.FromArgb(24, 0, 255);
    public override int Cost { get; init; } = 4;

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        SubscribeOnStart(
            lifetime,
            rewardEventManager,
            onRedeem: ValidatedRedeem(
                validator,
                OnRewardRedeemedAsync,
                Cost,
                Activation,
                requireFollower: true
            )
        );
        return Task.CompletedTask;
    }

    public override IRewardActivationPolicy Activation =>
        new NotDaysPolicy([DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday]);

    public override Type? CommandPayloadType => typeof(WaifuRollAlertCommandPayload);

    public override async Task<string> InvokeFromCommandAsync(
        AlertCommandPayload payload,
        CancellationToken cancellationToken = default
    )
    {
        if (payload is not WaifuRollAlertCommandPayload waifuPayload)
        {
            return "Неверный тип параметров для поиска супруга.";
        }

        var twitchId = (waifuPayload.TwitchId ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(twitchId))
        {
            return "Не удалось определить Twitch ID пользователя.";
        }

        var hostName = string.IsNullOrWhiteSpace(waifuPayload.HostName)
            ? twitchId
            : waifuPayload.HostName.Trim();

        MARS.WaifuGacha.Models.WaifuRollResultDto? result = null;
        try
        {
            result = await grpcClient.WaifuGacha.RollWaifuManualFullAsync(
                twitchId,
                hostName,
                cancellationToken
            );
        }
        catch (RpcException ex)
        {
            logger.LogWarning(ex, "SearchWife manual: RPC failed for {TwitchId}", twitchId);
            return "Не удалось выполнить поиск супруга.";
        }

        if (result?.Waifu is null)
        {
            if (result is { IsCooldown: true, RemainingSeconds: > 0 })
            {
                var minutes = Math.Max(1, (result.RemainingSeconds + 59) / 60);
                await grpcClient.Twitch.SendChatMessageAsync(
                    new MARS.Shared.Contracts.Twitch.Control.TwitchChatSendRequest
                    {
                        Message =
                            $"@{waifuPayload.HostName}, кулдаун поиска супруга! Подожди ещё {minutes} мин.",
                    },
                    cancellationToken
                );
            }

            logger.LogWarning("SearchWife manual: no waifu for {TwitchId}", twitchId);
            return "Не удалось выполнить поиск супруга.";
        }

        var restUser = await grpcClient.Twitch.GetFullUserByIdAsync(twitchId, cancellationToken);
        var user = new TwitchUserDto
        {
            TwitchId = twitchId,
            UserLogin = restUser?.UserLogin ?? hostName,
            DisplayName = restUser?.DisplayName ?? hostName,
            ProfileImageUrl = restUser?.ProfileImageUrl,
            ChatColor = string.IsNullOrWhiteSpace(waifuPayload.Color)
                ? restUser?.ChatColor
                : waifuPayload.Color,
            IsModerator = restUser?.IsModerator ?? false,
            IsVip = restUser?.IsVip ?? false,
        };

        await hubContext.Clients.All.WaifuRoll(ToWaifuRollEvent(result, user));
        return "Поиск супруга выполнен.";
    }

    private static WaifuRollEvent ToWaifuRollEvent(
        MARS.WaifuGacha.Models.WaifuRollResultDto result,
        TwitchUserDto user
    )
    {
        return new WaifuRollEvent
        {
            Waifu = new MARS.WaifuGacha.Models.WaifuDto
            {
                ShikiId = result.Waifu!.ShikiId,
                Name = result.Waifu.Name,
                ImageUrl = result.Waifu.ImageUrl,
                Anime = result.Waifu.Anime ?? string.Empty,
                Manga = result.Waifu.Manga ?? string.Empty,
            },
            Husband = result.Husband is null
                ? null
                : new MARS.WaifuGacha.Models.HusbandDto
                {
                    TwitchId = result.Husband.TwitchId,
                    WhenOrdered = result.Husband.WhenOrdered,
                    WaifuBrideId = result.Husband.WaifuBrideId,
                    IsPrivated = result.Husband.IsPrivated,
                    OrderCount = result.Husband.OrderCount,
                    WaifuRollId = result.Husband.WaifuRollId,
                    WhenPrivated = result.Husband.WhenPrivated,
                    LastWeddingCongratulatedMonths = result.Husband.LastWeddingCongratulatedMonths,
                    IsAutoHelloEnabled = result.Husband.IsAutoHelloEnabled,
                    TwitchUser = user,
                },
        };
    }

    protected override async Task OnRewardRedeemedAsync(
        RewardRedeemedEvent rewardEvent,
        CancellationToken ct
    )
    {
        var user = rewardEvent.User!;

        await rickRollerService.TryRickRollAsync(
            user,
            async () =>
            {
                MARS.WaifuGacha.Models.WaifuRollResultDto? result = null;
                try
                {
                    result = await grpcClient.WaifuGacha.RollWaifuFullAsync(
                        user.DisplayName,
                        user.TwitchId,
                        ct
                    );
                }
                catch (RpcException ex)
                {
                    logger.LogWarning(
                        ex,
                        "SearchWife: RPC failed for {UserName}",
                        rewardEvent.UserName
                    );
                    return;
                }
                if (result?.Waifu is null)
                {
                    if (result is { IsCooldown: true, RemainingSeconds: > 0 })
                    {
                        var minutes = Math.Max(1, (result.RemainingSeconds + 59) / 60);
                        await grpcClient.Twitch.SendChatMessageAsync(
                            new MARS.Shared.Contracts.Twitch.Control.TwitchChatSendRequest
                            {
                                Message =
                                    $"@{rewardEvent.UserName}, кулдаун поиска супруга! Подожди ещё {minutes} мин.",
                            },
                            ct
                        );
                    }

                    logger.LogWarning("SearchWife: no waifu for {UserName}", rewardEvent.UserName);
                    return;
                }

                var waifuRoll = ToWaifuRollEvent(result, user);

                await hubContext.Clients.All.WaifuRoll(waifuRoll);
            }
        );

        logger.LogInformation("SearchWife activated by {UserName}", rewardEvent.UserName);
    }
}
