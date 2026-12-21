using System.Text;
using MARS.Shared.Constants.YouTube;
using MARS.Shared.Contracts.YouTube.Rest;
using MARS.Shared.Kernel;
using MARS.Shared.Kernel.Observability;
using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using Microsoft.Extensions.Logging;

namespace MARS.YouTube.Application.Services;

/// <summary>
/// Ревизии редактируемого userscript синхронизации cookies.
/// </summary>
public sealed class CookieUserscriptService(
    ICookieUserscriptStore store,
    ICookieEventRecorder events,
    IBusinessActivityLogger businessActivity,
    TimeProvider timeProvider,
    ILogger<CookieUserscriptService> logger
) : ICookieUserscriptService
{
    private const string StorageUnavailableMessage =
        "Хранилище скрипта cookies недоступно. Повторите попытку позже.";

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private static readonly int DefaultBodySizeBytes = StrictUtf8.GetByteCount(
        UserscriptTemplateConstants.DefaultBody
    );

    public async Task<OperationResult<CookieUserscriptDocumentDto>> GetActiveAsync(
        CancellationToken cancellationToken
    )
    {
        try
        {
            var active = await store.GetActiveAsync(cancellationToken);
            return OperationResult<CookieUserscriptDocumentDto>.Ok(
                active is null ? BuiltinDocument() : MapDocument(active)
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Не удалось прочитать активный userscript cookies.");
            return OperationResult<CookieUserscriptDocumentDto>.Fail(StorageUnavailableMessage);
        }
    }

    public async Task<OperationResult<CookieUserscriptDocumentDto>> SaveAsync(
        string? content,
        CancellationToken cancellationToken
    )
    {
        var validation = ValidateContent(content);

        if (validation.Error is not null)
        {
            return OperationResult<CookieUserscriptDocumentDto>.Fail(validation.Error);
        }

        var saved = await CreateRevisionAsync(
            content!,
            validation.SizeBytes,
            "userscript-saved",
            "Сохранил userscript cookies",
            cancellationToken
        );

        return saved is null
            ? OperationResult<CookieUserscriptDocumentDto>.Fail(StorageUnavailableMessage)
            : OperationResult<CookieUserscriptDocumentDto>.Ok(MapDocument(saved));
    }

    public async Task<OperationResult<CookieUserscriptDocumentDto>> ResetAsync(
        CancellationToken cancellationToken
    )
    {
        var saved = await CreateRevisionAsync(
            UserscriptTemplateConstants.DefaultBody,
            DefaultBodySizeBytes,
            "userscript-reset",
            "Сбросил userscript cookies к встроенной версии",
            cancellationToken
        );

        return saved is null
            ? OperationResult<CookieUserscriptDocumentDto>.Fail(StorageUnavailableMessage)
            : OperationResult<CookieUserscriptDocumentDto>.Ok(MapDocument(saved));
    }

    public async Task<
        OperationResult<IReadOnlyList<CookieUserscriptRevisionDto>>
    > ListRevisionsAsync(CancellationToken cancellationToken)
    {
        try
        {
            var revisions = await store.ListVisibleAsync(
                UserscriptPolicy.MaxUnpinnedRevisions,
                cancellationToken
            );
            var activeRevision = revisions.Count == 0 ? 0 : revisions.Max(item => item.Revision);

            return OperationResult<IReadOnlyList<CookieUserscriptRevisionDto>>.Ok(
                revisions
                    .Select(item => new CookieUserscriptRevisionDto(
                        item.Revision,
                        item.IsPinned,
                        item.Revision == activeRevision,
                        item.SizeBytes,
                        item.CreatedAtUtc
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
            logger.LogWarning(exception, "Не удалось получить список ревизий userscript cookies.");
            return OperationResult<IReadOnlyList<CookieUserscriptRevisionDto>>.Fail(
                StorageUnavailableMessage
            );
        }
    }

    public async Task<OperationResult<CookieUserscriptDocumentDto>> GetRevisionAsync(
        int revision,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var found = await store.FindAsync(revision, cancellationToken);

            return found is null
                ? OperationResult<CookieUserscriptDocumentDto>.Fail(
                    MissingRevisionMessage(revision)
                )
                : OperationResult<CookieUserscriptDocumentDto>.Ok(MapDocument(found));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "Не удалось прочитать ревизию userscript cookies {Revision}.",
                revision
            );
            return OperationResult<CookieUserscriptDocumentDto>.Fail(StorageUnavailableMessage);
        }
    }

    public async Task<OperationResult<CookieUserscriptDocumentDto>> RestoreAsync(
        int revision,
        CancellationToken cancellationToken
    )
    {
        UserscriptRevision? source;

        try
        {
            source = await store.FindAsync(revision, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "Не удалось прочитать ревизию userscript cookies {Revision} для отката.",
                revision
            );
            return OperationResult<CookieUserscriptDocumentDto>.Fail(StorageUnavailableMessage);
        }

        if (source is null)
        {
            return OperationResult<CookieUserscriptDocumentDto>.Fail(
                MissingRevisionMessage(revision)
            );
        }

        var saved = await CreateRevisionAsync(
            source.Content,
            source.SizeBytes,
            "userscript-restored",
            $"Восстановил userscript cookies из ревизии {revision}",
            cancellationToken
        );

        return saved is null
            ? OperationResult<CookieUserscriptDocumentDto>.Fail(StorageUnavailableMessage)
            : OperationResult<CookieUserscriptDocumentDto>.Ok(MapDocument(saved));
    }

    public async Task<OperationResult<CookieUserscriptRevisionDto>> SetPinnedAsync(
        int revision,
        bool pinned,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var updated = await store.SetPinnedAsync(revision, pinned, cancellationToken);

            if (updated is null)
            {
                return OperationResult<CookieUserscriptRevisionDto>.Fail(
                    MissingRevisionMessage(revision)
                );
            }

            var active = await store.GetActiveAsync(cancellationToken);
            var action = pinned ? "userscript-pinned" : "userscript-unpinned";

            await RecordEventAsync(
                action,
                "succeeded",
                "info",
                pinned
                    ? $"Ревизия userscript {revision} закреплена."
                    : $"Ревизия userscript {revision} откреплена.",
                revision,
                cancellationToken
            );
            LogActivity(
                action,
                pinned
                    ? $"закрепил userscript cookies: ревизия {revision}"
                    : $"открепил userscript cookies: ревизия {revision}",
                revision
            );

            return OperationResult<CookieUserscriptRevisionDto>.Ok(
                new CookieUserscriptRevisionDto(
                    updated.Revision,
                    updated.IsPinned,
                    active?.Revision == updated.Revision,
                    updated.SizeBytes,
                    updated.CreatedAtUtc
                )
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
                "Не удалось изменить закрепление ревизии userscript cookies {Revision}.",
                revision
            );
            return OperationResult<CookieUserscriptRevisionDto>.Fail(StorageUnavailableMessage);
        }
    }

    public async Task<OperationResult<CookieUserscriptRuntimeDto>> GetRuntimeAsync(
        CancellationToken cancellationToken
    )
    {
        try
        {
            var active = await store.GetActiveAsync(cancellationToken);

            return OperationResult<CookieUserscriptRuntimeDto>.Ok(
                active is null
                    ? new CookieUserscriptRuntimeDto(
                        0,
                        UserscriptTemplateConstants.DefaultBody,
                        null
                    )
                    : new CookieUserscriptRuntimeDto(
                        active.Revision,
                        active.Content,
                        active.CreatedAtUtc
                    )
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Не удалось получить runtime userscript cookies.");
            return OperationResult<CookieUserscriptRuntimeDto>.Fail(StorageUnavailableMessage);
        }
    }

    private async Task<UserscriptRevision?> CreateRevisionAsync(
        string content,
        int sizeBytes,
        string action,
        string businessSummary,
        CancellationToken cancellationToken
    )
    {
        UserscriptRevisionCreateResult created;

        try
        {
            created = await store.CreateAsync(
                content,
                sizeBytes,
                timeProvider.GetUtcNow(),
                isPinned: false,
                UserscriptPolicy.MaxUnpinnedRevisions,
                cancellationToken
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Не удалось сохранить ревизию userscript cookies.");
            return null;
        }

        foreach (var pruned in created.Pruned)
        {
            await RecordEventAsync(
                "userscript-pruned",
                "succeeded",
                "info",
                $"Удалена старая ревизия userscript {pruned.Revision}.",
                pruned.Revision,
                cancellationToken
            );
            LogActivity(
                "userscript-pruned",
                $"удалил старую ревизию userscript cookies: {pruned.Revision}",
                pruned.Revision
            );
        }

        await RecordEventAsync(
            action,
            "succeeded",
            "info",
            $"{businessSummary}: ревизия {created.Created.Revision} ({created.Created.SizeBytes} байт).",
            created.Created.Revision,
            cancellationToken
        );
        LogActivity(
            action,
            $"{businessSummary}: ревизия {created.Created.Revision}",
            created.Created.Revision
        );

        return created.Created;
    }

    private async Task RecordEventAsync(
        string action,
        string outcome,
        string level,
        string message,
        int revision,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await events.RecordAsync(
                new CookieEventEntry(
                    timeProvider.GetUtcNow(),
                    null,
                    "script",
                    action,
                    outcome,
                    level,
                    message,
                    null,
                    revision
                ),
                cancellationToken
            );
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "Не удалось записать событие userscript cookies {Action}.",
                action
            );
        }
    }

    private void LogActivity(string action, string summary, int revision)
    {
        businessActivity.Log(
            new BusinessActivity
            {
                Category = "youtube-cookies",
                Action = action,
                Outcome = BusinessActivityOutcome.Succeeded,
                Level = BusinessActivityLevel.Information,
                ActorType = "service",
                ActorDisplayName = "MARS.YouTube",
                SubjectType = "userscript-revision",
                SubjectId = revision.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Summary = summary,
            }
        );
    }

    private static (string? Error, int SizeBytes) ValidateContent(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return ("Скрипт не может быть пустым.", 0);
        }

        try
        {
            var sizeBytes = StrictUtf8.GetByteCount(content);

            return sizeBytes > UserscriptPolicy.MaxBytes
                ? ("Размер скрипта превышает 128 КБ.", 0)
                : (null, sizeBytes);
        }
        catch (EncoderFallbackException)
        {
            return ("Скрипт должен быть в кодировке UTF-8.", 0);
        }
    }

    private static CookieUserscriptDocumentDto BuiltinDocument() =>
        new(0, UserscriptTemplateConstants.DefaultBody, true, false, null, DefaultBodySizeBytes);

    private static CookieUserscriptDocumentDto MapDocument(UserscriptRevision revision) =>
        new(
            revision.Revision,
            revision.Content,
            false,
            revision.IsPinned,
            revision.CreatedAtUtc,
            revision.SizeBytes
        );

    private static string MissingRevisionMessage(int revision) =>
        $"Ревизия скрипта {revision} не найдена.";
}
