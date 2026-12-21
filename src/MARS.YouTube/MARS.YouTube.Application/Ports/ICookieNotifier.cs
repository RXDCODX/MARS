using MARS.YouTube.Application.Cookies;

namespace MARS.YouTube.Application.Ports;

/// <summary>
/// Уведомления о нерабочих cookies при реальном получении трека.
/// </summary>
public interface ICookieNotifier
{
    /// <summary>
    /// Сбрасывает состояние уведомлений после успешного сохранения или проверки.
    /// Остальные исходы проверки Telegram не вызывают.
    /// </summary>
    Task HandleOutcomeAsync(
        CookieProvider provider,
        string outcome,
        string? message,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Уведомляет, что трек не удалось получить из-за недействительных cookies.
    /// </summary>
    Task NotifyTrackFailureAsync(
        CookieProvider provider,
        string? detail,
        CancellationToken cancellationToken
    );
}
