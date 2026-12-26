using MARS.Shared.Constants.YouTube;
using MARS.Shared.Contracts.YouTube.Rest;
using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using Microsoft.Extensions.Logging;

namespace MARS.YouTube.Application.Services;

/// <summary>
/// Собирает здоровье cookies по провайдерам из снимка runtime, состояния
/// userscript, последней пробы и canary-целей. Ошибки хранилищ дают частичный
/// ответ с <c>DatabaseAvailable=false</c>.
/// </summary>
public sealed class CookieHealthService(
    IManagedCookieRuntime runtime,
    ICookieUserscriptStateStore userscriptStateStore,
    ICookieProbeStateStore probeStateStore,
    ICookieProbeTargetStore probeTargetStore,
    ICookieUserscriptStore userscriptStore,
    TimeProvider timeProvider,
    ILogger<CookieHealthService>? logger = null
) : ICookieHealthService
{
    private const string DatabasePartialMessage =
        "Часть данных состояния cookies недоступна. Повторите попытку позже.";
    private const string DecryptUnavailableMessage =
        "Сохранённые cookies не удалось расшифровать текущими ключами. Загрузите cookies заново.";

    private static readonly TimeSpan UserscriptOnlineThreshold = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan JarFreshnessThreshold = TimeSpan.FromDays(7);
    private static readonly TimeSpan VerificationFreshnessThreshold = TimeSpan.FromHours(24);

    private const int MaxTracksReturned = 5;
    private const int MaxTextLength = 1000;

    public async Task<CookieHealthDto> GetHealthAsync(CancellationToken cancellationToken)
    {
        var snapshot = runtime.GetSnapshot();
        var now = timeProvider.GetUtcNow();
        var storesFailed = false;

        var userscriptStates = await LoadUserscriptStatesAsync(
            cancellationToken,
            () => storesFailed = true
        );
        var probeStates = await LoadProbeStatesAsync(cancellationToken, () => storesFailed = true);
        var targetsByProvider = await LoadTargetsAsync(
            cancellationToken,
            () => storesFailed = true
        );
        var activeScriptRevision = await LoadActiveScriptRevisionAsync(
            cancellationToken,
            () => storesFailed = true
        );

        var databaseAvailable = snapshot.DatabaseAvailable && !storesFailed;
        string? databaseMessage = null;

        if (!databaseAvailable)
        {
            databaseMessage = storesFailed
                ? DatabasePartialMessage
                : snapshot.DatabaseMessage ?? DatabasePartialMessage;
        }

        var providers = new List<CookieProviderHealthDto>();

        foreach (var provider in Enum.GetValues<CookieProvider>())
        {
            var backendState =
                snapshot.Providers.FirstOrDefault(item => item.Provider == provider)
                ?? ManagedCookieProviderState.Empty(provider);
            var userscriptState =
                userscriptStates.GetValueOrDefault(provider)
                ?? CookieUserscriptState.Empty(provider);
            var probeState = probeStates.GetValueOrDefault(provider);
            var targets = targetsByProvider.GetValueOrDefault(provider);

            providers.Add(
                BuildProviderHealth(
                    provider,
                    backendState,
                    snapshot,
                    userscriptState,
                    probeState,
                    targets,
                    activeScriptRevision,
                    now,
                    databaseAvailable,
                    storesFailed
                )
            );
        }

        return new CookieHealthDto([.. providers], databaseAvailable, databaseMessage);
    }

    private CookieProviderHealthDto BuildProviderHealth(
        CookieProvider provider,
        ManagedCookieProviderState state,
        ManagedCookiesSnapshot snapshot,
        CookieUserscriptState userscriptState,
        CookieProbeState? probeState,
        IReadOnlyList<CookieProbeTarget>? targets,
        int? activeScriptRevision,
        DateTimeOffset now,
        bool databaseAvailable,
        bool storesFailed
    )
    {
        var backend = BuildBackend(provider, state, snapshot);
        var userscript = BuildUserscript(
            userscriptState,
            activeScriptRevision,
            now,
            snapshot.DatabaseAvailable && !storesFailed
        );
        var lastSync = BuildLastSync(userscriptState, backend.Revision);
        var probe = BuildProbe(probeState);
        var tracks = BuildTracks(provider, targets, snapshot);

        var verdict = ResolveVerdict(
            backend,
            state,
            userscript,
            lastSync,
            userscriptState.LastSyncComparedJarRevision,
            snapshot,
            databaseAvailable,
            storesFailed,
            now
        );

        return new CookieProviderHealthDto(
            CookieProviderIds.ToSlug(provider),
            verdict.Code,
            verdict.Summary,
            verdict.ActionHint,
            userscript,
            backend,
            lastSync,
            probe,
            tracks
        );
    }

    private static CookieBackendHealthDto BuildBackend(
        CookieProvider provider,
        ManagedCookieProviderState state,
        ManagedCookiesSnapshot snapshot
    )
    {
        var managedActive = state.HasManagedJar && state.IsDecryptable && snapshot.ActiveFileReady;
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
            verificationMessage = DecryptUnavailableMessage;
        }

        return new CookieBackendHealthDto(
            state.HasManagedJar,
            active,
            source,
            snapshot.EnvironmentFallbackConfigured,
            state.CookieCount,
            state.Domains,
            state.Revision,
            state.UpdatedAtUtc,
            state.VerifiedAtUtc,
            verificationStatus,
            SanitizeText(verificationMessage)
        );
    }

    private static CookieUserscriptHealthDto BuildUserscript(
        CookieUserscriptState state,
        int? activeScriptRevision,
        DateTimeOffset now,
        bool databaseAvailable
    )
    {
        var lastSeenAt = state.LastSeenAtUtc;
        var isOnline =
            lastSeenAt is not null && now - lastSeenAt.Value <= UserscriptOnlineThreshold;
        var latestLoader = UserscriptTemplateConstants.LoaderVersion;
        var loaderOutdated =
            lastSeenAt is not null
            && !string.Equals(state.LoaderVersion, latestLoader, StringComparison.Ordinal);
        var lastClientLog = state.LastClientLogAtUtc is not null
            ? new CookieClientLogHealthDto(
                state.LastClientLogAtUtc.Value,
                state.LastClientLogLevel ?? string.Empty,
                state.LastClientLogAction ?? string.Empty,
                SanitizeText(state.LastClientLogMessage) ?? string.Empty
            )
            : null;
        var capabilities = state.CapabilitiesUpdatedAtUtc is not null
            ? UserscriptCapabilityConstants
                .All.Select(key => new CookieUserscriptCapabilityDto(
                    key,
                    state.Capabilities?.Contains(key, StringComparer.Ordinal) == true
                ))
                .ToList()
            : null;

        return new CookieUserscriptHealthDto(
            lastSeenAt,
            state.LastSeenKind,
            isOnline,
            state.LoaderVersion,
            latestLoader,
            loaderOutdated,
            state.ScriptRevision,
            databaseAvailable ? activeScriptRevision : null,
            lastClientLog,
            capabilities,
            state.SyncRequestPending,
            state.PingRequestPending
        );
    }

    private static CookieSyncHealthDto? BuildLastSync(
        CookieUserscriptState state,
        int currentBackendRevision
    )
    {
        if (state.LastSyncAtUtc is null)
        {
            return null;
        }

        var matchesStoredJar = state.LastSyncMatchesJar;

        if (
            matchesStoredJar is not null
            && state.LastSyncComparedJarRevision is not null
            && currentBackendRevision != state.LastSyncComparedJarRevision.Value
        )
        {
            matchesStoredJar = null;
        }

        return new CookieSyncHealthDto(
            state.LastSyncAtUtc.Value,
            state.LastSyncOutcome ?? "unknown",
            SanitizeText(state.LastSyncMessage) ?? string.Empty,
            state.LastSyncCookieCount,
            state.LastSyncDomains,
            state.LastSyncRevision,
            matchesStoredJar
        );
    }

    private static CookieProbeHealthDto BuildProbe(CookieProbeState? state)
    {
        if (state is null)
        {
            return new CookieProbeHealthDto(null, null, null, null, null, null, null);
        }

        return new CookieProbeHealthDto(
            state.ProbedAtUtc,
            state.Source,
            state.Scope,
            state.Outcome,
            FormatStage(state.Stage),
            state.FailedTarget is null
                ? null
                : CookieProbeTargetFormatter.Format(state.FailedTarget),
            SanitizeText(state.Message)
        );
    }

    private static CookieTracksHealthDto BuildTracks(
        CookieProvider provider,
        IReadOnlyList<CookieProbeTarget>? targets,
        ManagedCookiesSnapshot snapshot
    )
    {
        if (targets is null)
        {
            return new CookieTracksHealthDto(
                snapshot.ProbeTargetCounts.GetValueOrDefault(provider),
                []
            );
        }

        var failing = targets
            .Where(item =>
                item.LastCheckedOutcome
                    is CookieProbeOutcome.Rejected
                        or CookieProbeOutcome.Unavailable
            )
            .OrderByDescending(item => item.LastCheckedAtUtc ?? DateTimeOffset.MinValue)
            .ThenByDescending(item => item.LastFailedAtUtc)
            .ThenBy(item => item.Target, StringComparer.Ordinal);
        var rest = targets
            .Where(item =>
                item.LastCheckedOutcome
                    is not (CookieProbeOutcome.Rejected or CookieProbeOutcome.Unavailable)
            )
            .OrderByDescending(item => item.LastFailedAtUtc)
            .ThenBy(item => item.Target, StringComparer.Ordinal);

        var items = failing
            .Concat(rest)
            .Take(MaxTracksReturned)
            .Select(item =>
            {
                var formatted = CookieProbeTargetFormatter.Format(item.Target);

                return new CookieProbeTargetHealthDto(
                    formatted.Label,
                    formatted.SafeUrl,
                    item.FailureCount,
                    item.FirstFailedAtUtc,
                    item.LastFailedAtUtc,
                    item.LastCheckedAtUtc,
                    FormatOutcome(item.LastCheckedOutcome),
                    SanitizeText(item.LastCheckedMessage)
                );
            })
            .ToList();

        return new CookieTracksHealthDto(targets.Count, items);
    }

    private static HealthVerdict ResolveVerdict(
        CookieBackendHealthDto backend,
        ManagedCookieProviderState state,
        CookieUserscriptHealthDto userscript,
        CookieSyncHealthDto? lastSync,
        int? lastSyncComparedJarRevision,
        ManagedCookiesSnapshot snapshot,
        bool databaseAvailable,
        bool storesFailed,
        DateTimeOffset now
    )
    {
        var lastKnownGoodAt = LatestKnownGoodTime(backend);
        var jarChangedAfterSync =
            backend.Configured
            && lastSyncComparedJarRevision is not null
            && backend.Revision != lastSyncComparedJarRevision.Value;
        var freshSync =
            lastSync is not null
            && !jarChangedAfterSync
            && (lastKnownGoodAt is null || lastSync.OccurredAtUtc >= lastKnownGoodAt.Value);
        var managedConfigured = backend.Configured;
        var environmentFallbackActive = string.Equals(
            backend.Source,
            "environment",
            StringComparison.Ordinal
        );
        var syncOutcome = lastSync?.Outcome?.ToLowerInvariant();

        if (freshSync && syncOutcome == "rejected")
        {
            return new HealthVerdict(
                "rejected",
                "Cookies отклонены: присланные cookies отклонены проверкой. Сохранённый набор cookies не обновлён.",
                "Войдите в сервис в браузере с установленным userscript MARS и дождитесь новой синхронизации cookies."
            );
        }

        if (managedConfigured && backend.VerificationStatus == "rejected")
        {
            var detail = string.IsNullOrWhiteSpace(backend.VerificationMessage)
                ? "Сохранённые cookies не прошли проверку."
                : backend.VerificationMessage!;

            return new HealthVerdict(
                "rejected",
                "Cookies отклонены: " + detail,
                "Загрузите новые cookies вручную или войдите в сервис в браузере с userscript MARS."
            );
        }

        if (freshSync && syncOutcome == "verification-unavailable")
        {
            return new HealthVerdict(
                "verification_unavailable",
                "Проверка недоступна: не удалось проверить присланные cookies. Сохранённый набор cookies не обновлён.",
                "Повторите синхронизацию позже; сохранённые cookies не отключены."
            );
        }

        if (managedConfigured && state.IsDecryptable && backend.VerificationStatus == "unavailable")
        {
            return new HealthVerdict(
                "verification_unavailable",
                "Проверка недоступна: не удалось проверить сохранённые cookies. Cookies не отключены.",
                "Повторите проверку позже; при повторной ошибке загрузите cookies заново."
            );
        }

        if (managedConfigured && !state.IsDecryptable)
        {
            return new HealthVerdict(
                "unavailable",
                "Cookies недоступны: " + DecryptUnavailableMessage,
                "Загрузите cookies заново."
            );
        }

        if (managedConfigured && !backend.Active)
        {
            return new HealthVerdict(
                "unavailable",
                "Cookies недоступны: сохранённый набор cookies не активирован.",
                "Проверьте журнал и повторите загрузку cookies."
            );
        }

        if (!managedConfigured && !environmentFallbackActive && !databaseAvailable)
        {
            return new HealthVerdict(
                "unavailable",
                "Cookies недоступны: хранилище состояния cookies недоступно, резервный файл не используется.",
                "Повторите попытку позже или загрузите cookies после восстановления хранилища."
            );
        }

        if (!managedConfigured && !environmentFallbackActive)
        {
            return new HealthVerdict(
                "not_configured",
                backend.EnvironmentFallbackConfigured
                    ? "Не настроено: cookies провайдера не загружены; резервный файл не используется при сохранённых managed-cookies другого провайдера."
                    : "Не настроено: cookies не загружены и резервный файл не задан.",
                "Загрузите cookies вручную или через userscript MARS."
            );
        }

        if (managedConfigured)
        {
            var attention = ResolveAttention(
                state,
                userscript,
                lastSync,
                freshSync,
                databaseAvailable,
                storesFailed,
                now
            );

            if (attention is not null)
            {
                return attention;
            }
        }

        if (!managedConfigured && environmentFallbackActive)
        {
            return new HealthVerdict(
                "environment_fallback",
                "Резервный файл: используются cookies из резервного файла YouTube__CookiesFile.",
                null
            );
        }

        return new HealthVerdict("ok", "Работает: cookies сохранены и проверены.", null);
    }

    private static HealthVerdict? ResolveAttention(
        ManagedCookieProviderState state,
        CookieUserscriptHealthDto userscript,
        CookieSyncHealthDto? lastSync,
        bool freshSync,
        bool databaseAvailable,
        bool storesFailed,
        DateTimeOffset now
    )
    {
        if (!databaseAvailable)
        {
            return new HealthVerdict(
                "attention",
                storesFailed
                    ? "Требует внимания: часть данных состояния cookies недоступна."
                    : "Требует внимания: хранилище cookies недоступно, проверка актуальности ограничена.",
                "Повторите попытку позже; активные cookies продолжают использоваться."
            );
        }

        if (
            freshSync
            && lastSync is not null
            && !IsHealthySyncOutcome(lastSync.Outcome)
            && lastSync.Outcome != "rejected"
            && lastSync.Outcome != "verification-unavailable"
        )
        {
            return new HealthVerdict(
                "attention",
                "Требует внимания: последняя синхронизация cookies завершилась с ошибкой. "
                    + lastSync.Message,
                "Проверьте userscript MARS и повторите синхронизацию cookies."
            );
        }

        if (freshSync && lastSync?.MatchesStoredJar == false)
        {
            return new HealthVerdict(
                "attention",
                "Требует внимания: присланные userscript cookies отличаются от сохранённых на сервере.",
                "Выполните синхронизацию ещё раз или загрузите cookies вручную."
            );
        }

        var revisionMismatch =
            userscript.ScriptRevision is not null
            && userscript.ActiveScriptRevision is not null
            && userscript.ScriptRevision != userscript.ActiveScriptRevision;

        if (userscript.LastSeenAtUtc is not null && (userscript.LoaderOutdated || revisionMismatch))
        {
            var details = new List<string>();

            if (userscript.LoaderOutdated)
            {
                details.Add(
                    $"версия userscript {userscript.LoaderVersion ?? "неизвестна"} вместо {userscript.LatestLoaderVersion}"
                );
            }

            if (revisionMismatch)
            {
                details.Add(
                    $"ревизия скрипта {userscript.ScriptRevision} вместо {userscript.ActiveScriptRevision}"
                );
            }

            return new HealthVerdict(
                "attention",
                "Требует внимания: userscript устарел (" + string.Join("; ", details) + ").",
                "Обновите userscript в Tampermonkey/Violentmonkey (автообновление по @updateURL или вручную со страницы /media-cookies), чтобы загрузить актуальную версию."
            );
        }

        if (
            userscript.Capabilities is not null
            && UserscriptCapabilityConstants.Required.Any(required =>
                !userscript.Capabilities.Any(item =>
                    item.Available && string.Equals(item.Key, required, StringComparison.Ordinal)
                )
            )
        )
        {
            var missing = UserscriptCapabilityConstants
                .Required.Where(required =>
                    !userscript.Capabilities.Any(item =>
                        item.Available
                        && string.Equals(item.Key, required, StringComparison.Ordinal)
                    )
                )
                .ToList();

            return new HealthVerdict(
                "capabilities-missing",
                "Userscript не получил нужные права: " + string.Join(", ", missing) + ".",
                "Переустановите или обновите userscript MARS и разрешите недостающие права в менеджере скриптов."
            );
        }

        if (
            string.Equals(
                userscript.LastClientLog?.Level,
                "error",
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return new HealthVerdict(
                "attention",
                "Требует внимания: userscript сообщил об ошибке — "
                    + userscript.LastClientLog!.Message,
                "Проверьте журнал cookies и доступность GM_cookie в браузере."
            );
        }

        if (state.UpdatedAtUtc is null || now - state.UpdatedAtUtc.Value > JarFreshnessThreshold)
        {
            return new HealthVerdict(
                "attention",
                "Требует внимания: сохранённые cookies не обновлялись более 7 дней.",
                "Войдите в сервис в браузере с userscript MARS или загрузите свежие cookies."
            );
        }

        var verificationStale =
            state.VerificationStatus != "verified"
            || state.VerifiedAtUtc is null
            || now - state.VerifiedAtUtc.Value > VerificationFreshnessThreshold;

        if (verificationStale)
        {
            return new HealthVerdict(
                "attention",
                state.VerifiedAtUtc is null
                    ? "Требует внимания: сохранённые cookies ещё не проверялись."
                    : "Требует внимания: последняя успешная проверка cookies была более 24 часов назад.",
                "Запустите проверку cookies или дождитесь плановой проверки."
            );
        }

        return null;
    }

    private static bool IsHealthySyncOutcome(string outcome) => outcome is "saved" or "verified";

    private static DateTimeOffset? LatestKnownGoodTime(CookieBackendHealthDto backend)
    {
        if (!backend.Configured)
        {
            return null;
        }

        var updated = backend.UpdatedAtUtc;
        var verified = backend.VerificationStatus == "verified" ? backend.VerifiedAtUtc : null;

        if (updated is null)
        {
            return verified;
        }

        if (verified is null)
        {
            return updated;
        }

        return updated.Value >= verified.Value ? updated.Value : verified.Value;
    }

    private async Task<Dictionary<CookieProvider, CookieUserscriptState>> LoadUserscriptStatesAsync(
        CancellationToken cancellationToken,
        Action markFailed
    )
    {
        try
        {
            var rows = await userscriptStateStore.GetAllAsync(cancellationToken);

            return rows.ToDictionary(item => item.Provider);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger?.LogWarning(
                exception,
                "Не удалось прочитать состояние userscript cookies для панели здоровья."
            );
            markFailed();

            return [];
        }
    }

    private async Task<Dictionary<CookieProvider, CookieProbeState>> LoadProbeStatesAsync(
        CancellationToken cancellationToken,
        Action markFailed
    )
    {
        try
        {
            var rows = await probeStateStore.GetAllAsync(cancellationToken);

            return rows.ToDictionary(item => item.Provider);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger?.LogWarning(
                exception,
                "Не удалось прочитать состояние проверки cookies для панели здоровья."
            );
            markFailed();

            return [];
        }
    }

    private async Task<
        Dictionary<CookieProvider, IReadOnlyList<CookieProbeTarget>>
    > LoadTargetsAsync(CancellationToken cancellationToken, Action markFailed)
    {
        var result = new Dictionary<CookieProvider, IReadOnlyList<CookieProbeTarget>>();

        foreach (var provider in Enum.GetValues<CookieProvider>())
        {
            try
            {
                result[provider] = await probeTargetStore.GetAllAsync(provider, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger?.LogWarning(
                    exception,
                    "Не удалось прочитать canary-цели cookies для провайдера {Provider}.",
                    CookieProviderIds.ToSlug(provider)
                );
                markFailed();
            }
        }

        return result;
    }

    private async Task<int?> LoadActiveScriptRevisionAsync(
        CancellationToken cancellationToken,
        Action markFailed
    )
    {
        try
        {
            var active = await userscriptStore.GetActiveAsync(cancellationToken);

            return active?.Revision ?? 0;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger?.LogWarning(
                exception,
                "Не удалось прочитать активную ревизию userscript cookies."
            );
            markFailed();

            return null;
        }
    }

    private static string? FormatStage(CookieProbeStage? stage) =>
        stage switch
        {
            CookieProbeStage.Precheck => "precheck",
            CookieProbeStage.Reference => "reference",
            CookieProbeStage.Canary => "canary",
            _ => null,
        };

    private static string? FormatOutcome(CookieProbeOutcome? outcome) =>
        outcome switch
        {
            CookieProbeOutcome.Verified => "verified",
            CookieProbeOutcome.Rejected => "rejected",
            CookieProbeOutcome.Unavailable => "unavailable",
            _ => null,
        };

    private static string? SanitizeText(string? value)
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

        return sanitized.Length <= MaxTextLength ? sanitized : sanitized[..MaxTextLength];
    }

    private sealed record HealthVerdict(string Code, string Summary, string? ActionHint);
}
