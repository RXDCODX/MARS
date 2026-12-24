using MARS.YouTube.Application.Cookies;

namespace MARS.YouTube.Application.Ports;

/// <summary>
/// Хранилище canary-целей проверки cookies: треков, на которых реальный вызов
/// yt-dlp падал из-за авторизации или preview-потока.
/// </summary>
public interface ICookieProbeTargetStore
{
    Task RecordFailureAsync(
        CookieProvider provider,
        string target,
        DateTimeOffset failedAtUtc,
        CancellationToken cancellationToken
    );

    Task<IReadOnlyList<CookieProbeTarget>> GetForProbeAsync(
        CookieProvider provider,
        int limit,
        CancellationToken cancellationToken
    );

    Task MarkCheckedAsync(
        CookieProvider provider,
        string target,
        DateTimeOffset checkedAtUtc,
        CancellationToken cancellationToken
    );

    Task RecordCheckResultAsync(
        CookieProvider provider,
        string target,
        DateTimeOffset checkedAtUtc,
        CookieProbeOutcome outcome,
        string? message,
        CancellationToken cancellationToken
    );

    Task<IReadOnlyList<CookieProbeTarget>> GetAllAsync(
        CookieProvider provider,
        CancellationToken cancellationToken
    );

    Task RemoveAsync(CookieProvider provider, string target, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<CookieProvider, int>> GetCountsAsync(
        CancellationToken cancellationToken
    );
}
