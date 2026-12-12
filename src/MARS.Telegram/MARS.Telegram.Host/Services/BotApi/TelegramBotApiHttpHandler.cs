using System.Net;
using MARS.Telegram.Application.Configuration;

namespace MARS.Telegram.Host.Services.BotApi;

/// <summary>
/// HTTP-обработчик Bot API: в режиме <see cref="TelegramProxyMode.Http"/> запрос
/// идёт через тот же прокси, что и MTProto-клиент.
/// </summary>
/// <remarks>
/// Прямой доступ к api.telegram.org с машины владельца закрыт, поэтому без
/// прокси Bot API не ответит. MTProto-прокси для HTTPS не годится — он
/// разговаривает не по HTTP, и режим <see cref="TelegramProxyMode.MTProto"/>
/// оставляет клиенту системные настройки прокси.
/// </remarks>
public static class TelegramBotApiHttpHandler
{
    public static HttpMessageHandler Create(TelegramConfiguration configuration)
    {
        var handler = new HttpClientHandler();

        if (configuration.ProxyMode != TelegramProxyMode.Http)
        {
            return handler;
        }

        var server = (configuration.ProxyServer ?? string.Empty).Trim();

        if (server.Length == 0 || configuration.ProxyPort <= 0)
        {
            return handler;
        }

        var proxy = new WebProxy($"{server}:{configuration.ProxyPort}");

        if (!string.IsNullOrEmpty(configuration.ProxyUser))
        {
            proxy.Credentials = new NetworkCredential(
                configuration.ProxyUser,
                configuration.ProxyPassword
            );
        }

        handler.Proxy = proxy;
        handler.UseProxy = true;

        return handler;
    }
}
