using MARS.Alerts.Application.VoiceActivation;
using MARS.Modules.Alerts.Infrastructure.Postgres.Data;
using MARS.Modules.Alerts.Infrastructure.Postgres.Entities;
using MARS.Shared.Kernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MARS.Modules.Alerts.Infrastructure.Postgres.Services;

/// <summary>
/// Чтение и запись единственной строки настроек голосовой активации.
/// </summary>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class VoiceActivationSettingsService(
    IDbContextFactory<AlertsDbContext> factory,
    TimeProvider timeProvider,
    ILogger<VoiceActivationSettingsService>? logger = null
) : IVoiceActivationSettingsService
{
    private const int SingletonId = 1;
    private const int MaxCooldownSeconds = 3600;
    private const int MinWindowWords = 5;
    private const int MaxWindowWords = 100;

    public async Task<OperationResult<VoiceActivationSettingsDto>> GetAsync(
        CancellationToken cancellationToken
    )
    {
        var result = OperationResult<VoiceActivationSettingsDto>.Fail(
            "Не удалось прочитать настройки голосовой активации."
        );

        try
        {
            await using var context = await factory.CreateDbContextAsync(cancellationToken);
            var stored = await EnsureRowAsync(context, cancellationToken);

            result = OperationResult<VoiceActivationSettingsDto>.Ok(ToDto(stored));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Failed to read voice activation settings");
            result = OperationResult<VoiceActivationSettingsDto>.Fail(
                "Не удалось прочитать настройки голосовой активации."
            );
        }

        return result;
    }

    public async Task<OperationResult<VoiceActivationSettingsDto>> UpdateAsync(
        int globalCooldownSeconds,
        int perAlertCooldownSeconds,
        int transcriptWindowWords,
        CancellationToken cancellationToken
    )
    {
        var validationError = Validate(
            globalCooldownSeconds,
            perAlertCooldownSeconds,
            transcriptWindowWords
        );
        if (validationError is not null)
        {
            return OperationResult<VoiceActivationSettingsDto>.Fail(validationError);
        }

        var result = OperationResult<VoiceActivationSettingsDto>.Fail(
            "Не удалось сохранить настройки голосовой активации."
        );

        try
        {
            await using var context = await factory.CreateDbContextAsync(cancellationToken);
            var stored = await EnsureRowAsync(context, cancellationToken);

            stored.GlobalCooldownSeconds = globalCooldownSeconds;
            stored.PerAlertCooldownSeconds = perAlertCooldownSeconds;
            stored.TranscriptWindowWords = transcriptWindowWords;
            stored.UpdatedAtUtc = Now();

            await context.SaveChangesAsync(cancellationToken);
            result = OperationResult<VoiceActivationSettingsDto>.Ok(ToDto(stored));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Failed to save voice activation settings");
            result = OperationResult<VoiceActivationSettingsDto>.Fail(
                "Не удалось сохранить настройки голосовой активации."
            );
        }

        return result;
    }

    public async Task<OperationResult<VoiceActivationSettingsDto>> SetPausedAsync(
        bool paused,
        CancellationToken cancellationToken
    )
    {
        var result = OperationResult<VoiceActivationSettingsDto>.Fail(
            "Не удалось сохранить паузу голосовой активации."
        );

        try
        {
            await using var context = await factory.CreateDbContextAsync(cancellationToken);
            var stored = await EnsureRowAsync(context, cancellationToken);

            stored.IsPaused = paused;
            stored.UpdatedAtUtc = Now();

            await context.SaveChangesAsync(cancellationToken);
            result = OperationResult<VoiceActivationSettingsDto>.Ok(ToDto(stored));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Failed to save voice activation pause state");
            result = OperationResult<VoiceActivationSettingsDto>.Fail(
                "Не удалось сохранить паузу голосовой активации."
            );
        }

        return result;
    }

    private async Task<VoiceActivationSettings> EnsureRowAsync(
        AlertsDbContext context,
        CancellationToken cancellationToken
    )
    {
        var stored = await context.VoiceActivationSettings.SingleOrDefaultAsync(cancellationToken);
        if (stored is not null)
        {
            return stored;
        }

        var defaults = CreateDefault();
        await context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO alerts."VoiceActivationSettings"
                ("Id", "IsPaused", "GlobalCooldownSeconds", "PerAlertCooldownSeconds", "TranscriptWindowWords", "UpdatedAtUtc")
            VALUES ({defaults.Id}, {defaults.IsPaused}, {defaults.GlobalCooldownSeconds}, {defaults.PerAlertCooldownSeconds}, {defaults.TranscriptWindowWords}, {defaults.UpdatedAtUtc})
            ON CONFLICT ("Id") DO NOTHING
            """,
            cancellationToken
        );

        return await context.VoiceActivationSettings.SingleAsync(cancellationToken);
    }

    private VoiceActivationSettings CreateDefault() =>
        new()
        {
            Id = SingletonId,
            IsPaused = false,
            GlobalCooldownSeconds = 5,
            PerAlertCooldownSeconds = 30,
            TranscriptWindowWords = 20,
            UpdatedAtUtc = Now(),
        };

    private DateTime Now() => timeProvider.GetUtcNow().UtcDateTime;

    private static string? Validate(
        int globalCooldownSeconds,
        int perAlertCooldownSeconds,
        int transcriptWindowWords
    )
    {
        if (globalCooldownSeconds is < 0 or > MaxCooldownSeconds)
        {
            return $"Глобальный кулдаун должен быть от 0 до {MaxCooldownSeconds} секунд.";
        }

        if (perAlertCooldownSeconds is < 0 or > MaxCooldownSeconds)
        {
            return $"Кулдаун алерта должен быть от 0 до {MaxCooldownSeconds} секунд.";
        }

        if (transcriptWindowWords is < MinWindowWords or > MaxWindowWords)
        {
            return $"Окно распознавания должно быть от {MinWindowWords} до {MaxWindowWords} слов.";
        }

        return null;
    }

    private static VoiceActivationSettingsDto ToDto(VoiceActivationSettings entity) =>
        new()
        {
            GlobalCooldownSeconds = entity.GlobalCooldownSeconds,
            PerAlertCooldownSeconds = entity.PerAlertCooldownSeconds,
            TranscriptWindowWords = entity.TranscriptWindowWords,
            IsPaused = entity.IsPaused,
        };
}
