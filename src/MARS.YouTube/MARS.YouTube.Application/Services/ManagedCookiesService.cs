using System.Diagnostics;
using System.Text;
using MARS.Shared.Constants.YouTube;
using MARS.Shared.Contracts.YouTube.Rest;
using MARS.Shared.Kernel.Concurrency;
using MARS.Shared.Kernel.Observability;
using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using Microsoft.Extensions.Logging;

namespace MARS.YouTube.Application.Services;

/// <summary>
/// Разбор, живая проверка, шифрование и активация управляемых cookies.
/// </summary>
public sealed class ManagedCookiesService(
    IManagedCookieStore store,
    ICookiePayloadProtector protector,
    ICookieLiveProbe probe,
    IManagedCookieRuntime runtime,
    IBusinessActivityLogger businessActivity,
    TimeProvider timeProvider,
    ICookieEventRecorder? events = null,
    ICookieNotifier? notifier = null,
    ILogger<ManagedCookiesService>? logger = null,
    ICookieUserscriptStateStore? userscriptStateStore = null,
    ICookieProbeStateStore? probeStateStore = null
) : IManagedCookiesService
{
    private const string StorageUnavailableMessage =
        "Хранилище управляемых cookies недоступно. Повторите попытку позже.";

    private static readonly UTF8Encoding StrictUtf8 = new(
        encoderShouldEmitUTF8Identifier: false,
        throwOnInvalidBytes: true
    );

    private readonly KeyedAsyncLock _providerLocks = new();

    public Task<CookieManagementStatusDto> GetStatusAsync(CancellationToken cancellationToken) =>
        Task.FromResult(BuildStatus());

    public Task<CookieOperationResultDto> UploadAsync(
        string provider,
        Stream content,
        CancellationToken cancellationToken
    ) =>
        UploadCoreAsync(
            provider,
            content,
            "manual",
            "upload",
            loaderVersion: null,
            scriptRevision: null,
            cancellationToken
        );

    public Task<CookieOperationResultDto> SyncAsync(
        string provider,
        Stream content,
        string? loaderVersion,
        int? scriptRevision,
        CancellationToken cancellationToken
    ) =>
        UploadCoreAsync(
            provider,
            content,
            "userscript",
            "sync",
            loaderVersion,
            scriptRevision,
            cancellationToken
        );

    private async Task<CookieOperationResultDto> UploadCoreAsync(
        string provider,
        Stream content,
        string source,
        string action,
        string? loaderVersion,
        int? scriptRevision,
        CancellationToken cancellationToken
    )
    {
        var cookieProvider = ParseProvider(provider);
        var slug = CookieProviderIds.ToSlug(cookieProvider);
        var started = Stopwatch.GetTimestamp();
        int? parsedCookieCount = null;
        IReadOnlyList<string> parsedDomains = [];
        int? comparedJarRevision = null;
        bool? matchesStoredJar = null;

        if (source == "userscript" && action == "sync")
        {
            await RecordUserscriptVersionAsync(
                cookieProvider,
                loaderVersion,
                scriptRevision,
                cancellationToken
            );
        }

        async Task<CookieOperationResultDto> FinishAsync(
            CookieOperationResultDto result,
            int? revision = null
        )
        {
            await RecordEventAsync(
                source,
                action,
                cookieProvider,
                result.Outcome,
                result.Message,
                started,
                revision,
                cancellationToken
            );
            if (source == "userscript" && action == "sync")
            {
                await RecordSyncStateAsync(
                    cookieProvider,
                    result,
                    parsedCookieCount,
                    parsedDomains,
                    comparedJarRevision,
                    matchesStoredJar,
                    revision,
                    cancellationToken
                );
            }
            if (result.Outcome is "saved" or "verified")
            {
                await NotifyOutcomeAsync(
                    cookieProvider,
                    result.Outcome,
                    result.Message,
                    cancellationToken
                );
            }

            return result;
        }

        var (text, readError) = await ReadBoundedAsync(content, cancellationToken);

        if (text is null)
        {
            return await FinishAsync(
                Operation(false, "invalid", readError ?? "Файл cookies пуст.")
            );
        }

        var parsed = NetscapeCookieJar.ParseAndFilter(text, cookieProvider);

        if (!parsed.Success)
        {
            return await FinishAsync(
                Operation(false, "invalid", parsed.Error ?? "Файл cookies некорректен.")
            );
        }

        var canonicalJar = NetscapeCookieJar.Format(parsed.Cookies);
        var domains = NetscapeCookieJar.GetDomainSummary(parsed.Cookies);
        parsedCookieCount = parsed.Cookies.Count;
        parsedDomains = domains;

        if (source == "userscript" && action == "sync")
        {
            (comparedJarRevision, matchesStoredJar) = await CompareWithStoredJarAsync(
                cookieProvider,
                canonicalJar,
                cancellationToken
            );
        }

        string encryptedPayload;

        try
        {
            encryptedPayload = protector.Protect(cookieProvider, canonicalJar);
        }
        catch (Exception exception)
        {
            LogActivity(
                cookieProvider,
                "cookies-saved",
                BusinessActivityOutcome.Failed,
                BusinessActivityLevel.Error,
                $"не удалось зашифровать cookies для {CookieProviderIds.ToDisplayName(cookieProvider)}",
                exception
            );

            return await FinishAsync(
                Operation(false, "storage-unavailable", StorageUnavailableMessage)
            );
        }

        var verification = await probe.ProbeAsync(cookieProvider, canonicalJar, cancellationToken);
        await RecordProbeStateAsync(
            cookieProvider,
            source,
            "candidate",
            verification,
            cancellationToken
        );

        if (verification.Outcome == CookieProbeOutcome.Rejected)
        {
            return await FinishAsync(Operation(false, "rejected", verification.Message));
        }

        if (verification.Outcome == CookieProbeOutcome.Unavailable)
        {
            return await FinishAsync(
                Operation(false, "verification-unavailable", verification.Message)
            );
        }

        using var providerLock = await _providerLocks.AcquireAsync(slug, cancellationToken);
        var now = timeProvider.GetUtcNow();
        StoredManagedCookieJar savedJar;

        try
        {
            savedJar = await store.SaveAsync(
                new NewManagedCookieJar(
                    cookieProvider,
                    encryptedPayload,
                    parsed.Cookies.Count,
                    domains,
                    now,
                    now,
                    "verified",
                    verification.Message
                ),
                cancellationToken
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            runtime.MarkDatabaseUnavailable();
            LogActivity(
                cookieProvider,
                "cookies-saved",
                BusinessActivityOutcome.Failed,
                BusinessActivityLevel.Error,
                $"не удалось сохранить cookies для {CookieProviderIds.ToDisplayName(cookieProvider)}",
                exception
            );

            return await FinishAsync(
                Operation(false, "storage-unavailable", StorageUnavailableMessage)
            );
        }

        if (source == "userscript" && action == "sync")
        {
            comparedJarRevision = savedJar.Revision;
            matchesStoredJar = true;
        }

        try
        {
            await runtime.RefreshAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            LogActivity(
                cookieProvider,
                "cookies-saved",
                BusinessActivityOutcome.Failed,
                BusinessActivityLevel.Error,
                $"не удалось активировать cookies для {CookieProviderIds.ToDisplayName(cookieProvider)}",
                exception
            );

            return await FinishAsync(
                Operation(
                    false,
                    "storage-unavailable",
                    "Cookies сохранены, но активный файл cookies не обновлён."
                ),
                savedJar.Revision
            );
        }

        LogActivity(
            cookieProvider,
            "cookies-saved",
            BusinessActivityOutcome.Succeeded,
            BusinessActivityLevel.Information,
            $"сохранил cookies для {CookieProviderIds.ToDisplayName(cookieProvider)}"
        );

        return await FinishAsync(
            Operation(true, "saved", "Cookies проверены и сохранены."),
            savedJar.Revision
        );
    }

    public async Task<CookieOperationResultDto> DeleteAsync(
        string provider,
        CancellationToken cancellationToken
    )
    {
        var cookieProvider = ParseProvider(provider);
        var started = Stopwatch.GetTimestamp();
        var result = await DeleteCoreAsync(cookieProvider, cancellationToken);

        await RecordEventAsync(
            "manual",
            "delete",
            cookieProvider,
            result.Outcome,
            result.Message,
            started,
            revision: null,
            cancellationToken
        );

        return result;
    }

    private async Task<CookieOperationResultDto> DeleteCoreAsync(
        CookieProvider cookieProvider,
        CancellationToken cancellationToken
    )
    {
        var slug = CookieProviderIds.ToSlug(cookieProvider);

        using var providerLock = await _providerLocks.AcquireAsync(slug, cancellationToken);
        var state = FindState(runtime.GetSnapshot(), cookieProvider);
        var expectedRevision = state.HasManagedJar ? state.Revision : (int?)null;

        bool deleted;

        try
        {
            deleted = await store.DeleteAsync(slug, expectedRevision, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            runtime.MarkDatabaseUnavailable();
            LogActivity(
                cookieProvider,
                "cookies-deleted",
                BusinessActivityOutcome.Failed,
                BusinessActivityLevel.Error,
                $"не удалось удалить cookies для {CookieProviderIds.ToDisplayName(cookieProvider)}",
                exception
            );

            return Operation(false, "storage-unavailable", StorageUnavailableMessage);
        }

        if (!deleted)
        {
            return Operation(
                false,
                "conflict",
                "Cookies были изменены другим запросом. Обновите состояние и повторите."
            );
        }

        try
        {
            await runtime.RefreshAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            LogActivity(
                cookieProvider,
                "cookies-deleted",
                BusinessActivityOutcome.Failed,
                BusinessActivityLevel.Error,
                $"не удалось обновить активный файл cookies после удаления для {CookieProviderIds.ToDisplayName(cookieProvider)}",
                exception
            );

            return Operation(
                false,
                "storage-unavailable",
                "Cookies удалены, но активный файл cookies не обновлён."
            );
        }

        if (state.HasManagedJar)
        {
            LogActivity(
                cookieProvider,
                "cookies-deleted",
                BusinessActivityOutcome.Succeeded,
                BusinessActivityLevel.Information,
                $"удалил cookies для {CookieProviderIds.ToDisplayName(cookieProvider)}"
            );
        }

        var status = BuildStatus();
        var providerStatus = status.Providers.First(item => item.Provider == slug);

        return Operation(
            true,
            "deleted",
            providerStatus.Source == "environment"
                ? "Cookies удалены. Используется резервный файл YouTube__CookiesFile."
                : "Cookies удалены."
        );
    }

    public async Task<CookieOperationResultDto> VerifyAsync(
        string provider,
        CancellationToken cancellationToken
    )
    {
        var cookieProvider = ParseProvider(provider);
        var started = Stopwatch.GetTimestamp();
        var result = await VerifyCoreAsync(
            cookieProvider,
            allowEnvironment: true,
            source: "manual",
            cancellationToken
        );

        await CompleteVerifyAsync(cookieProvider, "manual", result, started, cancellationToken);

        return result;
    }

    public async Task<CookieOperationResultDto> VerifyScheduledAsync(
        string provider,
        CancellationToken cancellationToken
    )
    {
        var cookieProvider = ParseProvider(provider);
        var started = Stopwatch.GetTimestamp();
        var result = await VerifyCoreAsync(
            cookieProvider,
            allowEnvironment: false,
            source: "scheduled",
            cancellationToken
        );

        await CompleteVerifyAsync(cookieProvider, "scheduled", result, started, cancellationToken);

        return result;
    }

    private async Task<CookieOperationResultDto> VerifyCoreAsync(
        CookieProvider cookieProvider,
        bool allowEnvironment,
        string source,
        CancellationToken cancellationToken
    )
    {
        var slug = CookieProviderIds.ToSlug(cookieProvider);

        using var providerLock = await _providerLocks.AcquireAsync(slug, cancellationToken);
        var snapshot = runtime.GetSnapshot();
        var state = FindState(snapshot, cookieProvider);

        if (state.HasManagedJar)
        {
            return await VerifyManagedAsync(cookieProvider, state, source, cancellationToken);
        }

        if (allowEnvironment && runtime.Resolve().Kind == CookieSourceKind.Environment)
        {
            return await VerifyEnvironmentAsync(
                cookieProvider,
                snapshot,
                source,
                cancellationToken
            );
        }

        return Operation(
            false,
            "not-configured",
            $"Активные cookies для {CookieProviderIds.ToDisplayName(cookieProvider)} не настроены."
        );
    }

    private async Task CompleteVerifyAsync(
        CookieProvider cookieProvider,
        string source,
        CookieOperationResultDto result,
        long started,
        CancellationToken cancellationToken
    )
    {
        var state = FindState(runtime.GetSnapshot(), cookieProvider);

        await RecordEventAsync(
            source,
            "verify",
            cookieProvider,
            result.Outcome,
            result.Message,
            started,
            state.HasManagedJar ? state.Revision : null,
            cancellationToken
        );
        await NotifyOutcomeAsync(cookieProvider, result.Outcome, result.Message, cancellationToken);
    }

    private async Task RecordEventAsync(
        string source,
        string action,
        CookieProvider provider,
        string outcome,
        string message,
        long started,
        int? revision,
        CancellationToken cancellationToken
    )
    {
        if (events is null)
        {
            return;
        }

        var durationMs = (int)
            Math.Min(int.MaxValue, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        var level = outcome switch
        {
            "storage-unavailable" => "error",
            "invalid"
            or "rejected"
            or "verification-unavailable"
            or "conflict"
            or "not-configured"
            or "unavailable" => "warning",
            _ => "info",
        };

        try
        {
            await events.RecordAsync(
                new CookieEventEntry(
                    timeProvider.GetUtcNow(),
                    CookieProviderIds.ToSlug(provider),
                    source,
                    action,
                    outcome,
                    level,
                    CookieNotificationMessages.Sanitize(message),
                    durationMs,
                    revision
                ),
                cancellationToken
            );
        }
        catch (Exception exception)
        {
            logger?.LogWarning(
                exception,
                "Не удалось записать событие cookies {Source}/{Action}.",
                source,
                action
            );
        }
    }

    private async Task NotifyOutcomeAsync(
        CookieProvider provider,
        string outcome,
        string message,
        CancellationToken cancellationToken
    )
    {
        if (notifier is null)
        {
            return;
        }

        try
        {
            await notifier.HandleOutcomeAsync(provider, outcome, message, cancellationToken);
        }
        catch (Exception exception)
        {
            logger?.LogWarning(
                exception,
                "Не удалось обработать уведомление cookies для {Provider}.",
                CookieProviderIds.ToSlug(provider)
            );
        }
    }

    private async Task<CookieOperationResultDto> VerifyManagedAsync(
        CookieProvider cookieProvider,
        ManagedCookieProviderState state,
        string source,
        CancellationToken cancellationToken
    )
    {
        var slug = CookieProviderIds.ToSlug(cookieProvider);

        if (!state.IsDecryptable)
        {
            return Operation(
                false,
                "unavailable",
                "Сохранённые cookies не удалось расшифровать текущими ключами. Загрузите cookies заново."
            );
        }

        StoredManagedCookieJar? row;

        try
        {
            var rows = await store.LoadAllAsync(cancellationToken);
            row = rows.FirstOrDefault(item => item.Provider == cookieProvider);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            runtime.MarkDatabaseUnavailable();
            LogActivity(
                cookieProvider,
                "cookies-verified",
                BusinessActivityOutcome.Failed,
                BusinessActivityLevel.Error,
                $"не удалось прочитать cookies для проверки {CookieProviderIds.ToDisplayName(cookieProvider)}",
                exception
            );

            return Operation(false, "storage-unavailable", StorageUnavailableMessage);
        }

        if (row is null)
        {
            return Operation(false, "unavailable", "Сохранённые cookies не найдены.");
        }

        var plaintext = protector.Unprotect(cookieProvider, row.EncryptedPayload);

        if (plaintext is null)
        {
            return Operation(
                false,
                "unavailable",
                "Сохранённые cookies не удалось расшифровать текущими ключами. Загрузите cookies заново."
            );
        }

        var verification = await probe.ProbeAsync(cookieProvider, plaintext, cancellationToken);
        await RecordProbeStateAsync(
            cookieProvider,
            source,
            "active",
            verification,
            cancellationToken
        );
        var (outcome, succeeded, statusValue, message) = MapProbeOutcome(verification);
        var verifiedAt =
            verification.Outcome == CookieProbeOutcome.Verified
                ? timeProvider.GetUtcNow()
                : row.VerifiedAtUtc;

        try
        {
            var updated = await store.TryUpdateVerificationAsync(
                slug,
                row.Revision,
                statusValue,
                verification.Message,
                verifiedAt,
                cancellationToken
            );

            if (updated is null)
            {
                return Operation(
                    false,
                    "conflict",
                    "Cookies были изменены другим запросом. Обновите состояние и повторите."
                );
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            runtime.MarkDatabaseUnavailable();
            LogActivity(
                cookieProvider,
                "cookies-verified",
                BusinessActivityOutcome.Failed,
                BusinessActivityLevel.Error,
                $"не удалось сохранить результат проверки cookies для {CookieProviderIds.ToDisplayName(cookieProvider)}",
                exception
            );

            return Operation(false, "storage-unavailable", StorageUnavailableMessage);
        }

        try
        {
            await runtime.RefreshAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            LogActivity(
                cookieProvider,
                "cookies-verified",
                BusinessActivityOutcome.Failed,
                BusinessActivityLevel.Error,
                $"не удалось обновить состояние после проверки cookies для {CookieProviderIds.ToDisplayName(cookieProvider)}",
                exception
            );

            return Operation(
                false,
                "storage-unavailable",
                "Результат проверки сохранён, но состояние не обновлено."
            );
        }

        LogProbeActivity(cookieProvider, verification.Outcome);

        return Operation(succeeded, outcome, message);
    }

    private async Task<CookieOperationResultDto> VerifyEnvironmentAsync(
        CookieProvider cookieProvider,
        ManagedCookiesSnapshot snapshot,
        string source,
        CancellationToken cancellationToken
    )
    {
        var path = snapshot.EnvironmentCookiesFile;

        if (string.IsNullOrWhiteSpace(path))
        {
            return Operation(
                false,
                "not-configured",
                $"Активные cookies для {CookieProviderIds.ToDisplayName(cookieProvider)} не настроены."
            );
        }

        string text;

        try
        {
            var bytes = await ReadFileBoundedAsync(path, cancellationToken);

            if (bytes is null)
            {
                return Operation(
                    false,
                    "verification-unavailable",
                    "Резервный файл cookies отсутствует или превышает допустимый размер."
                );
            }

            text = StrictUtf8.GetString(bytes);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
            when (exception
                    is IOException
                        or UnauthorizedAccessException
                        or DecoderFallbackException
            )
        {
            return Operation(
                false,
                "verification-unavailable",
                "Не удалось прочитать резервный файл cookies."
            );
        }

        var verification = await probe.ProbeAsync(cookieProvider, text, cancellationToken);
        await RecordProbeStateAsync(
            cookieProvider,
            source,
            "active",
            verification,
            cancellationToken
        );
        var (outcome, succeeded, _, message) = MapProbeOutcome(verification);

        return Operation(succeeded, outcome, message);
    }

    private async Task RecordUserscriptVersionAsync(
        CookieProvider provider,
        string? loaderVersion,
        int? scriptRevision,
        CancellationToken cancellationToken
    )
    {
        if (
            userscriptStateStore is null
            || (string.IsNullOrWhiteSpace(loaderVersion) && scriptRevision is null)
        )
        {
            return;
        }

        try
        {
            await userscriptStateStore.RecordVersionAsync(
                provider,
                loaderVersion,
                scriptRevision,
                timeProvider.GetUtcNow(),
                cancellationToken
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger?.LogWarning(
                exception,
                "Не удалось сохранить версию userscript cookies для {Provider}.",
                CookieProviderIds.ToSlug(provider)
            );
        }
    }

    private async Task RecordSyncStateAsync(
        CookieProvider provider,
        CookieOperationResultDto result,
        int? cookieCount,
        IReadOnlyList<string> domains,
        int? comparedJarRevision,
        bool? matchesStoredJar,
        int? revision,
        CancellationToken cancellationToken
    )
    {
        if (userscriptStateStore is null)
        {
            return;
        }

        try
        {
            await userscriptStateStore.RecordSyncAsync(
                new CookieSyncAttempt(
                    provider,
                    timeProvider.GetUtcNow(),
                    result.Outcome,
                    SanitizeStateMessage(result.Message) ?? string.Empty,
                    cookieCount,
                    domains,
                    revision,
                    comparedJarRevision,
                    matchesStoredJar
                ),
                cancellationToken
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger?.LogWarning(
                exception,
                "Не удалось сохранить состояние синхронизации cookies для {Provider}.",
                CookieProviderIds.ToSlug(provider)
            );
        }
    }

    private async Task<(int? Revision, bool? Matches)> CompareWithStoredJarAsync(
        CookieProvider provider,
        string canonicalJar,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var rows = await store.LoadAllAsync(cancellationToken);
            var row = rows.FirstOrDefault(item => item.Provider == provider);

            if (row is null)
            {
                return (null, null);
            }

            var storedPlaintext = protector.Unprotect(provider, row.EncryptedPayload);

            if (storedPlaintext is null)
            {
                return (row.Revision, null);
            }

            return (
                row.Revision,
                string.Equals(storedPlaintext, canonicalJar, StringComparison.Ordinal)
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger?.LogWarning(
                exception,
                "Не удалось сравнить присланные cookies с сохранённым jar для {Provider}.",
                CookieProviderIds.ToSlug(provider)
            );

            return (null, null);
        }
    }

    private async Task RecordProbeStateAsync(
        CookieProvider provider,
        string source,
        string scope,
        CookieProbeResult probeResult,
        CancellationToken cancellationToken
    )
    {
        if (probeStateStore is null)
        {
            return;
        }

        var outcome = probeResult.Outcome switch
        {
            CookieProbeOutcome.Verified => "verified",
            CookieProbeOutcome.Rejected => "rejected",
            _ => "unavailable",
        };
        var failedTarget = probeResult.FailedTarget?.Trim();

        if (failedTarget is { Length: > 1024 })
        {
            failedTarget = failedTarget[..1024];
        }

        try
        {
            await probeStateStore.RecordAsync(
                new CookieProbeState(
                    provider,
                    timeProvider.GetUtcNow(),
                    source,
                    scope,
                    outcome,
                    probeResult.Stage,
                    string.IsNullOrWhiteSpace(failedTarget) ? null : failedTarget,
                    SanitizeStateMessage(probeResult.Message)
                ),
                cancellationToken
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger?.LogWarning(
                exception,
                "Не удалось сохранить результат проверки cookies для {Provider}.",
                CookieProviderIds.ToSlug(provider)
            );
        }
    }

    private static string? SanitizeStateMessage(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var sanitized = new string(
            value.Select(character => char.IsControl(character) ? ' ' : character).ToArray()
        ).Trim();

        if (sanitized.Length == 0)
        {
            return null;
        }

        return sanitized.Length <= 1000 ? sanitized : sanitized[..1000];
    }

    private CookieManagementStatusDto BuildStatus()
    {
        var snapshot = runtime.GetSnapshot();
        var providers = new List<CookieProviderStatusDto>();

        foreach (var provider in Enum.GetValues<CookieProvider>())
        {
            var state = FindState(snapshot, provider);
            var slug = CookieProviderIds.ToSlug(provider);
            var managedActive =
                state.HasManagedJar && state.IsDecryptable && snapshot.ActiveFileReady;
            string source;
            bool active;

            if (state.HasManagedJar)
            {
                source = managedActive ? "managed" : "unavailable";
                active = managedActive;
            }
            else if (!snapshot.HasManagedRows && snapshot.EnvironmentFallbackConfigured)
            {
                source = "environment";
                active = true;
            }
            else
            {
                source = "none";
                active = false;
            }

            var verificationStatus = state.VerificationStatus;
            var verificationMessage = state.VerificationMessage;

            if (state.HasManagedJar && !state.IsDecryptable)
            {
                verificationStatus = "unavailable";
                verificationMessage =
                    "Сохранённые cookies не удалось расшифровать текущими ключами. Загрузите cookies заново.";
            }

            providers.Add(
                new CookieProviderStatusDto(
                    slug,
                    state.HasManagedJar,
                    active,
                    source,
                    state.UpdatedAtUtc,
                    state.VerifiedAtUtc,
                    verificationStatus,
                    verificationMessage,
                    state.CookieCount,
                    state.Domains,
                    state.Revision,
                    snapshot.EnvironmentFallbackConfigured,
                    snapshot.ProbeTargetCounts.GetValueOrDefault(provider)
                )
            );
        }

        return new CookieManagementStatusDto(
            providers,
            snapshot.DatabaseAvailable,
            snapshot.DatabaseAvailable
                ? null
                : snapshot.DatabaseMessage ?? StorageUnavailableMessage
        );
    }

    private CookieOperationResultDto Operation(bool succeeded, string outcome, string message) =>
        new(succeeded, outcome, message, BuildStatus());

    private void LogActivity(
        CookieProvider provider,
        string action,
        BusinessActivityOutcome outcome,
        BusinessActivityLevel level,
        string summary,
        Exception? exception = null
    )
    {
        var activity = new BusinessActivity
        {
            Category = "youtube-cookies",
            Action = action,
            Outcome = outcome,
            Level = level,
            ActorType = "service",
            ActorDisplayName = "MARS.YouTube",
            SubjectType = "cookie-provider",
            SubjectId = CookieProviderIds.ToSlug(provider),
            Summary = summary,
        };

        if (exception is null)
        {
            businessActivity.Log(activity);
        }
        else
        {
            businessActivity.Log(activity, exception);
        }
    }

    private void LogProbeActivity(CookieProvider provider, CookieProbeOutcome outcome)
    {
        var (activityOutcome, level) = outcome switch
        {
            CookieProbeOutcome.Verified => (
                BusinessActivityOutcome.Succeeded,
                BusinessActivityLevel.Information
            ),
            CookieProbeOutcome.Rejected => (
                BusinessActivityOutcome.Rejected,
                BusinessActivityLevel.Information
            ),
            _ => (BusinessActivityOutcome.Failed, BusinessActivityLevel.Error),
        };

        LogActivity(
            provider,
            "cookies-verified",
            activityOutcome,
            level,
            $"проверил cookies для {CookieProviderIds.ToDisplayName(provider)}"
        );
    }

    private static (
        string Outcome,
        bool Succeeded,
        string StatusValue,
        string Message
    ) MapProbeOutcome(CookieProbeResult result) =>
        result.Outcome switch
        {
            CookieProbeOutcome.Verified => ("verified", true, "verified", result.Message),
            CookieProbeOutcome.Rejected => ("rejected", false, "rejected", result.Message),
            _ => ("verification-unavailable", false, "unavailable", result.Message),
        };

    private static CookieProvider ParseProvider(string provider) =>
        CookieProviderIds.TryParse(provider, out var parsed)
            ? parsed
            : throw new ArgumentException("Unknown cookie provider.", nameof(provider));

    private static ManagedCookieProviderState FindState(
        ManagedCookiesSnapshot snapshot,
        CookieProvider provider
    ) =>
        snapshot.Providers.FirstOrDefault(state => state.Provider == provider)
        ?? ManagedCookieProviderState.Empty(provider);

    private static async Task<(string? Text, string? Error)> ReadBoundedAsync(
        Stream content,
        CancellationToken cancellationToken
    )
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];

        while (true)
        {
            int read;

            try
            {
                read = await content.ReadAsync(chunk, cancellationToken);
            }
            catch (IOException)
            {
                return (null, "Не удалось прочитать тело запроса.");
            }

            if (read == 0)
            {
                break;
            }

            if (buffer.Length + read > NetscapeCookieJarConstants.MaxUploadBytes)
            {
                return (null, "Файл cookies превышает допустимый размер 256 КБ.");
            }

            buffer.Write(chunk, 0, read);
        }

        if (buffer.Length == 0)
        {
            return (null, "Файл cookies пуст.");
        }

        try
        {
            return (StrictUtf8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length), null);
        }
        catch (DecoderFallbackException)
        {
            return (null, "Файл cookies должен быть в кодировке UTF-8.");
        }
    }

    private static async Task<byte[]?> ReadFileBoundedAsync(
        string path,
        CancellationToken cancellationToken
    )
    {
        if (!File.Exists(path))
        {
            return null;
        }

        var info = new FileInfo(path);

        if (info.Length > NetscapeCookieJarConstants.MaxUploadBytes)
        {
            return null;
        }

        return await File.ReadAllBytesAsync(path, cancellationToken);
    }
}
