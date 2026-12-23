using MARS.Alerts.Application.Extensions;
using MARS.Alerts.Models.Overlay;
using MARS.Alerts.Models.Overlay.Ack;
using MARS.Alerts.Presentation.Overlay.Hubs;
using MARS.MediaStorage.Models;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Contracts.Messaging;
using MARS.Twitch.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace MARS.Alerts.Application.TwitchRewards.Listeners;

/// <summary>
/// Потребитель запросов hello-video: превращает запрос в алерт оверлея и ждёт
/// подтверждения проигрывания.
/// </summary>
/// <remarks>
/// <para>
/// Не использует <see cref="RewardRedeemedEvent"/>: hello-video — единственный
/// сценарий, которому нужен ack, и его нельзя смешивать с общим медиа-потоком
/// наград, который обслуживают десятки обработчиков.
/// </para>
/// <para>
/// Дедлайны считаются из длительности медиа: playback повторяет клиентский
/// safety-таймер (<c>max(2, duration) + 5</c> секунд) плюс 3 секунды на рендер,
/// pickup отдельно ловит отсутствующий или занятый designated-оверлей.
/// </para>
/// </remarks>
public sealed class HelloVideoAlertListener(
    IHubContext<AlertsHub, IAlertsHub> hubContext,
    IAckTracker ackTracker,
    ILogger<HelloVideoAlertListener> logger
) : MarsEventListener<HelloVideoAlertRequestedEvent>
{
    private const string EventName = "Alert";
    private static readonly TimeSpan PickupTimeout = TimeSpan.FromSeconds(30);

    protected override async Task HandleCore(
        HelloVideoAlertRequestedEvent message,
        CancellationToken ct
    )
    {
        if (message.AttemptId == Guid.Empty)
        {
            logger.LogWarning("Запрос hello-video без идентификатора попытки пропущен");
            return;
        }

        if (message.Media is null)
        {
            logger.LogWarning(
                "Запрос hello-video {AttemptId} без медиа для {DisplayName} пропущен",
                message.AttemptId,
                message.DisplayName
            );

            await ackTracker.Fail(message.AttemptId, EventName, "media-missing");
            return;
        }

        ct.ThrowIfCancellationRequested();

        var media = message.Media.CloneTo();

        if (message.User is not null)
        {
            media.FixAlertText(message.User, message.Message);
            media.FixAlertColor(message.User);
        }

        var policy = new AckPolicy
        {
            Pickup = PickupTimeout,
            Playback = PlaybackTimeout(media),
            MaxAttempts = 2,
            CorrelationId = message.AttemptId,
        };

        await hubContext
            .Clients.All.WithAck(policy, ackTracker)
            .Alert(new AlertEvent { Media = new MediaDto(media) });
    }

    private static TimeSpan PlaybackTimeout(MediaInfo media)
    {
        var durationSeconds = Math.Max(2, media.MetaInfo.Duration);

        return TimeSpan.FromSeconds(durationSeconds + 5 + 3);
    }
}
