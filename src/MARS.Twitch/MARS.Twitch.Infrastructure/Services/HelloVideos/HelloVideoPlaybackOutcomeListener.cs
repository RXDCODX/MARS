using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Shared.Constants.Twitch;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Kernel.Observability;
using MARS.Twitch.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MARS.Twitch.Infrastructure.Services.HelloVideos;

/// <summary>
/// Применяет итог проигрывания hello-video к строке зрителя.
/// </summary>
/// <remarks>
/// Успех двигает <c>LastTimeNotif</c> и сбрасывает счётчики; провал копит
/// <c>ConsecutiveFailures</c> и включает экспоненциальный кулдаун. Строка
/// ищется по корреляции попытки, поэтому поздний итог не влияет на чужие
/// показы и повторно пришедшее событие просто ничего не находит.
/// </remarks>
public sealed class HelloVideoPlaybackOutcomeListener(
    IDbContextFactory<TwitchDbContext> dbContextFactory,
    IBusinessActivityLogger activity,
    ILogger<HelloVideoPlaybackOutcomeListener> logger
) : MarsEventListener<OverlayPlaybackReportedEvent>
{
    protected override async Task HandleCore(
        OverlayPlaybackReportedEvent message,
        CancellationToken cancellationToken
    )
    {
        if (message.CorrelationId == Guid.Empty)
        {
            return;
        }

        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var user = await dbContext.HelloVideosUsers.FirstOrDefaultAsync(
            e => e.LastAttemptCorrelationId == message.CorrelationId,
            cancellationToken
        );

        if (user is null)
        {
            logger.LogDebug(
                "Итог {CorrelationId} не сопоставлен ни с одной попыткой hello-video",
                message.CorrelationId
            );

            return;
        }

        var nowUtc = DateTime.UtcNow;

        if (message.Success)
        {
            user.LastTimeNotif = nowUtc;
            user.LastAttemptStatus = HelloVideoAttemptStatus.Played;
            user.LastAttemptError = null;
            user.LastAttemptCorrelationId = null;
            user.ConsecutiveFailures = 0;
            user.CooldownUntil = null;
        }
        else
        {
            user.LastAttemptStatus = HelloVideoAttemptStatus.Failed;
            user.LastAttemptError = string.IsNullOrWhiteSpace(message.Error)
                ? "playback-failed"
                : message.Error;
            user.LastAttemptCorrelationId = null;
            user.ConsecutiveFailures++;
            user.CooldownUntil = HelloVideoEligibility.NextCooldown(
                nowUtc,
                user.ConsecutiveFailures
            );
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        activity.Log(
            new BusinessActivity
            {
                Category = "hello-video",
                Action = message.Success ? "alert-played" : "alert-failed",
                Summary = message.Success
                    ? "Приветственное видео проиграно оверлеем"
                    : $"Приветственное видео не проиграно: {user.LastAttemptError}",
                Outcome = message.Success
                    ? BusinessActivityOutcome.Succeeded
                    : BusinessActivityOutcome.Rejected,
                ActorType = "system",
                SubjectType = "hello-video-user",
                SubjectId = user.Id.ToString(),
                CorrelationId = message.CorrelationId.ToString(),
                Metadata = new Dictionary<string, string?>
                {
                    ["attempts"] = message.Attempts.ToString(),
                    ["twitchId"] = user.TwitchId,
                },
            }
        );
    }
}
