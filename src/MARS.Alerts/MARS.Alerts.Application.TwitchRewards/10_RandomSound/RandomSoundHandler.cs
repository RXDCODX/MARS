using System.Drawing;
using Grpc.Core;
using MARS.Alerts.Application.TwitchRewards.Handlers;
using MARS.Alerts.Application.TwitchRewards.Routing;
using MARS.Alerts.Application.TwitchRewards.Services;
using MARS.Alerts.Application.TwitchRewards.Services.Validation;
using MARS.Alerts.Models.Overlay;
using MARS.Alerts.Presentation.Overlay.Hubs;
using MARS.MediaStorage.Models;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Shared.Contracts;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Contracts.Messaging;
using MARS.WaifuGacha.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Hosting;

namespace MARS.Alerts.Application.TwitchRewards._10_RandomSound;

/// <summary>
/// Показывает следующий звук из очереди Alerts/zvik при погашении Twitch-награды.
/// </summary>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class RandomSoundHandler(
    IMarsGrpcClient grpcClient,
    ITwitchEventValidationService validator,
    IHubContext<AlertsHub, IAlertsHub> hubContext,
    ILogger<RandomSoundHandler> logger,
    IHostApplicationLifetime lifetime,
    RickRollerService rickRollerService,
    IRewardEventManager rewardEventManager
) : RewardHandlerBase
{
    public override int RewardCost { get; } = 10;
    public override string AlertDisplayName { get; set; } = "🔊 Random sound";
    public override string AlertDescription { get; set; } = "😂 Нажимать ради смешного момента";
    public override Color Color { get; set; } = Color.FromArgb(122, 167, 255);
    public override int Cost { get; init; } = 10;

    private const string MemeFolderPath = "Alerts/zvik";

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
                MediaInfo? media = null;
                try
                {
                    media = await grpcClient.MediaStorage.GetNextRandomMemeAsync(
                        MemeFolderPath,
                        user.DisplayName,
                        ct
                    );
                }
                catch (RpcException ex)
                {
                    logger.LogWarning(
                        ex,
                        "RandomSound: MediaStorage request for folder {FolderPath} failed for {UserName}",
                        MemeFolderPath,
                        user.DisplayName
                    );
                    return;
                }

                if (media is null)
                {
                    logger.LogWarning("RandomSound queue {FolderPath} is empty", MemeFolderPath);
                    return;
                }

                await hubContext.Clients.All.RandomMem(
                    new AlertEvent { Media = new MediaDto(media) }
                );
            }
        );
    }
}
