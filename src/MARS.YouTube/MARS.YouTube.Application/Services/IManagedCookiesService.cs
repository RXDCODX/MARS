using MARS.Shared.Contracts.YouTube.Rest;

namespace MARS.YouTube.Application.Services;

/// <summary>
/// Сценарии управления cookies YouTube и Яндекс.Музыки.
/// </summary>
public interface IManagedCookiesService
{
    Task<CookieManagementStatusDto> GetStatusAsync(CancellationToken cancellationToken);

    Task<CookieOperationResultDto> UploadAsync(
        string provider,
        Stream content,
        CancellationToken cancellationToken
    );

    Task<CookieOperationResultDto> SyncAsync(
        string provider,
        Stream content,
        string? loaderVersion,
        int? scriptRevision,
        CancellationToken cancellationToken
    );

    Task<CookieOperationResultDto> DeleteAsync(
        string provider,
        CancellationToken cancellationToken
    );

    Task<CookieOperationResultDto> VerifyAsync(
        string provider,
        CancellationToken cancellationToken
    );

    Task<CookieOperationResultDto> VerifyScheduledAsync(
        string provider,
        CancellationToken cancellationToken
    );
}
