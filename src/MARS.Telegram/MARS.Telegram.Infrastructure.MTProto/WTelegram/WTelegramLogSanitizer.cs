using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace MARS.Telegram.Infrastructure.MTProto.WTelegram;

/// <summary>
/// Приводит сообщения WTelegram к уровням Microsoft.Extensions.Logging и
/// вырезает из них секреты перед записью в общий журнал.
/// </summary>
internal static partial class WTelegramLogSanitizer
{
    /// <summary>
    /// WTelegram передаёт в <c>Helpers.Log</c> числовой уровень
    /// Microsoft.Extensions.Logging: 0..5 = Trace..Critical. Всё вне диапазона
    /// прижимается к краям, чтобы логгер не получил недопустимое значение.
    /// </summary>
    internal static LogLevel MapSeverity(int severity) =>
        (LogLevel)Math.Clamp(severity, (int)LogLevel.Trace, (int)LogLevel.Critical);

    /// <summary>
    /// Убирает телефонные номера, токены входа и учётные данные URL/заголовков.
    /// </summary>
    internal static string Redact(string? message)
    {
        if (string.IsNullOrEmpty(message))
        {
            return string.Empty;
        }

        var result = AuthorizationHeaderRegex().Replace(message, "${prefix}<redacted>");
        result = AuthorizationSchemeRegex().Replace(result, "${scheme} <redacted>");
        result = CredentialsInUrlRegex().Replace(result, "${scheme}://<credentials>@");
        result = LoginTokenRegex().Replace(result, "tg://login?token=<redacted>");
        result = SensitiveQueryRegex().Replace(result, "${prefix}<redacted>");
        result = PhoneNumberRegex().Replace(result, "<phone>");

        return result;
    }

    [GeneratedRegex(@"(?im)(?<prefix>\bauthorization\s*[:=]\s*)[^\r\n]+")]
    private static partial Regex AuthorizationHeaderRegex();

    [GeneratedRegex(@"(?i)\b(?<scheme>bearer|basic)\s+[A-Za-z0-9._~+/=-]+")]
    private static partial Regex AuthorizationSchemeRegex();

    [GeneratedRegex(@"(?i)(?<scheme>[a-z][a-z0-9+.-]*)://[^/\s@]+@")]
    private static partial Regex CredentialsInUrlRegex();

    [GeneratedRegex(@"(?i)tg://login\?token=[^&\s""'<>]+")]
    private static partial Regex LoginTokenRegex();

    [GeneratedRegex(
        @"(?i)(?<prefix>[?&](?:token|access_token|refresh_token|auth|api_key|key|secret|password|pass|signature|sig|hash|code)=)[^&#\s""'<>]+"
    )]
    private static partial Regex SensitiveQueryRegex();

    [GeneratedRegex(
        @"(?<![\w+])(?:\+\d[\d\s().-]{7,}\d|\d{10,15}|(?:7|8)[\s().-]*\d{3}[\s().-]*\d{3}[\s().-]*\d{2}[\s().-]*\d{2})(?!\w)"
    )]
    private static partial Regex PhoneNumberRegex();
}
