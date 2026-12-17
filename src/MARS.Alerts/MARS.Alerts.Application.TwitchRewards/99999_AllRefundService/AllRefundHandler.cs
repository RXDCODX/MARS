using System.Drawing;
using System.Text.Json;
using MARS.Alerts.Application.TwitchRewards.Handlers;
using MARS.Alerts.Application.TwitchRewards.Routing;
using MARS.Alerts.Application.TwitchRewards.Services;
using MARS.Alerts.Application.TwitchRewards.Services.Validation;
using MARS.Alerts.Models.Overlay;
using MARS.Alerts.Presentation.Overlay.Hubs;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Shared.Contracts;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Kernel.Observability;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MARS.Alerts.Application.TwitchRewards._99999_AllRefundService;

/// <summary>
/// Обработчик reward-события <c>RewardAllRefund</c>.
/// </summary>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class AllRefundHandler(
    ILogger<AllRefundHandler> logger,
    RickRollerService rickRollerService,
    IHubContext<AlertsHub, IAlertsHub> hubContext,
    IMarsGrpcClient grpcClient,
    AllRefundState state,
    ITwitchEventValidationService validator,
    IHostApplicationLifetime lifetime,
    IRewardEventManager rewardEventManager,
    IBusinessActivityLogger businessActivity
) : RewardHandlerBase
{
    public override int RewardCost { get; } = 99999;
    public override string AlertDisplayName { get; set; } = "💣 Алармагеддон 💣";
    public override string AlertDescription { get; set; } =
        "После активации все использованные награды возвращают баллы";
    public override Color Color { get; set; } = Color.FromArgb(128, 0, 0);
    public override int Cost { get; init; } = 99999;

    private static readonly TimeSpan ActivationDelay = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan ActiveWindow = TimeSpan.FromMinutes(1);

    public override bool IsUserInputRequired { get; } = true;

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        SubscribeOnStart(
            lifetime,
            rewardEventManager,
            onRedeem: ValidatedRedeem(validator, OnRewardRedeemedAsync, Cost, Activation)
        );
        return Task.CompletedTask;
    }

    protected override async Task OnRewardRedeemedAsync(
        RewardRedeemedEvent rewardEvent,
        CancellationToken ct
    )
    {
        var user = rewardEvent.User;

        if (user is not null)
        {
            await rickRollerService.TryRickRollAsync(
                user,
                async () =>
                {
                    await hubContext.Clients.All.AllRefund(new AllRefundEvent { User = user });

                    await grpcClient.Twitch.SendChatMessageAsync(
                        new MARS.Shared.Contracts.Twitch.Control.TwitchChatSendRequest
                        {
                            Message =
                                $"{user.DisplayName} активировал Алармагеддон! Начинайте тратить баллы через 10 секунд!",
                        }
                    );

                    await Task.Delay(ActivationDelay, ct);

                    state.Activate(ActiveWindow);

                    businessActivity.Log(
                        new BusinessActivity
                        {
                            Category = "reward",
                            Action = "all-refund-activated",
                            Outcome = BusinessActivityOutcome.Succeeded,
                            ActorType = "user",
                            ActorId = user.TwitchId,
                            ActorDisplayName = user.DisplayName,
                            Platform = "Twitch",
                            SubjectType = "reward",
                            SubjectId = RewardCode,
                            Summary = "активировал окно возврата баллов Алармагеддон",
                            Metadata = new Dictionary<string, string?>
                            {
                                ["windowSeconds"] = ((int)ActiveWindow.TotalSeconds).ToString(),
                            },
                        }
                    );

                    _ = Task.Run(async () =>
                    {
                        try
                        {
                            await Task.Delay(ActiveWindow, ct);
                            state.Deactivate();
                            businessActivity.Log(
                                new BusinessActivity
                                {
                                    Category = "reward",
                                    Action = "all-refund-ended",
                                    Outcome = BusinessActivityOutcome.Succeeded,
                                    ActorType = "system",
                                    ActorDisplayName = "MARS.Alerts",
                                    Platform = "Twitch",
                                    SubjectType = "reward",
                                    SubjectId = RewardCode,
                                    Summary = "окно возврата баллов Алармагеддон завершено",
                                }
                            );
                            await grpcClient.Twitch.SendChatMessageAsync(
                                new MARS.Shared.Contracts.Twitch.Control.TwitchChatSendRequest
                                {
                                    Message = "Алармагеддон закончился! Всем спасибо!",
                                },
                                ct
                            );
                        }
                        catch (Exception ex)
                        {
                            logger.LogError(ex, "Ошибка завершения Алармагеддона");
                        }
                    });
                }
            );
        }

        logger.LogInformation("AllRefund activated by {UserName}", rewardEvent.UserName);
    }
}
