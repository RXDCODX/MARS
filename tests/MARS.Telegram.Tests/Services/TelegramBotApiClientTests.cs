using System.Net;
using System.Text;
using System.Text.Json;
using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Host.Services.BotApi;
using Microsoft.Extensions.Options;

namespace MARS.Telegram.Tests.Services;

/// <summary>
/// Вызов Bot API <c>setMyCommands</c>. Сеть не нужна: HTTP-обработчик подменён, а
/// проверяются адрес, тело и разбор ответа.
/// </summary>
public class TelegramBotApiClientTests
{
    private static readonly CancellationToken CancellationToken = TestContext
        .Current
        .CancellationToken;

    [Fact]
    public async Task Публикует_Команды_В_SetMyCommands()
    {
        HttpRequestMessage? request = null;
        string? body = null;

        using var httpClient = new HttpClient(
            new StubHandler(
                async (sent, cancellationToken) =>
                {
                    request = sent;
                    body = await sent.Content!.ReadAsStringAsync(cancellationToken);

                    return Json(HttpStatusCode.OK, """{"ok":true,"result":true}""");
                }
            )
        );

        var client = CreateClient(httpClient, new TelegramConfiguration { BotToken = "42:token" });

        var result = await client.SetMyCommandsAsync(
            [new TelegramBotCommand("help", "Справка по командам")],
            CancellationToken
        );

        Assert.True(result.Ok);
        Assert.Null(result.Error);
        Assert.Equal(HttpMethod.Post, request!.Method);
        Assert.Equal(
            "https://api.telegram.org/bot42:token/setMyCommands",
            request.RequestUri!.AbsoluteUri
        );

        using var document = JsonDocument.Parse(body!);
        var command = document.RootElement.GetProperty("commands")[0];

        Assert.Equal("help", command.GetProperty("command").GetString());
        Assert.Equal("Справка по командам", command.GetProperty("description").GetString());
    }

    [Fact]
    public async Task Возвращает_Причину_Отказа_Telegram()
    {
        using var httpClient = new HttpClient(
            new StubHandler(
                (_, _) =>
                    Task.FromResult(
                        Json(
                            HttpStatusCode.BadRequest,
                            """{"ok":false,"error_code":400,"description":"Bad Request: BOT_COMMAND_INVALID"}"""
                        )
                    )
            )
        );

        var client = CreateClient(httpClient, new TelegramConfiguration { BotToken = "42:token" });

        var result = await client.SetMyCommandsAsync(
            [new TelegramBotCommand("help", "Справка по командам")],
            CancellationToken
        );

        Assert.False(result.Ok);
        Assert.Equal("Bad Request: BOT_COMMAND_INVALID", result.Error);
    }

    /// <summary>
    /// Прокси может ответить HTML-страницей: тело тогда не разбирается, и
    /// единственное, что объясняет отказ, — код ответа.
    /// </summary>
    [Fact]
    public async Task Сообщает_Код_Ответа_Когда_Тело_Не_Json()
    {
        using var httpClient = new HttpClient(
            new StubHandler(
                (_, _) =>
                    Task.FromResult(
                        new HttpResponseMessage(HttpStatusCode.BadGateway)
                        {
                            ReasonPhrase = "Bad Gateway",
                            Content = new StringContent("<html>proxy error</html>"),
                        }
                    )
            )
        );

        var client = CreateClient(httpClient, new TelegramConfiguration { BotToken = "42:token" });

        var result = await client.SetMyCommandsAsync(
            [new TelegramBotCommand("help", "Справка по командам")],
            CancellationToken
        );

        Assert.False(result.Ok);
        Assert.Contains("HTTP 502", result.Error, StringComparison.Ordinal);
        Assert.Contains("proxy error", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Не_Ходит_В_Сеть_Без_Токена()
    {
        var calls = 0;

        using var httpClient = new HttpClient(
            new StubHandler(
                (_, _) =>
                {
                    calls++;

                    return Task.FromResult(Json(HttpStatusCode.OK, """{"ok":true}"""));
                }
            )
        );

        var client = CreateClient(httpClient, new TelegramConfiguration());

        var result = await client.SetMyCommandsAsync(
            [new TelegramBotCommand("help", "Справка по командам")],
            CancellationToken
        );

        Assert.False(result.Ok);
        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task Использует_Настроенный_Адрес_BotApi()
    {
        HttpRequestMessage? request = null;

        using var httpClient = new HttpClient(
            new StubHandler(
                (sent, _) =>
                {
                    request = sent;

                    return Task.FromResult(Json(HttpStatusCode.OK, """{"ok":true}"""));
                }
            )
        );

        var client = CreateClient(
            httpClient,
            new TelegramConfiguration
            {
                BotToken = "42:token",
                BotApiBaseUrl = "http://telegram-bot-api:8081/",
            }
        );

        await client.SetMyCommandsAsync(
            [new TelegramBotCommand("help", "Справка по командам")],
            CancellationToken
        );

        Assert.Equal(
            "http://telegram-bot-api:8081/bot42:token/setMyCommands",
            request!.RequestUri!.AbsoluteUri
        );
    }

    private static TelegramBotApiClient CreateClient(
        HttpClient httpClient,
        TelegramConfiguration configuration
    ) => new(new StubHttpClientFactory(httpClient), Options.Create(configuration));

    private static HttpResponseMessage Json(HttpStatusCode statusCode, string json) =>
        new(statusCode) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private sealed class StubHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond
    ) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => respond(request, cancellationToken);
    }

    private sealed class StubHttpClientFactory(HttpClient httpClient) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => httpClient;
    }
}
