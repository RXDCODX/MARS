using System.Net;
using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Host.Services.BotApi;

namespace MARS.Telegram.Tests.Services;

/// <summary>
/// HTTP-обработчик Bot API: в режиме <see cref="TelegramProxyMode.Http"/> запрос
/// идёт через тот же прокси, что и MTProto-клиент.
/// </summary>
public class TelegramBotApiHttpHandlerTests
{
    [Fact]
    public void Без_Прокси_Оставляет_Системные_Настройки()
    {
        using var handler = (HttpClientHandler)
            TelegramBotApiHttpHandler.Create(new TelegramConfiguration());

        Assert.Null(handler.Proxy);
    }

    [Fact]
    public void В_Режиме_Http_Настраивает_Прокси()
    {
        using var handler = (HttpClientHandler)
            TelegramBotApiHttpHandler.Create(
                new TelegramConfiguration
                {
                    ProxyMode = TelegramProxyMode.Http,
                    ProxyServer = "egress-proxy",
                    ProxyPort = 7890,
                    ProxyUser = "mars",
                    ProxyPassword = "secret",
                }
            );

        var proxy = Assert.IsType<WebProxy>(handler.Proxy);

        Assert.Equal("egress-proxy", proxy.Address!.Host);
        Assert.Equal(7890, proxy.Address.Port);
        Assert.True(handler.UseProxy);
        Assert.NotNull(proxy.Credentials);
    }

    /// <summary>
    /// MTProto-прокси не говорит по HTTP, поэтому для Bot API он бесполезен:
    /// клиент остаётся на системных настройках, а не идёт в чужой протокол.
    /// </summary>
    [Fact]
    public void В_Режиме_MtProto_Https_Прокси_Не_Трогает()
    {
        using var handler = (HttpClientHandler)
            TelegramBotApiHttpHandler.Create(
                new TelegramConfiguration
                {
                    ProxyMode = TelegramProxyMode.MTProto,
                    ProxyServer = "91.132.196.12",
                    ProxyPort = 27443,
                }
            );

        Assert.Null(handler.Proxy);
    }

    [Fact]
    public void В_Режиме_Http_Без_Адреса_Оставляет_Системные_Настройки()
    {
        using var handler = (HttpClientHandler)
            TelegramBotApiHttpHandler.Create(
                new TelegramConfiguration
                {
                    ProxyMode = TelegramProxyMode.Http,
                    ProxyServer = "  ",
                    ProxyPort = 0,
                }
            );

        Assert.Null(handler.Proxy);
    }
}
