using System.Globalization;
using System.Text.RegularExpressions;
using MARS.Shared.Constants.Twitch;
using MARS.Shared.Kernel.Observability;
using MARS.Twitch.Application.Models;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace MARS.Twitch.Infrastructure.Services.VoiceClips;

public class VoiceClipsService(
    IDbContextFactory<TwitchDbContext> dbContextFactory,
    ITwitchClipsApi clipsApi,
    IVoiceClipNotificationSender notificationSender,
    TimeProvider timeProvider,
    IBusinessActivityLogger businessActivity,
    ILogger<VoiceClipsService> logger
) : IVoiceClipsService
{
    private const int MaxErrorLength = 500;
    private const string CancelledCreateError = "Создание клипа отменено.";
    private static readonly TimeSpan ClipCreationTimeout = TimeSpan.FromSeconds(
        VoiceClipConstants.ClipCreationTimeoutSeconds
    );

    public async Task<VoiceClipSettingsDto> GetSettingsAsync(CancellationToken cancellationToken)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var settings = await GetOrCreateSettingsAsync(db, cancellationToken);
        return MapSettings(settings, Now());
    }

    public async Task<VoiceClipSettingsUpdateResult> UpdateSettingsAsync(
        UpdateVoiceClipSettingsRequest request,
        CancellationToken cancellationToken
    )
    {
        if (!TryNormalizePhrases(request.Phrases, out var phrases, out var error))
        {
            return new VoiceClipSettingsUpdateResult { Error = error };
        }

        var language = request.Language?.Trim().ToLowerInvariant();
        if (language is not (VoiceClipConstants.LanguageRu or VoiceClipConstants.LanguageEn))
        {
            return new VoiceClipSettingsUpdateResult { Error = "Язык должен быть ru или en." };
        }

        if (
            request.CooldownSeconds is not { } cooldownSeconds
            || cooldownSeconds < VoiceClipConstants.MinCooldownSeconds
            || cooldownSeconds > VoiceClipConstants.MaxCooldownSeconds
        )
        {
            return new VoiceClipSettingsUpdateResult
            {
                Error = "cooldownSeconds должен быть от 0 до 3600.",
            };
        }

        if (
            request.Sensitivity is not { } sensitivity
            || sensitivity < VoiceClipConstants.MinSensitivity
            || sensitivity > VoiceClipConstants.MaxSensitivity
        )
        {
            return new VoiceClipSettingsUpdateResult
            {
                Error = "sensitivity должен быть от 0 до 100.",
            };
        }

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var settings = await GetOrCreateSettingsAsync(db, cancellationToken);
        var notifyTwitchChat = request.NotifyTwitchChat ?? settings.NotifyTwitchChat;
        var notifyTelegram = request.NotifyTelegram ?? settings.NotifyTelegram;
        var twitchTemplate =
            request.TwitchNotificationTemplate ?? settings.TwitchNotificationTemplate;
        var telegramTemplate =
            request.TelegramNotificationTemplate ?? settings.TelegramNotificationTemplate;
        var twitchTemplateError = VoiceClipNotificationTemplates.Validate(
            twitchTemplate,
            notifyTwitchChat,
            "Twitch"
        );
        if (twitchTemplateError is not null)
        {
            return new VoiceClipSettingsUpdateResult { Error = twitchTemplateError };
        }

        var telegramTemplateError = VoiceClipNotificationTemplates.Validate(
            telegramTemplate,
            notifyTelegram,
            "Telegram"
        );
        if (telegramTemplateError is not null)
        {
            return new VoiceClipSettingsUpdateResult { Error = telegramTemplateError };
        }

        settings.Phrases = phrases;
        settings.Language = language;
        settings.CooldownSeconds = cooldownSeconds;
        settings.Sensitivity = sensitivity;
        settings.NotifyTwitchChat = notifyTwitchChat;
        settings.NotifyTelegram = notifyTelegram;
        settings.TwitchNotificationTemplate = twitchTemplate;
        settings.TelegramNotificationTemplate = telegramTemplate;
        await db.SaveChangesAsync(cancellationToken);

        return new VoiceClipSettingsUpdateResult { Settings = MapSettings(settings, Now()) };
    }

    public async Task<VoiceClipNotificationTestOutcome> SendTestNotificationAsync(
        TestVoiceClipNotificationRequest request,
        CancellationToken cancellationToken
    )
    {
        if (!request.NotifyTwitchChat && !request.NotifyTelegram)
        {
            return new VoiceClipNotificationTestOutcome
            {
                Error = "Включите хотя бы один канал уведомлений.",
            };
        }

        var twitchTemplateError = VoiceClipNotificationTemplates.Validate(
            request.TwitchNotificationTemplate,
            request.NotifyTwitchChat,
            "Twitch"
        );
        if (twitchTemplateError is not null)
        {
            return new VoiceClipNotificationTestOutcome { Error = twitchTemplateError };
        }

        var telegramTemplateError = VoiceClipNotificationTemplates.Validate(
            request.TelegramNotificationTemplate,
            request.NotifyTelegram,
            "Telegram"
        );
        if (telegramTemplateError is not null)
        {
            return new VoiceClipNotificationTestOutcome { Error = telegramTemplateError };
        }

        var data = new VoiceClipNotificationData
        {
            Phrase = "Пример фразы",
            ClipUrl = "https://clips.twitch.tv/ExampleClip",
            EditUrl = "https://clips.twitch.tv/edit?clip=ExampleClip",
            ClipId = "ExampleClip",
            Source = VoiceClipConstants.SourceAuto,
            CreatedAtUtc = Now(),
        };
        var results = new List<VoiceClipNotificationTestResult>();
        if (request.NotifyTwitchChat)
        {
            var message = VoiceClipNotificationTemplates.Render(
                request.TwitchNotificationTemplate!,
                data,
                htmlEncode: false
            );
            var result = await SendTestChannelAsync(
                VoiceClipConstants.NotificationChannelTwitch,
                () => notificationSender.SendToTwitchChatAsync(message, cancellationToken),
                cancellationToken
            );
            results.Add(
                new VoiceClipNotificationTestResult
                {
                    Channel = VoiceClipConstants.NotificationChannelTwitch,
                    Success = result.Success,
                    Message = result.Message,
                }
            );
        }

        if (request.NotifyTelegram)
        {
            var message = VoiceClipNotificationTemplates.Render(
                request.TelegramNotificationTemplate!,
                data,
                htmlEncode: true
            );
            var result = await SendTestChannelAsync(
                VoiceClipConstants.NotificationChannelTelegram,
                () => notificationSender.SendToTelegramAsync(message, cancellationToken),
                cancellationToken
            );
            results.Add(
                new VoiceClipNotificationTestResult
                {
                    Channel = VoiceClipConstants.NotificationChannelTelegram,
                    Success = result.Success,
                    Message = result.Message,
                }
            );
        }

        return new VoiceClipNotificationTestOutcome
        {
            Response = new VoiceClipNotificationTestResponse { Results = results },
        };
    }

    public async Task<VoiceClipTriggerOutcome> TriggerAsync(
        TriggerVoiceClipRequest request,
        CancellationToken cancellationToken
    )
    {
        var source = request.Source?.Trim().ToLowerInvariant() ?? string.Empty;
        if (source is not (VoiceClipConstants.SourceAuto or VoiceClipConstants.SourceManual))
        {
            return new VoiceClipTriggerOutcome { Error = "source должен быть auto или manual." };
        }

        var phrase = request.Phrase?.Trim() ?? string.Empty;
        if (phrase.Length == 0)
        {
            return new VoiceClipTriggerOutcome { Error = "Фраза не может быть пустой." };
        }

        var now = Now();
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var settings = await GetOrCreateSettingsAsync(db, cancellationToken);

        if (source == VoiceClipConstants.SourceAuto)
        {
            if (!(settings.Phrases ?? []).Contains(phrase, StringComparer.OrdinalIgnoreCase))
            {
                return new VoiceClipTriggerOutcome
                {
                    Error = "Фраза не настроена для автоматического клипа.",
                };
            }

            if (!await TryConsumeAutoCooldownAsync(db, now, cancellationToken))
            {
                db.ChangeTracker.Clear();
                var fresh = await db
                    .VoiceClipSettings.AsNoTracking()
                    .SingleAsync(
                        item => item.Id == VoiceClipConstants.SettingsId,
                        cancellationToken
                    );
                return new VoiceClipTriggerOutcome
                {
                    CooldownBlocked = true,
                    Error = "Кулдаун ещё не истёк.",
                    CooldownRemainingSeconds = CalculateCooldownRemainingSeconds(
                        fresh.LastAutoTriggeredAtUtc,
                        fresh.CooldownSeconds,
                        now
                    ),
                };
            }
        }

        var entry = new VoiceClipHistoryEntry
        {
            Id = Guid.NewGuid(),
            CreatedAtUtc = now,
            Phrase = phrase,
            Source = source,
            Status = VoiceClipConstants.StatusCreating,
        };
        db.VoiceClipHistoryEntries.Add(entry);
        await db.SaveChangesAsync(cancellationToken);

        var title = Truncate(phrase, VoiceClipConstants.MaxClipTitleLength);
        try
        {
            await PruneHistoryBestEffortAsync(db, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            var created = await clipsApi.CreateClipAsync(title, cancellationToken);
            if (string.IsNullOrWhiteSpace(created.Id))
            {
                throw new InvalidOperationException(VoiceClipConstants.MissingClipIdError);
            }

            entry.TwitchClipId = created.Id;
            entry.EditUrl = string.IsNullOrWhiteSpace(created.EditUrl) ? null : created.EditUrl;
            entry.Status = VoiceClipConstants.StatusCreating;
            entry.Error = null;
            // Twitch already created the clip; keep its id even if the HTTP request was cancelled.
            await db.SaveChangesAsync(CancellationToken.None);
            LogClipCreated(entry);
        }
        catch (OperationCanceledException exception)
            when (cancellationToken.IsCancellationRequested)
        {
            await MarkFailedAsync(db, entry, CancelledCreateError);
            LogClipFailed(entry, exception);
            throw;
        }
        catch (Exception exception)
        {
            await MarkFailedAsync(db, entry, SanitizeError(exception));
            LogClipFailed(entry, exception);
        }

        cancellationToken.ThrowIfCancellationRequested();

        var remaining =
            source == VoiceClipConstants.SourceAuto
                ? CalculateCooldownRemainingSeconds(now, settings.CooldownSeconds, now)
                : CalculateCooldownRemainingSeconds(
                    settings.LastAutoTriggeredAtUtc,
                    settings.CooldownSeconds,
                    now
                );

        return new VoiceClipTriggerOutcome
        {
            Entry = MapEntry(entry),
            CooldownRemainingSeconds = remaining,
        };
    }

    public async Task<VoiceClipSettingsDto> ResetCooldownAsync(CancellationToken cancellationToken)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var settings = await GetOrCreateSettingsAsync(db, cancellationToken);
        if (settings.LastAutoTriggeredAtUtc is not null)
        {
            settings.LastAutoTriggeredAtUtc = null;
            await db.SaveChangesAsync(cancellationToken);
        }

        return MapSettings(settings, Now());
    }

    public async Task<IReadOnlyList<VoiceClipHistoryEntryDto>> GetHistoryAsync(
        int? limit,
        CancellationToken cancellationToken
    )
    {
        var effectiveLimit = Math.Clamp(
            limit ?? VoiceClipConstants.DefaultHistoryLimit,
            1,
            VoiceClipConstants.MaxHistoryLimit
        );
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var entries = await LoadHistoryAsync(db, effectiveLimit, cancellationToken);
        var now = Now();
        var expiredIds = entries
            .Where(entry =>
                entry.Status == VoiceClipConstants.StatusCreating && IsCreationExpired(entry, now)
            )
            .Select(entry => entry.Id)
            .ToList();
        if (expiredIds.Count > 0)
        {
            foreach (var id in expiredIds)
            {
                await ExpireCreatingAsync(db, id, cancellationToken);
            }

            entries = await LoadHistoryAsync(db, effectiveLimit, cancellationToken);
        }

        return entries.Select(MapEntry).ToList();
    }

    public async Task<VoiceClipHistoryEntryDto?> GetHistoryEntryAsync(
        Guid id,
        CancellationToken cancellationToken
    )
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var entry = await db
            .VoiceClipHistoryEntries.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (entry is null)
        {
            return null;
        }

        if (entry.Status != VoiceClipConstants.StatusCreating)
        {
            return MapEntry(entry);
        }

        if (string.IsNullOrWhiteSpace(entry.TwitchClipId))
        {
            if (!IsCreationExpired(entry, Now()))
            {
                return MapEntry(entry);
            }

            await ExpireCreatingAsync(db, id, cancellationToken);
            return await ReloadEntryAsync(db, id, cancellationToken);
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
            await MarkReadyAsync(db, id, clipUrl, cancellationToken);
            return await ReloadEntryAsync(db, id, cancellationToken);
        }

        if (!IsCreationExpired(entry, Now()))
        {
            return MapEntry(entry);
        }

        await ExpireCreatingAsync(db, id, cancellationToken);
        return await ReloadEntryAsync(db, id, cancellationToken);
    }

    private async Task<VoiceClipNotificationSendResult> SendTestChannelAsync(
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
                "Не удалось отправить тестовое уведомление о голосовом клипе в канал {Channel}",
                channel
            );
            return new(false, "Не удалось отправить уведомление.");
        }
    }

    private static Task<List<VoiceClipHistoryEntry>> LoadHistoryAsync(
        TwitchDbContext db,
        int limit,
        CancellationToken cancellationToken
    ) =>
        db
            .VoiceClipHistoryEntries.AsNoTracking()
            .OrderByDescending(entry => entry.CreatedAtUtc)
            .ThenByDescending(entry => entry.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);

    private static async Task<VoiceClipHistoryEntryDto?> ReloadEntryAsync(
        TwitchDbContext db,
        Guid id,
        CancellationToken cancellationToken
    )
    {
        var entry = await db
            .VoiceClipHistoryEntries.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        return entry is null ? null : MapEntry(entry);
    }

    private static Task<int> MarkReadyAsync(
        TwitchDbContext db,
        Guid id,
        string clipUrl,
        CancellationToken cancellationToken
    ) =>
        db.Database.ExecuteSqlAsync(
            $"""
            UPDATE twitch."VoiceClipHistoryEntries"
            SET "Status" = {VoiceClipConstants.StatusReady},
                "ClipUrl" = {clipUrl},
                "Error" = NULL
            WHERE "Id" = {id}
              AND "Status" = {VoiceClipConstants.StatusCreating}
            """,
            cancellationToken
        );

    private static Task<int> ExpireCreatingAsync(
        TwitchDbContext db,
        Guid id,
        CancellationToken cancellationToken
    ) =>
        db.Database.ExecuteSqlAsync(
            $"""
            UPDATE twitch."VoiceClipHistoryEntries"
            SET "Status" = {VoiceClipConstants.StatusFailed},
                "Error" = CASE
                    WHEN "TwitchClipId" IS NULL OR "TwitchClipId" = '' THEN {VoiceClipConstants.MissingClipIdError}
                    ELSE {VoiceClipConstants.ClipTimeoutError}
                END
            WHERE "Id" = {id}
              AND "Status" = {VoiceClipConstants.StatusCreating}
            """,
            cancellationToken
        );

    private async Task PruneHistoryBestEffortAsync(
        TwitchDbContext db,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await PruneHistoryAsync(db, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Не удалось обрезать историю голосовых клипов Twitch");
        }
    }

    private static async Task MarkFailedAsync(
        TwitchDbContext db,
        VoiceClipHistoryEntry entry,
        string error
    )
    {
        entry.Status = VoiceClipConstants.StatusFailed;
        entry.Error = error;
        await db.SaveChangesAsync(CancellationToken.None);
    }

    private static bool IsCreationExpired(VoiceClipHistoryEntry entry, DateTime now) =>
        now - AsUtc(entry.CreatedAtUtc) >= ClipCreationTimeout;

    private DateTime Now() => timeProvider.GetUtcNow().UtcDateTime;

    private static async Task<VoiceClipSettings> GetOrCreateSettingsAsync(
        TwitchDbContext db,
        CancellationToken cancellationToken
    )
    {
        var settings = await db.VoiceClipSettings.SingleOrDefaultAsync(
            item => item.Id == VoiceClipConstants.SettingsId,
            cancellationToken
        );
        if (settings is not null)
        {
            return settings;
        }

        settings = new VoiceClipSettings { Id = VoiceClipConstants.SettingsId };
        db.VoiceClipSettings.Add(settings);
        await db.SaveChangesAsync(cancellationToken);
        return settings;
    }

    private static async Task<bool> TryConsumeAutoCooldownAsync(
        TwitchDbContext db,
        DateTime now,
        CancellationToken cancellationToken
    )
    {
        var affected = await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE twitch."VoiceClipSettings"
            SET "LastAutoTriggeredAtUtc" = {now}
            WHERE "Id" = {VoiceClipConstants.SettingsId}
              AND (
                "CooldownSeconds" <= 0
                OR "LastAutoTriggeredAtUtc" IS NULL
                OR "LastAutoTriggeredAtUtc" + make_interval(secs => "CooldownSeconds") <= {now}
              )
            """,
            cancellationToken
        );

        return affected == 1;
    }

    private static async Task PruneHistoryAsync(
        TwitchDbContext db,
        CancellationToken cancellationToken
    )
    {
        await db.Database.ExecuteSqlAsync(
            $"""
            DELETE FROM twitch."VoiceClipHistoryEntries"
            WHERE "NotificationProcessedAtUtc" IS NOT NULL
              AND "Id" IN (
                  SELECT "Id"
                  FROM twitch."VoiceClipHistoryEntries"
                  ORDER BY "CreatedAtUtc" DESC, "Id" DESC
                  OFFSET {VoiceClipConstants.MaxStoredHistoryEntries}
              )
            """,
            cancellationToken
        );
    }

    private static bool TryNormalizePhrases(
        IReadOnlyList<string>? rawPhrases,
        out string[] normalized,
        out string? error
    )
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var raw in rawPhrases ?? [])
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            var phrase = raw.Trim();
            if (phrase.Length > VoiceClipConstants.MaxPhraseLength)
            {
                normalized = [];
                error = "Фраза не должна превышать 200 символов.";
                return false;
            }

            if (seen.Add(phrase))
            {
                result.Add(phrase);
            }
        }

        if (result.Count > VoiceClipConstants.MaxPhrases)
        {
            normalized = [];
            error = "Слишком много фраз: максимум 50.";
            return false;
        }

        normalized = [.. result];
        error = null;
        return true;
    }

    private static VoiceClipSettingsDto MapSettings(VoiceClipSettings settings, DateTime now)
    {
        return new VoiceClipSettingsDto
        {
            Phrases = [.. (settings.Phrases ?? [])],
            Language = settings.Language,
            CooldownSeconds = settings.CooldownSeconds,
            Sensitivity = settings.Sensitivity,
            LastAutoTriggeredAtUtc = settings.LastAutoTriggeredAtUtc is { } last
                ? FormatUtc(last)
                : null,
            CooldownRemainingSeconds = CalculateCooldownRemainingSeconds(
                settings.LastAutoTriggeredAtUtc,
                settings.CooldownSeconds,
                now
            ),
            NotifyTwitchChat = settings.NotifyTwitchChat,
            NotifyTelegram = settings.NotifyTelegram,
            TwitchNotificationTemplate = settings.TwitchNotificationTemplate,
            TelegramNotificationTemplate = settings.TelegramNotificationTemplate,
        };
    }

    private static VoiceClipHistoryEntryDto MapEntry(VoiceClipHistoryEntry entry)
    {
        return new VoiceClipHistoryEntryDto
        {
            Id = entry.Id,
            CreatedAtUtc = FormatUtc(entry.CreatedAtUtc),
            Phrase = entry.Phrase,
            Source = entry.Source,
            Status = entry.Status,
            TwitchClipId = entry.TwitchClipId,
            EditUrl = entry.EditUrl,
            ClipUrl = entry.ClipUrl,
            Error = entry.Error,
        };
    }

    private static int CalculateCooldownRemainingSeconds(
        DateTime? lastAutoTriggeredAtUtc,
        int cooldownSeconds,
        DateTime now
    )
    {
        if (lastAutoTriggeredAtUtc is not { } last || cooldownSeconds <= 0)
        {
            return 0;
        }

        var target = AsUtc(last).AddSeconds(cooldownSeconds);
        var remaining = target - now;
        if (remaining <= TimeSpan.Zero)
        {
            return 0;
        }

        var seconds = (int)Math.Ceiling(remaining.TotalSeconds);
        return Math.Clamp(seconds, 0, cooldownSeconds);
    }

    private static string FormatUtc(DateTime value) =>
        AsUtc(value).ToString("O", CultureInfo.InvariantCulture);

    private static DateTime AsUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

    private static string SanitizeError(Exception exception)
    {
        var message = exception.GetBaseException().Message;
        if (string.IsNullOrWhiteSpace(message))
        {
            message = exception.Message;
        }

        if (string.IsNullOrWhiteSpace(message))
        {
            return "Не удалось создать клип Twitch.";
        }

        message = Regex.Replace(message, @"(?i)Bearer\s+\S+", "Bearer [redacted]");
        message = Regex.Replace(message, @"(?i)access_token=[^&\s]+", "access_token=[redacted]");
        message = Regex.Replace(message, @"(?i)client_secret=[^&\s]+", "client_secret=[redacted]");
        message = message.ReplaceLineEndings(" ").Trim();
        return message.Length <= MaxErrorLength ? message : message[..MaxErrorLength];
    }

    private void LogClipCreated(VoiceClipHistoryEntry entry)
    {
        businessActivity.Log(
            new BusinessActivity
            {
                Category = "voice-clips",
                Action = "clip-created",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "system",
                ActorDisplayName = "MARS.Twitch",
                Platform = "Twitch",
                SubjectType = "twitch-clip",
                SubjectId = entry.TwitchClipId,
                Summary = "создан голосовой клип Twitch",
            }
        );
    }

    private void LogClipFailed(VoiceClipHistoryEntry entry, Exception exception)
    {
        businessActivity.Log(
            new BusinessActivity
            {
                Category = "voice-clips",
                Action = "clip-create-failed",
                Outcome = BusinessActivityOutcome.Failed,
                Level = BusinessActivityLevel.Error,
                ActorType = "system",
                ActorDisplayName = "MARS.Twitch",
                Platform = "Twitch",
                SubjectType = "voice-clip",
                SubjectId = entry.Id.ToString(),
                Summary = "не удалось создать голосовой клип Twitch",
            },
            exception
        );
    }
}
