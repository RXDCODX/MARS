namespace MARS.YouTube.Application.Ports;

using MARS.YouTube.Application.Cookies;

/// <summary>
/// Уведомления о проблемах с cookies и сброс их состояния при успешной проверке.
/// </summary>
public interface ICookieNotifier
{
    Task HandleOutcomeAsync(
        CookieProvider provider,
        string outcome,
        string? message,
        CancellationToken cancellationToken
    );
}
