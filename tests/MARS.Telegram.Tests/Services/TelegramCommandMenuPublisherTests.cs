using System.Net;
using System.Text;
using System.Text.Json;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.CommandsCatalog;
using MARS.Shared.Contracts.Commands.Catalog;
using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Host.Services.BotApi;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace MARS.Telegram.Tests.Services;

/// <summary>
/// Связка «каталог MARS.Commands → Bot API»: что уходит в запрос и когда
/// публикация считается неудачной настолько, чтобы её повторить.
/// </summary>
public class TelegramCommandMenuPublisherTests
{
    private static readonly CancellationToken CancellationToken = TestContext
        .Current
        .CancellationToken;

    [Fact]
    public async Task Без_Токена_Ничего_Не_Публикует()
    {
        var requests = 0;
        var publisher = CreatePublisher(
            new TelegramConfiguration(),
            [Command("help", "Справка по командам")],
            _ => requests++
        );

        await publisher.PublishAsync(CancellationToken);

        Assert.Equal(0, requests);
    }

    [Fact]
    public async Task Публикует_Только_Пользовательские_Команды()
    {
        string? body = null;
        var publisher = CreatePublisher(
            new TelegramConfiguration { BotToken = "42:token" },
            [
                Command("Help", "Справка по командам"),
                Command("whitelist", "Пользователи PyroAlerts", isAdmin: true),
            ],
            captured => body = captured
        );

        await publisher.PublishAsync(CancellationToken);

        using var document = JsonDocument.Parse(body!);
        var commands = document.RootElement.GetProperty("commands");

        Assert.Equal(1, commands.GetArrayLength());
        Assert.Equal("help", commands[0].GetProperty("command").GetString());
    }

    /// <summary>
    /// Пустым списком Telegram очистил бы меню, а пустой каталог обычно означает,
    /// что MARS.Commands ещё не наполнил реестр: это повод повторить попытку.
    /// </summary>
    [Fact]
    public async Task Пустой_Каталог_Считается_Ошибкой()
    {
        var publisher = CreatePublisher(
            new TelegramConfiguration { BotToken = "42:token" },
            [],
            _ => { }
        );

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            publisher.PublishAsync(CancellationToken)
        );
    }

    [Fact]
    public async Task Отказ_BotApi_Пробрасывается_Ошибкой()
    {
        var publisher = CreatePublisher(
            new TelegramConfiguration { BotToken = "42:token" },
            [Command("help", "Справка по командам")],
            _ => { },
            HttpStatusCode.BadRequest,
            """{"ok":false,"error_code":400,"description":"Bad Request: BOT_COMMAND_INVALID"}"""
        );

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            publisher.PublishAsync(CancellationToken)
        );

        Assert.Contains("BOT_COMMAND_INVALID", exception.Message, StringComparison.Ordinal);
    }

    private static TelegramCommandMenuPublisher CreatePublisher(
        TelegramConfiguration configuration,
        TelegramCommand[] catalog,
        Action<string> onPublished,
        HttpStatusCode statusCode = HttpStatusCode.OK,
        string response = """{"ok":true,"result":true}"""
    )
    {
        var catalogApi = new Mock<ICommandsCatalogApi>();
        var catalogResponse = new TelegramCommandsResponse();
        catalogResponse.Commands.AddRange(catalog);

        catalogApi
            .Setup(api =>
                api.GetTelegramCommandsAsync(
                    It.IsAny<string>(),
                    It.IsAny<bool>(),
                    It.IsAny<IReadOnlyList<string>>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(catalogResponse);

        var grpcClient = new Mock<IMarsGrpcClient>();

        grpcClient.SetupGet(client => client.CommandsCatalog).Returns(catalogApi.Object);

        var httpClient = new HttpClient(
            new StubHandler(
                async (request, cancellationToken) =>
                {
                    var body = await request.Content!.ReadAsStringAsync(cancellationToken);
                    onPublished(body);

                    return new HttpResponseMessage(statusCode)
                    {
                        Content = new StringContent(response, Encoding.UTF8, "application/json"),
                    };
                }
            )
        );

        return new TelegramCommandMenuPublisher(
            grpcClient.Object,
            new TelegramBotApiClient(
                new StubHttpClientFactory(httpClient),
                Options.Create(configuration)
            ),
            Options.Create(configuration),
            NullLogger<TelegramCommandMenuPublisher>.Instance
        );
    }

    private static TelegramCommand Command(string name, string description, bool isAdmin = false) =>
        new()
        {
            Name = name,
            Description = description,
            IsAdmin = isAdmin,
        };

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
