namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Настройки уведомлений о проблемах с cookies в Telegram.
/// </summary>
public sealed class CookieNotificationOptions
{
    public long[] LogChatIds { get; set; } = [];
}
