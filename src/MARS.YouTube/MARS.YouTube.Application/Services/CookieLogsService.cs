using System.Text.RegularExpressions;
using MARS.Shared.Constants.YouTube;
using MARS.Shared.Contracts.YouTube.Rest;
using MARS.Shared.Kernel;
using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using Microsoft.Extensions.Logging;

namespace MARS.YouTube.Application.Services;

/// <summary>
/// Чтение журнала cookies и валидация клиентских записей userscript.
/// </summary>
public sealed class CookieLogsService(
    ICookieEventStore store,
    ICookieEventRecorder events,
    TimeProvider timeProvider,
    ILogger<CookieLogsService> logger,
    ICookieUserscriptStateStore? userscriptStateStore = null
) : ICookieLogsService
{
    private const string StorageUnavailableMessage =
        "Хранилище журнала cookies недоступно. Повторите попытку позже.";
    private const string UserscriptStateUnavailableMessage =
        "Хранилище состояния userscript cookies недоступно. Повторите попытку позже.";
    private const string UnknownProviderMessage = "Неизвестный провайдер cookies.";
    private const int MaxLoaderVersionLength = 64;

    private static readonly Regex ActionPattern = new(
        "^[a-z][a-z0-9-]{0,63}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant
    );

    public async Task<OperationResult<IReadOnlyList<CookieEventDto>>> GetLogsAsync(
        string? provider,
        string? source,
        int? limit,
        CancellationToken cancellationToken
    )
    {
        string? providerSlug = null;

        if (!string.IsNullOrWhiteSpace(provider))
        {
            if (!CookieProviderIds.TryParse(provider, out var parsedProvider))
            {
                return OperationResult<IReadOnlyList<CookieEventDto>>.Fail(
                    "Неизвестный провайдер cookies."
                );
            }

            providerSlug = CookieProviderIds.ToSlug(parsedProvider);
        }

        string? normalizedSource = null;

        if (!string.IsNullOrWhiteSpace(source))
        {
            normalizedSource = source.Trim();

            if (normalizedSource.Length > 32)
            {
                return OperationResult<IReadOnlyList<CookieEventDto>>.Fail(
                    "Некорректный источник события cookies."
                );
            }
        }

        var normalizedLimit = limit is null or <= 0
            ? UserscriptPolicy.DefaultLogLimit
            : Math.Min(limit.Value, UserscriptPolicy.MaxLogLimit);

        try
        {
            var rows = await store.QueryAsync(
                providerSlug,
                normalizedSource,
                normalizedLimit,
                cancellationToken
            );

            return OperationResult<IReadOnlyList<CookieEventDto>>.Ok(
                rows.Select(row => new CookieEventDto(
                        row.Id,
                        row.OccurredAtUtc,
                        row.Provider,
                        row.Source,
                        row.Action,
                        row.Outcome,
                        row.Level,
                        row.Message,
                        row.DurationMs,
                        row.Revision
                    ))
                    .ToList()
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Не удалось прочитать журнал событий cookies.");
            return OperationResult<IReadOnlyList<CookieEventDto>>.Fail(StorageUnavailableMessage);
        }
    }

    public async Task<OperationResult> RecordClientLogAsync(
        CookieClientLogRequest? request,
        CancellationToken cancellationToken
    )
    {
        var validation = ValidateClientLog(request);

        if (validation.Error is not null)
        {
            return OperationResult.Fail(validation.Error);
        }

        var (provider, level, action, message, loaderVersion, scriptRevision) = validation.Value;
        var occurredAtUtc = timeProvider.GetUtcNow();

        if (provider is not null)
        {
            await UpdateUserscriptStateAsync(
                provider,
                level,
                action,
                message,
                loaderVersion,
                scriptRevision,
                occurredAtUtc,
                cancellationToken
            );
        }

        if (action == "heartbeat")
        {
            return OperationResult.Ok();
        }

        try
        {
            await events.RecordAsync(
                new CookieEventEntry(
                    occurredAtUtc,
                    provider,
                    "client",
                    action,
                    level switch
                    {
                        "error" => "failed",
                        "warning" => "warning",
                        _ => "recorded",
                    },
                    level,
                    message,
                    null,
                    null
                ),
                cancellationToken
            );
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "Не удалось записать клиентское событие cookies {Action}.",
                action
            );
        }

        return OperationResult.Ok();
    }

    public async Task<
        OperationResult<CookieUserscriptHeartbeatResultDto>
    > RecordUserscriptHeartbeatAsync(
        CookieUserscriptHeartbeatRequest? request,
        CancellationToken cancellationToken
    )
    {
        if (request is null)
        {
            return OperationResult<CookieUserscriptHeartbeatResultDto>.Fail(
                "Пустой heartbeat userscript."
            );
        }

        if (
            string.IsNullOrWhiteSpace(request.Provider)
            || !CookieProviderIds.TryParse(request.Provider, out var provider)
        )
        {
            return OperationResult<CookieUserscriptHeartbeatResultDto>.Fail(
                "Провайдер cookies обязателен и должен быть известен."
            );
        }

        if (userscriptStateStore is null)
        {
            return OperationResult<CookieUserscriptHeartbeatResultDto>.Ok(
                new CookieUserscriptHeartbeatResultDto(false)
            );
        }

        var loaderVersion = SanitizeLoaderVersion(request.LoaderVersion);
        var scriptRevision = request.ScriptRevision is >= 0 ? request.ScriptRevision : null;
        var seenAtUtc = timeProvider.GetUtcNow();

        try
        {
            await userscriptStateStore.RecordUserscriptHeartbeatAsync(
                provider,
                seenAtUtc,
                "heartbeat",
                loaderVersion,
                scriptRevision,
                request.Capabilities,
                cancellationToken
            );
            var states = await userscriptStateStore.GetAllAsync(cancellationToken);
            var state = states.FirstOrDefault(item => item.Provider == provider);

            return OperationResult<CookieUserscriptHeartbeatResultDto>.Ok(
                new CookieUserscriptHeartbeatResultDto(state?.SyncRequestPending == true)
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "Не удалось обработать heartbeat userscript cookies {Provider}.",
                CookieProviderIds.ToSlug(provider)
            );

            return OperationResult<CookieUserscriptHeartbeatResultDto>.Ok(
                new CookieUserscriptHeartbeatResultDto(false)
            );
        }
    }

    public async Task<OperationResult> RequestUserscriptSyncAsync(
        string provider,
        CancellationToken cancellationToken
    )
    {
        if (!CookieProviderIds.TryParse(provider, out var cookieProvider))
        {
            return OperationResult.Fail(UnknownProviderMessage);
        }

        return await RequestUserscriptCommandAsync(
            cookieProvider,
            "запрос синхронизации",
            (store, requestedAtUtc) =>
                store.RequestSyncAsync(cookieProvider, requestedAtUtc, cancellationToken),
            cancellationToken
        );
    }

    public async Task<OperationResult> RequestUserscriptPingAsync(
        string provider,
        CancellationToken cancellationToken
    )
    {
        if (!CookieProviderIds.TryParse(provider, out var cookieProvider))
        {
            return OperationResult.Fail(UnknownProviderMessage);
        }

        return await RequestUserscriptCommandAsync(
            cookieProvider,
            "запрос ping",
            (store, requestedAtUtc) =>
                store.RequestPingAsync(cookieProvider, requestedAtUtc, cancellationToken),
            cancellationToken
        );
    }

    private async Task<OperationResult> RequestUserscriptCommandAsync(
        CookieProvider provider,
        string commandName,
        Func<ICookieUserscriptStateStore, DateTimeOffset, Task> request,
        CancellationToken cancellationToken
    )
    {
        if (userscriptStateStore is null)
        {
            return OperationResult.Fail(UserscriptStateUnavailableMessage);
        }

        try
        {
            await request(userscriptStateStore, timeProvider.GetUtcNow());

            return OperationResult.Ok();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "Не удалось выполнить {Command} userscript cookies {Provider}.",
                commandName,
                CookieProviderIds.ToSlug(provider)
            );

            return OperationResult.Fail(UserscriptStateUnavailableMessage);
        }
    }

    private async Task UpdateUserscriptStateAsync(
        string providerSlug,
        string level,
        string action,
        string message,
        string? loaderVersion,
        int? scriptRevision,
        DateTimeOffset occurredAtUtc,
        CancellationToken cancellationToken
    )
    {
        if (
            userscriptStateStore is null
            || !CookieProviderIds.TryParse(providerSlug, out var provider)
        )
        {
            return;
        }

        try
        {
            if (action == "heartbeat")
            {
                await userscriptStateStore.RecordHeartbeatAsync(
                    provider,
                    occurredAtUtc,
                    action,
                    loaderVersion,
                    scriptRevision,
                    cancellationToken
                );
            }
            else
            {
                await userscriptStateStore.RecordClientLogAsync(
                    provider,
                    occurredAtUtc,
                    level,
                    action,
                    message,
                    loaderVersion,
                    scriptRevision,
                    cancellationToken
                );
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "Не удалось обновить состояние userscript cookies {Provider}/{Action}.",
                providerSlug,
                action
            );
        }
    }

    private static (
        string? Error,
        (
            string? Provider,
            string Level,
            string Action,
            string Message,
            string? LoaderVersion,
            int? ScriptRevision
        ) Value
    ) ValidateClientLog(CookieClientLogRequest? request)
    {
        if (request is null)
        {
            return ("Пустая запись клиентского журнала.", default);
        }

        string? providerSlug = null;

        if (!string.IsNullOrWhiteSpace(request.Provider))
        {
            if (!CookieProviderIds.TryParse(request.Provider, out var provider))
            {
                return ("Неизвестный провайдер cookies.", default);
            }

            providerSlug = CookieProviderIds.ToSlug(provider);
        }

        var level = request.Level?.Trim().ToLowerInvariant();

        if (level is not ("info" or "warning" or "error"))
        {
            return ("Уровень должен быть info, warning или error.", default);
        }

        var action = request.Action;

        if (string.IsNullOrEmpty(action) || !ActionPattern.IsMatch(action))
        {
            return ("Действие должно соответствовать ^[a-z][a-z0-9-]{0,63}$.", default);
        }

        var message = SanitizeMessage(request.Message);

        if (message is null)
        {
            return ("Сообщение не может быть пустым.", default);
        }

        var loaderVersion = SanitizeLoaderVersion(request.LoaderVersion);
        var scriptRevision = request.ScriptRevision is >= 0 ? request.ScriptRevision : null;

        return (null, (providerSlug, level, action, message, loaderVersion, scriptRevision));
    }

    private static string? SanitizeLoaderVersion(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var sanitized = new string(
            raw.Select(character => char.IsControl(character) ? ' ' : character).ToArray()
        ).Trim();

        if (sanitized.Length == 0)
        {
            return null;
        }

        return sanitized.Length <= MaxLoaderVersionLength
            ? sanitized
            : sanitized[..MaxLoaderVersionLength];
    }

    private static string? SanitizeMessage(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var sanitized = new string(
            raw.Select(character => char.IsControl(character) ? ' ' : character).ToArray()
        ).Trim();

        if (sanitized.Length == 0)
        {
            return null;
        }

        return sanitized.Length <= UserscriptPolicy.MaxClientLogMessageLength
            ? sanitized
            : sanitized[..UserscriptPolicy.MaxClientLogMessageLength];
    }
}
