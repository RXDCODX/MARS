using System.Globalization;
using System.Text.Json;
using MARS.Alerts.Presentation.Overlay.Hubs;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Contracts.Messaging;
using Microsoft.AspNetCore.SignalR;

namespace MARS.Alerts.Application.TwitchRewards.Listeners;

/// <summary>
/// Отправляет оверлею состояние прогноза Channel Points по кадрам EventSub
/// <c>channel.prediction.*</c>. Состояние не хранит: каждый кадр самодостаточен,
/// порядок фаз держит оверлей.
/// </summary>
public sealed class PredictionEventListener(
    IHubContext<AlertsHub, IAlertsHub> hubContext,
    ILogger<PredictionEventListener> logger
) : MarsEventListener<EventSubRawEvent>
{
    private const string NotificationMessageType = "notification";
    private const string BeginSubscription = "channel.prediction.begin";
    private const string ProgressSubscription = "channel.prediction.progress";
    private const string LockSubscription = "channel.prediction.lock";
    private const string EndSubscription = "channel.prediction.end";
    private const string ActivePhase = "active";
    private const string LockedPhase = "locked";
    private const string ResolvedPhase = "resolved";
    private const string CanceledPhase = "canceled";

    protected override async Task HandleCore(
        EventSubRawEvent message,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (
            message is null
            || !string.Equals(
                message.MessageType,
                NotificationMessageType,
                StringComparison.OrdinalIgnoreCase
            )
            || message.SubscriptionType is not { } subscriptionType
            || !IsPredictionSubscription(subscriptionType)
        )
        {
            return;
        }

        if (!TryReadPrediction(message.Raw, subscriptionType, out var prediction, out var error))
        {
            logger.LogWarning(
                "EventSub {SubscriptionType} пропущен: {Reason}",
                subscriptionType,
                error
            );
            return;
        }

        await hubContext.Clients.All.Prediction(prediction);
    }

    private static bool IsPredictionSubscription(string subscriptionType) =>
        string.Equals(subscriptionType, BeginSubscription, StringComparison.OrdinalIgnoreCase)
        || string.Equals(subscriptionType, ProgressSubscription, StringComparison.OrdinalIgnoreCase)
        || string.Equals(subscriptionType, LockSubscription, StringComparison.OrdinalIgnoreCase)
        || string.Equals(subscriptionType, EndSubscription, StringComparison.OrdinalIgnoreCase);

    private static bool TryReadPrediction(
        JsonElement raw,
        string subscriptionType,
        out PredictionEvent prediction,
        out string error
    )
    {
        prediction = null!;
        error = string.Empty;

        if (
            raw.ValueKind != JsonValueKind.Object
            || !raw.TryGetProperty("payload", out var payload)
            || payload.ValueKind != JsonValueKind.Object
            || !payload.TryGetProperty("event", out var eventElement)
            || eventElement.ValueKind != JsonValueKind.Object
        )
        {
            error = "нет payload.event";
            return false;
        }

        if (ReadString(eventElement, "id") is not { } id || string.IsNullOrWhiteSpace(id))
        {
            error = "нет id";
            return false;
        }

        if (!TryReadOutcomes(eventElement, out var outcomes))
        {
            error = "нет outcomes";
            return false;
        }

        string phase;
        DateTimeOffset? locksAt;
        DateTimeOffset? endedAt;
        string? winningOutcomeId = null;

        if (
            string.Equals(subscriptionType, BeginSubscription, StringComparison.OrdinalIgnoreCase)
            || string.Equals(
                subscriptionType,
                ProgressSubscription,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            phase = ActivePhase;
            locksAt = ReadTimestamp(eventElement, "locks_at");
            endedAt = null;
        }
        else if (
            string.Equals(subscriptionType, LockSubscription, StringComparison.OrdinalIgnoreCase)
        )
        {
            phase = LockedPhase;
            locksAt = ReadTimestamp(eventElement, "locked_at");
            endedAt = null;
        }
        else
        {
            var status = ReadString(eventElement, "status")?.Trim().ToLowerInvariant();
            if (status is not (ResolvedPhase or CanceledPhase))
            {
                error = "неизвестный status";
                return false;
            }

            phase = status;
            locksAt = null;
            endedAt = ReadTimestamp(eventElement, "ended_at");
            winningOutcomeId = ReadString(eventElement, "winning_outcome_id");
            if (string.IsNullOrWhiteSpace(winningOutcomeId))
            {
                winningOutcomeId = null;
            }
        }

        prediction = new PredictionEvent
        {
            Id = id,
            Title = ReadString(eventElement, "title") ?? string.Empty,
            Phase = phase,
            StartedAt = ReadTimestamp(eventElement, "started_at"),
            LocksAt = locksAt,
            EndedAt = endedAt,
            WinningOutcomeId = winningOutcomeId,
            Outcomes = outcomes,
        };

        return true;
    }

    private static bool TryReadOutcomes(
        JsonElement eventElement,
        out List<PredictionOutcomeEvent> outcomes
    )
    {
        outcomes = [];

        if (
            !eventElement.TryGetProperty("outcomes", out var outcomesElement)
            || outcomesElement.ValueKind != JsonValueKind.Array
        )
        {
            return false;
        }

        foreach (var item in outcomesElement.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            var id = ReadString(item, "id");
            if (string.IsNullOrWhiteSpace(id))
            {
                return false;
            }

            var channelPoints = 0L;
            if (
                item.TryGetProperty("channel_points", out var pointsElement)
                && pointsElement.ValueKind == JsonValueKind.Number
                && pointsElement.TryGetInt64(out var parsedPoints)
            )
            {
                channelPoints = parsedPoints;
            }

            outcomes.Add(
                new PredictionOutcomeEvent
                {
                    Id = id,
                    Title = ReadString(item, "title") ?? string.Empty,
                    Color = ReadString(item, "color") ?? string.Empty,
                    ChannelPoints = channelPoints,
                }
            );
        }

        return outcomes.Count > 0;
    }

    private static string? ReadString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static DateTimeOffset? ReadTimestamp(JsonElement element, string propertyName)
    {
        var text = ReadString(element, propertyName);
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        return DateTimeOffset.TryParse(
            text,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var parsed
        )
            ? parsed
            : null;
    }
}
