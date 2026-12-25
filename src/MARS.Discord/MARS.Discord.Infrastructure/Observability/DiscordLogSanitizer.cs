using System.Net;
using System.Net.Http;
using DSharpPlus.Exceptions;

namespace MARS.Discord.Infrastructure.Observability;

/// <summary>
/// Безопасное описание ошибок Discord для журналов и бизнес-активностей.
/// Сообщения и URI DSharpPlus могут содержать interaction/bot token, поэтому
/// наружу уходят только тип исключения, HTTP-статус и код ошибки Discord.
/// </summary>
public static class DiscordLogSanitizer
{
    public static string Describe(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        var parts = new List<string>();
        for (
            var current = exception;
            current is not null && parts.Count < 4;
            current = current.InnerException
        )
        {
            var description = DescribeSingle(current);
            if (!parts.Contains(description, StringComparer.Ordinal))
            {
                parts.Add(description);
            }
        }

        return string.Join(" -> ", parts);
    }

    private static string DescribeSingle(Exception exception)
    {
        return exception switch
        {
            BadRequestException bad => WithCodes(bad, bad.Code),
            DiscordException discord => WithCodes(discord, 0),
            HttpRequestException { StatusCode: { } statusCode } =>
                $"{exception.GetType().Name} (http {(int)statusCode})",
            _ => exception.GetType().Name,
        };
    }

    private static string WithCodes(DiscordException exception, int discordCode)
    {
        var httpCode = (int)exception.Response.ResponseCode;
        var details = new List<string>();

        if (httpCode != 0)
        {
            details.Add($"http {httpCode}");
        }

        if (discordCode != 0)
        {
            details.Add($"discord code {discordCode}");
        }

        return details.Count == 0
            ? exception.GetType().Name
            : $"{exception.GetType().Name} ({string.Join(", ", details)})";
    }
}
