using System.Net;

namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Тексты уведомлений Telegram о проблемах с cookies (без значений cookies).
/// </summary>
public static class CookieNotificationMessages
{
    private const int MaxDetailLength = 300;

    public static string Build(string providerDisplayName, string outcome, string? detail)
    {
        // Telegram парсит текст как HTML: плейсхолдеры sanitize (<cookies>, <proxy>, ...)
        // должны попасть в сообщение экранированными, иначе отправка отклоняется.
        var safeDetail = WebUtility.HtmlEncode(Sanitize(detail));

        return outcome switch
        {
            "rejected" => $"MARS: cookies для {providerDisplayName} отклонены проверкой. "
                + (safeDetail.Length > 0 ? safeDetail : "Cookies недействительны.")
                + "\nВойдите заново и синхронизируйте cookies через userscript MARS.",
            "verification-unavailable" =>
                $"MARS: не удалось проверить cookies для {providerDisplayName} 3 раза подряд. "
                    + (
                        safeDetail.Length > 0
                            ? safeDetail
                            : "Проверка недоступна: таймаут, сеть или yt-dlp."
                    )
                    + "\nПроверьте прокси и yt-dlp или повторно синхронизируйте cookies через userscript MARS.",
            _ => $"MARS: проблема с cookies для {providerDisplayName} ({outcome}). "
                + "Перезайдите и синхронизируйте cookies через userscript MARS.",
        };
    }

    public static string Sanitize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var sanitized = new string(
            value.Select(character => char.IsControl(character) ? ' ' : character).ToArray()
        ).Trim();

        return sanitized.Length <= MaxDetailLength ? sanitized : sanitized[..MaxDetailLength];
    }
}
