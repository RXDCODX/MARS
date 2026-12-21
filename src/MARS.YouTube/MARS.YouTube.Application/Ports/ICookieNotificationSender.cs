namespace MARS.YouTube.Application.Ports;

/// <summary>
/// Отправка текстового уведомления в чаты журнала Telegram.
/// </summary>
public interface ICookieNotificationSender
{
    Task<bool> SendAsync(
        IReadOnlyList<long> chatIds,
        string text,
        CancellationToken cancellationToken
    );
}
