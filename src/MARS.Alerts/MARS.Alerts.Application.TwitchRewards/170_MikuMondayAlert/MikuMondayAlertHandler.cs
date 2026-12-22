using System.Drawing;
using Grpc.Core;
using MARS.Alerts.Application.Extensions;
using MARS.Alerts.Application.TwitchRewards.Handlers;
using MARS.Alerts.Application.TwitchRewards.Policies;
using MARS.Alerts.Application.TwitchRewards.Routing;
using MARS.Alerts.Application.TwitchRewards.Services;
using MARS.Alerts.Application.TwitchRewards.Services.Validation;
using MARS.Alerts.Models.Overlay;
using MARS.Alerts.Presentation.Overlay.Hubs;
using MARS.MediaStorage.Models;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Shared.Contracts;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Contracts.Clients;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Contracts.Models;
using MARS.Shared.Kernel.Observability;
using MARS.Twitch.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MARS.Alerts.Application.TwitchRewards._170_MikuMondayAlert;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class MikuMondayAlertHandler(
    ILogger<MikuMondayAlertHandler> logger,
    IMarsGrpcClient grpcClient,
    IHubContext<AlertsHub, IAlertsHub> hubContext,
    ITwitchEventValidationService validator,
    IHostApplicationLifetime lifetime,
    IRewardEventManager rewardEventManager,
    RickRollerService rickRollerService,
    IBusinessActivityLogger businessActivity,
    TimeProvider? timeProvider = null
) : RewardHandlerBase
{
    private static readonly Guid LegacyMediaId = Guid.Parse("B4A5F2C1-0000-4D49-4B55-4D4F4E444159");

    private readonly SemaphoreSlim _semaphore = new(1);
    private readonly HashSet<string> _activatedUserIds = new(StringComparer.OrdinalIgnoreCase);
    private string _sessionDayKey = string.Empty;
    private DateTime _lastActivation = DateTime.MinValue;

    public override int RewardCost { get; } = 170;
    public override string AlertDisplayName { get; set; } = "🎤 Miku Monday Alert";
    public override string AlertDescription { get; set; } = "🎶 Мику заглянула на стрим";
    public override Color Color { get; set; } = Color.FromArgb(57, 197, 187);
    public override int Cost { get; init; } = 170;

    public override IRewardActivationPolicy Activation =>
        new DayOfWeekPolicy(DayOfWeek.Monday, timeProvider);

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
            ?? new TwitchUserDto
            {
                TwitchId = rewardEvent.UserId,
                UserLogin = rewardEvent.UserName,
                DisplayName = rewardEvent.UserName,
            };

        if (string.IsNullOrWhiteSpace(user.TwitchId))
        {
            logger.LogWarning(
                "Miku Monday Alert: empty Twitch ID for {UserName}",
                rewardEvent.UserName
            );
            return;
        }

        await rickRollerService.TryRickRollAsync(
            user,
            async () =>
            {
                var (allowed, duplicateUser, cooldown) = await TryMarkActivationAsync(
                    user.TwitchId,
                    ct
                );
                if (duplicateUser)
                {
                    await RefundAsync(rewardEvent, ct);
                    return;
                }

                if (cooldown)
                {
                    var minutes = 20;
                    await grpcClient.Twitch.SendChatMessageAsync(
                        new MARS.Shared.Contracts.Twitch.Control.TwitchChatSendRequest
                        {
                            Message =
                                $"@{rewardEvent.UserName}, кулдаун Miku Monday Alert! Подожди ещё {minutes} мин.",
                        },
                        ct
                    );
                    return;
                }

                if (!allowed)
                {
                    return;
                }

                await PlayAlertAsync(user, ct);
            }
        );

        logger.LogInformation("Miku Monday Alert activated by {UserName}", rewardEvent.UserName);
    }

    private async Task<(bool Allowed, bool DuplicateUser, bool Cooldown)> TryMarkActivationAsync(
        string userId,
        CancellationToken ct
    )
    {
        await _semaphore.WaitAsync(ct);
        try
        {
            var now = Now();
            var dayKey = now.ToString("yyyy-MM-dd");
            if (!string.Equals(_sessionDayKey, dayKey, StringComparison.Ordinal))
            {
                _sessionDayKey = dayKey;
                _activatedUserIds.Clear();
            }

            if (_activatedUserIds.Contains(userId))
            {
                return (false, true, false);
            }

            if (
                _lastActivation != DateTime.MinValue
                && now - _lastActivation < TimeSpan.FromMinutes(20)
            )
            {
                return (false, false, true);
            }

            _lastActivation = now;
            _activatedUserIds.Add(userId);
            return (true, false, false);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    private async Task PlayAlertAsync(TwitchUserDto user, CancellationToken ct)
    {
        MediaInfo? media = null;
        try
        {
            media = await grpcClient.MediaStorage.GetMediaInfoAsync(LegacyMediaId, ct);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            logger.LogDebug(
                ex,
                "Miku Monday Alert: media {MediaId} not found, searching all alerts",
                LegacyMediaId
            );
            media = null;
        }

        if (media is null)
        {
            var alerts = await grpcClient.MediaStorage.GetAllAlertsAsync(ct) ?? [];
            var candidates = alerts
                .Where(a =>
                    string.Equals(
                        a.MetaInfo?.DisplayName,
                        "Miku Monday Alert",
                        StringComparison.Ordinal
                    )
                    && string.Equals(
                        a.FileInfo?.FileName,
                        "MikuMondayAlert.mp4",
                        StringComparison.Ordinal
                    )
                    && a.MetaInfo?.TwitchGuid is null
                    && (a.MetaInfo?.TwitchPointsCost ?? 0) <= 0
                )
                .ToList();

            if (candidates.Count != 1)
            {
                logger.LogError(
                    "Miku Monday Alert media not found or ambiguous: {Count}",
                    candidates.Count
                );
                return;
            }

            media = candidates[0];
        }

        var clone = media.CloneTo();
        clone.FixAlertText(user, string.Empty);
        clone.FixAlertColor(user);

        await hubContext.Clients.All.Alert(new AlertEvent { Media = new MediaDto(clone) });
    }

    private async Task RefundAsync(RewardRedeemedEvent rewardEvent, CancellationToken ct)
    {
        if (
            string.IsNullOrWhiteSpace(rewardEvent.RewardId)
            || string.IsNullOrWhiteSpace(rewardEvent.MessageId)
        )
        {
            return;
        }

        try
        {
            var refunded = await grpcClient.Twitch.RefundRewardAsync(
                rewardEvent.RewardId,
                new[] { rewardEvent.MessageId },
                "Miku Monday Alert already activated",
                ct
            );

            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "reward",
                    Action = "redemption-refunded",
                    Outcome = refunded
                        ? BusinessActivityOutcome.Succeeded
                        : BusinessActivityOutcome.Failed,
                    ActorType = "service",
                    ActorDisplayName = "MARS.Alerts",
                    Platform = "Twitch",
                    SubjectType = "redemption",
                    SubjectId = rewardEvent.MessageId,
                    Summary = refunded
                        ? "вернул баллы за повторное погашение Miku Monday Alert"
                        : "не удалось вернуть баллы за повторное погашение Miku Monday Alert",
                    Level = refunded
                        ? BusinessActivityLevel.Information
                        : BusinessActivityLevel.Error,
                    Metadata = new Dictionary<string, string?>
                    {
                        ["rewardId"] = rewardEvent.RewardId,
                    },
                }
            );
        }
        catch (RpcException ex)
        {
            logger.LogWarning(ex, "Failed to refund Miku Monday Alert redemption");
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "reward",
                    Action = "redemption-refunded",
                    Outcome = BusinessActivityOutcome.Failed,
                    ActorType = "service",
                    ActorDisplayName = "MARS.Alerts",
                    Platform = "Twitch",
                    SubjectType = "redemption",
                    SubjectId = rewardEvent.MessageId,
                    Summary = "не удалось вернуть баллы за повторное погашение Miku Monday Alert",
                    Level = BusinessActivityLevel.Error,
                    Metadata = new Dictionary<string, string?>
                    {
                        ["rewardId"] = rewardEvent.RewardId,
                    },
                },
                ex
            );
        }
    }

    private DateTime Now() =>
        timeProvider is null ? DateTime.Now : timeProvider.GetUtcNow().LocalDateTime;
}
