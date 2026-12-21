using MARS.Shared.Contracts.YouTube.Rest;
using MARS.Shared.Kernel;

namespace MARS.YouTube.Application.Services;

/// <summary>
/// Редактируемый userscript синхронизации cookies: ревизии, закрепление, откат и runtime.
/// </summary>
public interface ICookieUserscriptService
{
    Task<OperationResult<CookieUserscriptDocumentDto>> GetActiveAsync(
        CancellationToken cancellationToken
    );

    Task<OperationResult<CookieUserscriptDocumentDto>> SaveAsync(
        string? content,
        CancellationToken cancellationToken
    );

    Task<OperationResult<CookieUserscriptDocumentDto>> ResetAsync(
        CancellationToken cancellationToken
    );

    Task<OperationResult<IReadOnlyList<CookieUserscriptRevisionDto>>> ListRevisionsAsync(
        CancellationToken cancellationToken
    );

    Task<OperationResult<CookieUserscriptDocumentDto>> GetRevisionAsync(
        int revision,
        CancellationToken cancellationToken
    );

    Task<OperationResult<CookieUserscriptDocumentDto>> RestoreAsync(
        int revision,
        CancellationToken cancellationToken
    );

    Task<OperationResult<CookieUserscriptRevisionDto>> SetPinnedAsync(
        int revision,
        bool pinned,
        CancellationToken cancellationToken
    );

    Task<OperationResult<CookieUserscriptRuntimeDto>> GetRuntimeAsync(
        CancellationToken cancellationToken
    );
}
