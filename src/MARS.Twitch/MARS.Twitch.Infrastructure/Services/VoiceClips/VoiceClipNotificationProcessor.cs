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
        var now = Now();
        var timeoutCutoff = now - ClipCreationTimeout;
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var pending = await db
            .VoiceClipHistoryEntries.AsNoTracking()
            .Where(entry => entry.NotificationProcessedAtUtc == null)
            .Where(entry =>
                entry.Status != VoiceClipConstants.StatusCreating
                || (entry.TwitchClipId != null && entry.TwitchClipId != "")
                || entry.CreatedAtUtc <= timeoutCutoff
            )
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
            ) == 1,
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
            _ => await MarkProcessedAsync(db, entry, now, cancellationToken) == 1,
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

        return await MarkProcessedAsync(db, entry, now, cancellationToken) == 1;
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

            return await FailCreatingAsync(
                    db,
                    entry.Id,
                    VoiceClipConstants.MissingClipIdError,
                    requireClipId: false,
                    now,
                    cancellationToken
                ) == 1;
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
            var transitioned = await MarkCreatingReadyAsync(
                db,
                entry.Id,
                clipUrl,
                cancellationToken
            );
            if (transitioned != 1)
            {
                return false;
            }

            var ready = await LoadEntryAsync(db, entry.Id, cancellationToken);
            if (ready is null)
            {
                return false;
            }

            await NotifyReadyAsync(ready, settings, cancellationToken);
            return await MarkProcessedAsync(db, ready, now, cancellationToken) == 1;
        }

        if (!expired)
        {
            return false;
        }

        return await FailCreatingAsync(
                db,
                entry.Id,
                VoiceClipConstants.ClipTimeoutError,
                requireClipId: true,
                now,
                cancellationToken
            ) == 1;
    }

    private static Task<int> MarkProcessedAsync(
        TwitchDbContext db,
        VoiceClipHistoryEntry entry,
        DateTime now,
        CancellationToken cancellationToken
    ) =>
        db
            .VoiceClipHistoryEntries.Where(item =>
                item.Id == entry.Id
                && item.Status == entry.Status
                && item.NotificationProcessedAtUtc == null
            )
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(item => item.NotificationProcessedAtUtc, now),
                cancellationToken
            );

    private static Task<int> MarkCreatingReadyAsync(
        TwitchDbContext db,
        Guid id,
        string clipUrl,
        CancellationToken cancellationToken
    ) =>
        db
            .VoiceClipHistoryEntries.Where(entry =>
                entry.Id == id
                && entry.Status == VoiceClipConstants.StatusCreating
                && entry.NotificationProcessedAtUtc == null
            )
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(entry => entry.Status, VoiceClipConstants.StatusReady)
                        .SetProperty(entry => entry.ClipUrl, clipUrl)
                        .SetProperty(entry => entry.Error, (string?)null),
                cancellationToken
            );

    private static Task<int> FailCreatingAsync(
        TwitchDbContext db,
        Guid id,
        string error,
        bool requireClipId,
        DateTime now,
        CancellationToken cancellationToken
    )
    {
        var query = db.VoiceClipHistoryEntries.Where(entry =>
            entry.Id == id
            && entry.Status == VoiceClipConstants.StatusCreating
            && entry.NotificationProcessedAtUtc == null
        );
        query = requireClipId
            ? query.Where(entry => entry.TwitchClipId != null && entry.TwitchClipId != "")
            : query.Where(entry => entry.TwitchClipId == null || entry.TwitchClipId == "");
        return query.ExecuteUpdateAsync(
            setters =>
                setters
                    .SetProperty(entry => entry.Status, VoiceClipConstants.StatusFailed)
                    .SetProperty(entry => entry.Error, error)
                    .SetProperty(entry => entry.NotificationProcessedAtUtc, now),
            cancellationToken
        );
    }

    private static Task<VoiceClipHistoryEntry?> LoadEntryAsync(
        TwitchDbContext db,
        Guid id,
        CancellationToken cancellationToken
    ) =>
        db
            .VoiceClipHistoryEntries.AsNoTracking()
            .SingleOrDefaultAsync(entry => entry.Id == id, cancellationToken);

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
