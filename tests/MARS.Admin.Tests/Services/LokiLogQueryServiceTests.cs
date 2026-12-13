using System.Net;
using System.Text;
using System.Text.Json;
using MARS.Admin.Api.Services;
using MARS.Admin.Application.Services.Logging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Admin.Tests.Services;

/// <summary>
/// Разбор строк Loki. Alloy по умолчанию отдаёт OTLP-запись JSON-объектом, поэтому
/// панель активностей раньше показывала сырой JSON вместо текста сообщения.
/// Тесты идут через публичный QueryAsync и настоящий ответ /query_range.
/// </summary>
public class LokiLogQueryServiceTests
{
    [Fact]
    public async Task ProductionJsonLineIsRenderedAsText()
    {
        const string rawLine =
            """{"body":"[system] Бот подключён к Telegram и принимает обновления","severity":"Information","attributes":{"activity_actor_display_name":"system","activity_summary":"Бот подключён к Telegram и принимает обновления"},"resources":{"container":"twitch-core"},"instrumentation_scope":{"name":"MARS.Platform.Infrastructure.Observability.Logging.BusinessActivityLogger"}}""";
        var service = CreateService(BuildLokiResponse(rawLine));

        var logs = await service.QueryAsync(
            new ServiceLogQuery(),
            TestContext.Current.CancellationToken
        );

        var log = Assert.Single(logs);
        Assert.Equal("[system] Бот подключён к Telegram и принимает обновления", log.Message);
        Assert.Equal("system", log.ActorDisplayName);
        Assert.Equal(rawLine, log.RawMessage);
    }

    [Fact]
    public async Task PlainTextLineKeepsActorPrefixBehaviour()
    {
        var service = CreateService(BuildLokiResponse("[vasya] привет"));

        var logs = await service.QueryAsync(
            new ServiceLogQuery(),
            TestContext.Current.CancellationToken
        );

        var log = Assert.Single(logs);
        Assert.Equal("привет", log.Message);
        Assert.Equal("vasya", log.ActorDisplayName);
        Assert.Equal("[vasya] привет", log.RawMessage);
    }

    [Fact]
    public async Task JsonWithoutBodyFallsBackToActivitySummary()
    {
        var service = CreateService(
            BuildLokiResponse("""{"attributes":{"activity_summary":"Краткое описание"}}""")
        );

        var logs = await service.QueryAsync(
            new ServiceLogQuery(),
            TestContext.Current.CancellationToken
        );

        Assert.Equal("Краткое описание", Assert.Single(logs).Message);
    }

    [Fact]
    public async Task NonStringBodyFallsBackToActivitySummary()
    {
        var service = CreateService(
            BuildLokiResponse("""{"body":42,"attributes":{"activity_summary":"Из атрибута"}}""")
        );

        var logs = await service.QueryAsync(
            new ServiceLogQuery(),
            TestContext.Current.CancellationToken
        );

        Assert.Equal("Из атрибута", Assert.Single(logs).Message);
    }

    [Fact]
    public async Task BrokenJsonDoesNotThrowAndFallsBackToRawLine()
    {
        const string rawLine = """{"body":""";
        var service = CreateService(BuildLokiResponse(rawLine));

        var logs = await service.QueryAsync(
            new ServiceLogQuery(),
            TestContext.Current.CancellationToken
        );

        var log = Assert.Single(logs);
        Assert.Equal(rawLine, log.Message);
        Assert.Equal(rawLine, log.RawMessage);
    }

    [Fact]
    public async Task ActorAttributeWinsOverStreamLabel()
    {
        var response = BuildLokiResponse(
            """{"body":"Текст без префикса","attributes":{"activity_actor_display_name":"источник"}}""",
            new Dictionary<string, string> { ["activity_actor_display_name"] = "лейбл" }
        );
        var service = CreateService(response);

        var logs = await service.QueryAsync(
            new ServiceLogQuery(),
            TestContext.Current.CancellationToken
        );

        Assert.Equal("источник", Assert.Single(logs).ActorDisplayName);
    }

    [Fact]
    public async Task ActorFallsBackToStreamLabelWhenJsonHasNone()
    {
        var response = BuildLokiResponse(
            """{"body":"Текст без префикса"}""",
            new Dictionary<string, string> { ["activity_actor_display_name"] = "лейбл" }
        );
        var service = CreateService(response);

        var logs = await service.QueryAsync(
            new ServiceLogQuery(),
            TestContext.Current.CancellationToken
        );

        Assert.Equal("лейбл", Assert.Single(logs).ActorDisplayName);
    }

    private static LokiLogQueryService CreateService(string responseBody)
    {
        var handler = new StubHandler(responseBody);
        var httpClientFactory = new Mock<IHttpClientFactory>();
        httpClientFactory
            .Setup(instance => instance.CreateClient(It.IsAny<string>()))
            .Returns(() => new HttpClient(handler, disposeHandler: false));

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["Loki:Url"] = "http://loki:3100" }
            )
            .Build();

        return new LokiLogQueryService(
            httpClientFactory.Object,
            configuration,
            NullLogger<LokiLogQueryService>.Instance
        );
    }

    private static string BuildLokiResponse(
        string line,
        Dictionary<string, string>? streamLabels = null
    )
    {
        var response = new
        {
            status = "success",
            data = new
            {
                resultType = "streams",
                result = new[]
                {
                    new
                    {
                        stream = streamLabels
                            ?? new Dictionary<string, string> { ["container"] = "twitch-core" },
                        values = new[] { new[] { "1700000000000000000", line } },
                    },
                },
            },
        };

        return JsonSerializer.Serialize(response);
    }

    private sealed class StubHandler(string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) =>
            Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(body, Encoding.UTF8, "application/json"),
                }
            );
    }
}
