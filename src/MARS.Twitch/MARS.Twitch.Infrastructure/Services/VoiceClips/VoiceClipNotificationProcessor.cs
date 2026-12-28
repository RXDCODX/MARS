using MARS.Shared.Constants.Twitch;
using MARS.Shared.Kernel.Observability;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MARS.Twitch.Infrastructure.Services.VoiceClips;

public sealed class VoiceClipNotificationProcessor(
    IDbContextFactory<TwitchDbContext> dbContextFactory,
    ITwitchClipsApi clipsApi,
    IVoiceClipNotificationSender sender,
    TimeProvider timeProvider,
    IBusinessActivityLogger businessActivity,
    ILogger<VoiceClipNotificationProcessor> logger
)
{
    private static readonly TimeSpan ClipCreationTimeout = TimeSpan.FromSeconds(
        VoiceClipConstants.ClipCreationTimeoutSeconds
    );

    public async Task<int> ProcessPendingAsync(CancellationToken cancellationToken)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var pending = await db
            .VoiceClipHistoryEntries.Where(entry => entry.NotificationProcessedAtUtc == null)
            .OrderBy(entry => entry.CreatedAtUtc)
            .ThenBy(entry => entry.Id)
            .Take(VoiceClipConstants.NotificationBatchSize)
            .ToListAsync(cancellationToken);
        if (pending.Count == 0)
        {
            return 0;
        }

        var settings =
            await db
                .VoiceClipSettings.AsNoTracking()
                .SingleOrDefaultAsync(
                    item => item.Id == VoiceClipConstants.SettingsId,
                    cancellationToken
                )
            ?? new VoiceClipSettings();
        var now = Now();
        var processedCount = 0;
        foreach (var entry in pending)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await ProcessEntryAsync(db, entry, settings, now, cancellationToken))
            {
                processedCount++;
            }
        }

        return processedCount;
    }

    private async Task<bool> ProcessEntryAsync(
        TwitchDbContext db,
        VoiceClipHistoryEntry entry,
        VoiceClipSettings settings,
        DateTime now,
        CancellationToken cancellationToken
    )
    {
        return entry.Status switch
        {
            VoiceClipConstants.StatusFailed => await MarkProcessedAsync(
                db,
                entry,
                now,
                cancellationToken
            ),
            VoiceClipConstants.StatusReady => await ProcessReadyAsync(
                db,
                entry,
                settings,
                now,
                cancellationToken
            ),
            VoiceClipConstants.StatusCreating => await ProcessCreatingAsync(
                db,
                entry,
                settings,
                now,
                cancellationToken
            ),
            _ => await MarkProcessedAsync(db, entry, now, cancellationToken),
        };
    }

    private async Task<bool> ProcessReadyAsync(
        TwitchDbContext db,
        VoiceClipHistoryEntry entry,
        VoiceClipSettings settings,
        DateTime now,
        CancellationToken cancellationToken
    )
    {
        if (!string.IsNullOrWhiteSpace(entry.ClipUrl))
        {
            await NotifyReadyAsync(entry, settings, cancellationToken);
        }

        return await MarkProcessedAsync(db, entry, now, cancellationToken);
    }

    private async Task<bool> ProcessCreatingAsync(
        TwitchDbContext db,
        VoiceClipHistoryEntry entry,
        VoiceClipSettings settings,
        DateTime now,
        CancellationToken cancellationToken
    )
    {
        var expired = IsCreationExpired(entry, now);
        if (string.IsNullOrWhiteSpace(entry.TwitchClipId))
        {
            if (!expired)
            {
                return false;
            }

            entry.Status = VoiceClipConstants.StatusFailed;
            entry.Error = VoiceClipConstants.MissingClipIdError;
            return await MarkProcessedAsync(db, entry, now, cancellationToken);
        }

        string? clipUrl = null;
        try
        {
            clipUrl = await clipsApi.GetClipUrlAsync(entry.TwitchClipId, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "Не удалось получить ссылку на клип Twitch {ClipId}",
                entry.TwitchClipId
            );
        }

        if (!string.IsNullOrWhiteSpace(clipUrl))
        {
            entry.Status = VoiceClipConstants.StatusReady;
            entry.ClipUrl = clipUrl;
            entry.Error = null;
            await NotifyReadyAsync(entry, settings, cancellationToken);
            return await MarkProcessedAsync(db, entry, now, cancellationToken);
        }

        if (!expired)
        {
            return false;
        }

        entry.Status = VoiceClipConstants.StatusFailed;
        entry.Error = VoiceClipConstants.ClipTimeoutError;
        return await MarkProcessedAsync(db, entry, now, cancellationToken);
    }

    private async Task<bool> MarkProcessedAsync(
        TwitchDbContext db,
        VoiceClipHistoryEntry entry,
        DateTime now,
        CancellationToken cancellationToken
    )
    {
        entry.NotificationProcessedAtUtc = now;
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task NotifyReadyAsync(
        VoiceClipHistoryEntry entry,
        VoiceClipSettings settings,
        CancellationToken cancellationToken
    )
    {
        if (!settings.NotifyTwitchChat && !settings.NotifyTelegram)
        {
            return;
        }

        var data = new VoiceClipNotificationData
        {
            Phrase = entry.Phrase,
            ClipUrl = entry.ClipUrl,
            EditUrl = entry.EditUrl,
            ClipId = entry.TwitchClipId,
            Source = entry.Source,
            CreatedAtUtc = entry.CreatedAtUtc,
        };

        if (settings.NotifyTwitchChat)
        {
            var message = VoiceClipNotificationTemplates.Render(
                settings.TwitchNotificationTemplate,
                data,
                htmlEncode: false
            );
            var result = await SendBestEffortAsync(
                entry,
                VoiceClipConstants.NotificationChannelTwitch,
                () => sender.SendToTwitchChatAsync(message, cancellationToken),
                cancellationToken
            );
            LogNotification(entry, VoiceClipConstants.NotificationChannelTwitch, result);
        }

        if (settings.NotifyTelegram)
        {
            var message = VoiceClipNotificationTemplates.Render(
                settings.TelegramNotificationTemplate,
                data,
                htmlEncode: true
            );
            var result = await SendBestEffortAsync(
                entry,
                VoiceClipConstants.NotificationChannelTelegram,
                () => sender.SendToTelegramAsync(message, cancellationToken),
                cancellationToken
            );
            LogNotification(entry, VoiceClipConstants.NotificationChannelTelegram, result);
        }
    }

    private async Task<VoiceClipNotificationSendResult> SendBestEffortAsync(
        VoiceClipHistoryEntry entry,
        string channel,
        Func<Task<VoiceClipNotificationSendResult>> send,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return await send();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "Не удалось отправить уведомление о голосовом клипе {EntryId} в канал {Channel}",
                entry.Id,
                channel
            );
            return new(false, "Не удалось отправить уведомление.");
        }
    }

    private void LogNotification(
        VoiceClipHistoryEntry entry,
        string channel,
        VoiceClipNotificationSendResult result
    )
    {
        if (result.Success)
        {
            logger.LogInformation(
                "Уведомление о голосовом клипе {EntryId} отправлено в канал {Channel}",
                entry.Id,
                channel
            );
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "voice-clips",
                    Action = "notification-sent",
                    Outcome = BusinessActivityOutcome.Succeeded,
                    ActorType = "system",
                    ActorDisplayName = "MARS.Twitch",
                    Platform = "Twitch",
                    SubjectType = "voice-clip",
                    SubjectId = entry.Id.ToString(),
                    Summary = $"отправлено уведомление о голосовом клипе ({channel})",
                    Metadata = new Dictionary<string, string?> { ["channel"] = channel },
                }
            );
            return;
        }

        logger.LogWarning(
            "Уведомление о голосовом клипе {EntryId} не отправлено в канал {Channel}: {Message}",
            entry.Id,
            channel,
            result.Message
        );
        businessActivity.Log(
            new BusinessActivity
            {
                Category = "voice-clips",
                Action = "notification-failed",
                Outcome = BusinessActivityOutcome.Failed,
                Level = BusinessActivityLevel.Error,
                ActorType = "system",
                ActorDisplayName = "MARS.Twitch",
                Platform = "Twitch",
                SubjectType = "voice-clip",
                SubjectId = entry.Id.ToString(),
                Summary = $"не удалось отправить уведомление о голосовом клипе ({channel})",
                Metadata = new Dictionary<string, string?> { ["channel"] = channel },
            }
        );
    }

    private static bool IsCreationExpired(VoiceClipHistoryEntry entry, DateTime now) =>
        now - AsUtc(entry.CreatedAtUtc) >= ClipCreationTimeout;

    private static DateTime AsUtc(DateTime value) =>
        value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc),
        };

    private DateTime Now() => timeProvider.GetUtcNow().UtcDateTime;
}
