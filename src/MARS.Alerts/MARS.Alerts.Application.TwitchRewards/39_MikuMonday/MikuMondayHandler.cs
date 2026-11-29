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
using MARS.Shared.Kernel;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MARS.Alerts.Application.TwitchRewards._39_MikuMonday;

public sealed class MikuMondayHandler(
    ILogger<MikuMondayHandler> logger,
    IMarsGrpcClient grpcClient,
    IHubContext<AlertsHub, IAlertsHub> hubContext,
    ITwitchEventValidationService validator,
    IHostApplicationLifetime lifetime,
    IRewardEventManager rewardEventManager,
    RickRollerService rickRollerService
) : RewardHandlerBase
{
    public override int RewardCost { get; } = 39;
    public override string AlertDisplayName { get; set; } = "🎤 Miku Monday [BETA TEST]";
    public override string AlertDescription { get; set; } = "⠀";
    public override Color Color { get; set; } = Color.FromArgb(57, 197, 187);
    public override int Cost { get; init; } = 39;

    public override Type? CommandPayloadType => typeof(MikuMondayAlertCommandPayload);

    public override IRewardActivationPolicy Activation => new DayOfWeekPolicy(DayOfWeek.Monday);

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
        var user =
            rewardEvent.User
            ?? new TwitchUser
            {
                TwitchId = rewardEvent.UserId,
                UserLogin = rewardEvent.UserName,
                DisplayName = rewardEvent.UserName,
            };

        if (string.IsNullOrWhiteSpace(user.TwitchId))
        {
            logger.LogWarning("Miku Monday: empty Twitch ID for {UserName}", rewardEvent.UserName);
            return;
        }

        var isStreamer =
            !string.IsNullOrWhiteSpace(rewardEvent.BroadcasterUserId)
            && rewardEvent.UserId == rewardEvent.BroadcasterUserId;

        var chatColor = user.ChatColor;
        var profileImageUrl = user.ProfileImageUrl;
        if (string.IsNullOrWhiteSpace(chatColor) || string.IsNullOrWhiteSpace(profileImageUrl))
        {
            try
            {
                var fullUser = await grpcClient.Twitch.GetFullUserByIdAsync(user.TwitchId, ct);
                chatColor ??= fullUser?.ChatColor;
                profileImageUrl ??= fullUser?.ProfileImageUrl;
            }
            catch (RpcException)
            {
                // Keep the roll working even if Twitch user enrichment is unavailable.
            }
        }

        await rickRollerService.TryRickRollAsync(
            user,
            async () =>
            {
                MARS.Shared.Contracts.Clients.MikuMondayResult? result = null;
                try
                {
                    result = await grpcClient.WaifuGacha.PickMikuMondayTrackAsync(
                        user.TwitchId,
                        user.DisplayName,
                        isStreamer,
                        ct
                    );
                }
                catch (RpcException)
                {
                    result = null;
                }

                if (result is null || result.Track is null)
                {
                    logger.LogWarning(
                        "Miku Monday: no track for {UserName}: {Error}",
                        rewardEvent.UserName,
                        result?.Error
                    );
                    return;
                }

                await hubContext.Clients.All.MikuMonday(
                    new MikuMondayEvent
                    {
                        Id = Guid.NewGuid(),
                        TwitchUser = user,
                        SelectedTrack = new MARS.Shared.Contracts.Models.MikuTrackDto
                        {
                            Id = result.Track.Id,
                            Number = result.Track.Number,
                            Artist = result.Track.Artist,
                            Title = result.Track.Title,
                            Url = result.Track.Url,
                            ThumbnailUrl = result.Track.ThumbnailUrl,
                        },
                        AvailableTracks = result
                            .AvailableTracks.Select(
                                t => new MARS.Shared.Contracts.Models.MikuTrackDto
                                {
                                    Id = t.Id,
                                    Number = t.Number,
                                    Artist = t.Artist,
                                    Title = t.Title,
                                    Url = t.Url,
                                    ThumbnailUrl = t.ThumbnailUrl,
                                }
                            )
                            .ToList(),
                        SkipAvailableTracksUpdate = isStreamer,
                    }
                );
            }
        );

        logger.LogInformation("Miku Monday activated by {UserName}", rewardEvent.UserName);
    }

    public override async Task<string> InvokeFromCommandAsync(
        AlertCommandPayload payload,
        CancellationToken cancellationToken = default
    )
    {
        if (payload is not MikuMondayAlertCommandPayload commandPayload)
        {
            return "Неверный тип параметров для Miku Monday.";
        }

        var twitchId = (commandPayload.TwitchId ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(twitchId))
        {
            return "Не удалось определить Twitch ID пользователя.";
        }

        var displayName = string.IsNullOrWhiteSpace(commandPayload.DisplayName)
            ? twitchId
            : commandPayload.DisplayName.Trim().TrimStart('@');

        var isStreamer = commandPayload.IsStreamer;

        MARS.Shared.Contracts.Clients.MikuMondayResult? result = null;
        try
        {
            result = await grpcClient.WaifuGacha.PickMikuMondayTrackAsync(
                twitchId,
                displayName,
                isStreamer,
                cancellationToken
            );
        }
        catch (RpcException)
        {
            result = null;
        }

        if (result is null || result.Track is null)
        {
            return result?.Error ?? "Не удалось выполнить Miku Monday.";
        }

        await hubContext.Clients.All.MikuMonday(
            new MikuMondayEvent
            {
                Id = Guid.NewGuid(),
                TwitchUser = new TwitchUser
                {
                    TwitchId = twitchId,
                    UserLogin = displayName,
                    DisplayName = displayName,
                    ProfileImageUrl = profileImageUrl,
                    ChatColor = chatColor,
                },
                SelectedTrack = new MARS.Shared.Contracts.Models.MikuTrackDto
                {
                    Id = result.Track.Id,
                    Number = result.Track.Number,
                    Artist = result.Track.Artist,
                    Title = result.Track.Title,
                    Url = result.Track.Url,
                    ThumbnailUrl = result.Track.ThumbnailUrl,
                },
                AvailableTracks = result
                    .AvailableTracks.Select(t => new MARS.Shared.Contracts.Models.MikuTrackDto
                    {
                        Id = t.Id,
                        Number = t.Number,
                        Artist = t.Artist,
                        Title = t.Title,
                        Url = t.Url,
                        ThumbnailUrl = t.ThumbnailUrl,
                    })
                    .ToList(),
                SkipAvailableTracksUpdate = isStreamer,
            }
        );

        return $"Miku Monday: трек #{result.Track.Number} — {result.Track.Artist} - {result.Track.Title}";
    }
}
