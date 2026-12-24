using MARS.Shared.Contracts.YouTube.Rest;
using MARS.Shared.Kernel;

namespace MARS.YouTube.Application.Services;

/// <summary>
/// Журнал событий cookies и приём клиентских записей userscript.
/// </summary>
public interface ICookieLogsService
{
    Task<OperationResult<IReadOnlyList<CookieEventDto>>> GetLogsAsync(
        string? provider,
        string? source,
        int? limit,
        CancellationToken cancellationToken
    );

    Task<OperationResult> RecordClientLogAsync(
        CookieClientLogRequest? request,
        CancellationToken cancellationToken
    );

    Task<OperationResult<CookieUserscriptHeartbeatResultDto>> RecordUserscriptHeartbeatAsync(
        CookieUserscriptHeartbeatRequest? request,
        CancellationToken cancellationToken
    );

    Task<OperationResult> RequestUserscriptSyncAsync(
        string provider,
        CancellationToken cancellationToken
    );

    Task<OperationResult> RequestUserscriptPingAsync(
        string provider,
        CancellationToken cancellationToken
    );
}
