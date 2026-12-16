using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Reflection;
using System.Text;
using MARS.Gateway.Swagger;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace MARS.Gateway.Tests;

/// <summary>
/// Агрегатор Swagger шлюза: собирает спецификации сервисов и раздаёт их по
/// <c>/swagger/{service}/swagger.json</c>.
///
/// Спецификации отдаются настоящим HTTP-клиентом с подставленным обработчиком:
/// проверять здесь нечего, кроме того, что успешный ответ разбирается и попадает
/// в кэш, а неуспешный — нет.
/// </summary>
public class SwaggerAggregatorServiceTests
{
    private const string Spec = """
        {
          "openapi": "3.0.1",
          "info": { "title": "MARS.OBS", "version": "1.0" },
          "paths": {}
        }
        """;

    [Fact]
    public async Task SpecIsFetchedPerConfiguredServiceAndCached()
    {
        var endpoints = new ServiceEndpoints
        {
            OBS = "http://obs:8080/swagger/v1/swagger.json",
            TTS = "http://tts:8080/swagger/v1/swagger.json",
        };
        var aggregator = new SwaggerAggregatorService(
            ClientFactory(HttpStatusCode.OK, Spec),
            Options.Create(endpoints),
            NullLogger<SwaggerAggregatorService>.Instance
        );

        await StartAndStopAsync(aggregator, expectedCachedCount: aggregator.ServiceEndpoints.Count);

        // ServiceEndpoints заполнен значениями по умолчанию, поэтому проверяются
        // заданные сервисы, а не весь набор: иначе тест ломался бы от любого
        // нового сервиса в конфигурации.
        Assert.Contains("OBS", aggregator.CachedDocs.Keys);
        Assert.Contains("TTS", aggregator.CachedDocs.Keys);
        Assert.Equal("MARS.OBS", aggregator.CachedDocs["OBS"].Info.Title);
    }

    /// <summary>
    /// Документ хабов кэшируется отдельно от REST: генератор клиента берёт из
    /// него обёртки SignalR, и смешивать два документа нельзя.
    /// </summary>
    [Fact]
    public async Task HubsSpecIsCachedSeparately()
    {
        var endpoints = new ServiceEndpoints { OBS = "http://obs:8080" };
        var aggregator = new SwaggerAggregatorService(
            ClientFactory(HttpStatusCode.OK, Spec),
            Options.Create(endpoints),
            NullLogger<SwaggerAggregatorService>.Instance
        );

        await StartAndStopAsync(
            aggregator,
            hasHubs: true,
            expectedHubsCachedCount: aggregator.HubsEndpoints.Count
        );

        Assert.Contains("OBS", aggregator.CachedHubsDocs.Keys);
    }

    /// <summary>
    /// Хаб-документ есть не у каждого сервиса: 404 — норма и не должен
    /// появляться в кэше или считаться ошибкой обхода.
    /// </summary>
    [Fact]
    public async Task MissingHubsDocumentIsSkipped()
    {
        var endpoints = new ServiceEndpoints { OBS = "http://obs:8080" };
        var aggregator = new SwaggerAggregatorService(
            ClientFactory(HttpStatusCode.NotFound, string.Empty),
            Options.Create(endpoints),
            NullLogger<SwaggerAggregatorService>.Instance
        );

        await StartAndStopAsync(aggregator, hasHubs: false);

        Assert.Empty(aggregator.CachedHubsDocs);
    }

    /// <summary>
    /// Неуспешный ответ не должен ронять весь обход: иначе один упавший сервис
    /// убирал бы из UI все остальные.
    /// </summary>
    [Fact]
    public async Task FailedServiceDoesNotStopAggregation()
    {
        var endpoints = new ServiceEndpoints
        {
            OBS = "http://obs:8080/swagger/v1/swagger.json",
            TTS = "http://tts:8080/swagger/v1/swagger.json",
        };
        var aggregator = new SwaggerAggregatorService(
            ClientFactory(HttpStatusCode.ServiceUnavailable, string.Empty),
            Options.Create(endpoints),
            NullLogger<SwaggerAggregatorService>.Instance
        );

        await StartAndStopAsync(aggregator);

        Assert.Empty(aggregator.CachedDocs);
    }

    [Fact]
    public async Task UnparseableSpecIsNotCached()
    {
        var endpoints = new ServiceEndpoints { OBS = "http://obs:8080/swagger/v1/swagger.json" };
        var aggregator = new SwaggerAggregatorService(
            ClientFactory(HttpStatusCode.OK, "не json вовсе"),
            Options.Create(endpoints),
            NullLogger<SwaggerAggregatorService>.Instance
        );

        await StartAndStopAsync(aggregator);

        Assert.Empty(aggregator.CachedDocs);
    }

    [Fact]
    public void EndpointsComeFromConfiguration()
    {
        var aggregator = new SwaggerAggregatorService(
            ClientFactory(HttpStatusCode.OK, Spec),
            Options.Create(new ServiceEndpoints { OBS = "http://obs:8080/", TTS = string.Empty }),
            NullLogger<SwaggerAggregatorService>.Instance
        );

        var endpoints = aggregator.ServiceEndpoints;

        Assert.Contains("OBS", endpoints.Keys);
        Assert.DoesNotContain("TTS", endpoints.Keys);
    }

    /// <summary>
    /// Регистрация обязана отдавать один и тот же экземпляр сервиса и как
    /// singleton, и как фоновая задача: иначе UI читал бы кэш одного объекта, а
    /// наполнял бы другой.
    /// </summary>
    [Fact]
    public void RegistrationKeepsSingleInstanceForServiceAndHostedService()
    {
        using var provider = new ServiceCollection()
            .AddLogging()
            .AddSingleton(Options.Create(new ServiceEndpoints()))
            .AddHttpClient()
            .AddMarsSwaggerAggregator()
            .BuildServiceProvider();

        var hosted = provider.GetServices<IHostedService>();

        Assert.Single(hosted);
        Assert.Same(provider.GetRequiredService<SwaggerAggregatorService>(), hosted.Single());
    }

    /// <summary>
    /// Агрегатор подключается к шлюзу: без вызова UseMarsSwaggerAggregator в UI
    /// шлюза не было бы ни переключателя документов, ни ссылок на спецификации
    /// сервисов, и агрегация работала бы вхолостую.
    /// </summary>
    [Fact]
    public async Task AggregatorIsWiredIntoWebApplication()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddLogging();
        builder.Services.AddOptions<ServiceEndpoints>();
        builder.Services.AddHttpClient();
        builder.Services.AddMarsSwaggerAggregator();
        await using var app = builder.Build();

        app.UseMarsSwaggerAggregator();

        var routes = ((IEndpointRouteBuilder)app)
            .DataSources.SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>();

        Assert.Contains(
            routes,
            endpoint => endpoint.RoutePattern.RawText == "/swagger/{serviceName}/swagger.json"
        );
        Assert.Contains(
            routes,
            endpoint => endpoint.RoutePattern.RawText == "/swagger/{serviceName}/hubs.json"
        );
    }

    /// <summary>
    /// Сразу после релиза сервисы поднимаются не мгновенно: пока документ не
    /// получен, агрегатор обязан опрашивать их часто, не дожидаясь полного
    /// интервала обновления.
    /// </summary>
    [Fact]
    public async Task MissingSpecsAreRetriedBeforeRefreshInterval()
    {
        var aggregator = new SwaggerAggregatorService(
            ClientFactory(new FlakyHandler(failuresBeforeSuccess: 4, Spec)),
            Options.Create(ObsAndTts()),
            NullLogger<SwaggerAggregatorService>.Instance,
            refreshInterval: TimeSpan.FromMinutes(5),
            retryInterval: TimeSpan.FromMilliseconds(20)
        );

        await aggregator.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            await WaitUntilAsync(() =>
                aggregator.CachedDocs.Count == aggregator.ServiceEndpoints.Count
            );
        }
        finally
        {
            await aggregator.StopAsync(TestContext.Current.CancellationToken);
        }

        Assert.Equal(2, aggregator.CachedDocs.Count);
    }

    /// <summary>
    /// Когда все документы получены, частые повторы прекращаются: иначе
    /// агрегатор постоянно дёргал бы сервисы вместо ожидания интервала обновления.
    /// </summary>
    [Fact]
    public async Task NoRequestBurstWhenAllSpecsAreCached()
    {
        var handler = new CountingHandler(Spec);
        var aggregator = new SwaggerAggregatorService(
            ClientFactory(handler),
            Options.Create(ObsAndTts()),
            NullLogger<SwaggerAggregatorService>.Instance,
            refreshInterval: TimeSpan.FromSeconds(30),
            retryInterval: TimeSpan.FromMilliseconds(20)
        );

        await aggregator.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            await WaitUntilAsync(() =>
                aggregator.CachedDocs.Count == aggregator.ServiceEndpoints.Count
                && aggregator.CachedHubsDocs.Count == aggregator.HubsEndpoints.Count
            );

            var requestsAfterSuccess = handler.RequestCount;

            // В разы больше retryInterval: при ошибочном «незавершённом» состоянии
            // счётчик заметно вырос бы.
            await Task.Delay(TimeSpan.FromMilliseconds(200), TestContext.Current.CancellationToken);

            Assert.Equal(requestsAfterSuccess, handler.RequestCount);
        }
        finally
        {
            await aggregator.StopAsync(TestContext.Current.CancellationToken);
        }

        Assert.Equal(4, handler.RequestCount);
    }

    /// <summary>
    /// Постоянно упавший сервис не должен вечно держать агрегатор в быстром
    /// режиме: после исчерпания лимита попыток запросы идут только на обычном
    /// интервале обновления. На каждый документ каждого сконфигурированного
    /// сервиса приходится ровно пять запросов, дальше окно коротких повторов
    /// молчит.
    /// </summary>
    [Fact]
    public async Task PermanentlyFailingServiceIsNotRetriedInFastModeForever()
    {
        const int attemptsBeforeBackoff = 5;
        var handler = new CountingStatusHandler(HttpStatusCode.ServiceUnavailable, string.Empty);
        var aggregator = new SwaggerAggregatorService(
            ClientFactory(handler),
            Options.Create(new ServiceEndpoints { OBS = "http://obs:8080" }),
            NullLogger<SwaggerAggregatorService>.Instance,
            refreshInterval: TimeSpan.FromSeconds(30),
            retryInterval: TimeSpan.FromMilliseconds(20)
        );
        var expectedRequests = aggregator.ServiceEndpoints.Count * 2 * attemptsBeforeBackoff;

        await aggregator.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            await WaitUntilAsync(() => handler.RequestCount >= expectedRequests);

            // В разы больше retryInterval: без выхода из быстрого режима
            // счётчик успел бы заметно вырасти.
            await Task.Delay(TimeSpan.FromMilliseconds(200), TestContext.Current.CancellationToken);

            Assert.Equal(expectedRequests, handler.RequestCount);
        }
        finally
        {
            await aggregator.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// 404 на документ хабов — это норма на старте, но сервис может подключить
    /// хаб-сваггер позже. Тогда документ обязан закэшироваться на обычном
    /// обходе, а пометка «хабов нет» — сброситься, иначе hubs скрыты до
    /// перезапуска агрегатора.
    /// </summary>
    [Fact]
    public async Task HubsDocumentAppearingLaterIsCachedAndClearsUnavailableMark()
    {
        var handler = new HubsAppearHandler(notFoundTimes: 2);
        var aggregator = new SwaggerAggregatorService(
            ClientFactory(handler),
            Options.Create(new ServiceEndpoints { OBS = "http://obs:8080" }),
            NullLogger<SwaggerAggregatorService>.Instance,
            refreshInterval: TimeSpan.FromMilliseconds(50),
            retryInterval: TimeSpan.FromMilliseconds(20)
        );

        await aggregator.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            await WaitUntilAsync(() => aggregator.CachedHubsDocs.ContainsKey("OBS"));
        }
        finally
        {
            await aggregator.StopAsync(TestContext.Current.CancellationToken);
        }

        Assert.Contains("OBS", aggregator.CachedHubsDocs.Keys);
        Assert.False(IsHubsMarkedUnavailable(aggregator, "OBS"));
    }

    private static bool IsHubsMarkedUnavailable(SwaggerAggregatorService aggregator, string service)
    {
        var field = typeof(SwaggerAggregatorService).GetField(
            "_hubsUnavailable",
            BindingFlags.Instance | BindingFlags.NonPublic
        );
        var unavailable = Assert.IsType<ConcurrentDictionary<string, byte>>(
            field!.GetValue(aggregator)
        );

        return unavailable.ContainsKey(service);
    }

    private static ServiceEndpoints ObsAndTts() =>
        new()
        {
            TwitchCore = string.Empty,
            WaifuGacha = string.Empty,
            Shikimori = string.Empty,
            Settings = string.Empty,
            Telegram = string.Empty,
            Discord = string.Empty,
            Commands = string.Empty,
            SoundRequest = string.Empty,
            Alerts = string.Empty,
            Scoreboard = string.Empty,
            MediaStorage = string.Empty,
            Admin = string.Empty,
            Steam = string.Empty,
            Tekken = string.Empty,
            OBS = "http://obs:8080",
            TTS = "http://tts:8080",
        };

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var elapsed = Stopwatch.StartNew();

        while (!condition() && elapsed.Elapsed < TimeSpan.FromSeconds(5))
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.True(condition(), "Документы Swagger не появились в кэше за отведённое время");
    }

    private static IHttpClientFactory ClientFactory(HttpMessageHandler handler)
    {
        var factory = new Mock<IHttpClientFactory>();
        var client = new HttpClient(handler) { BaseAddress = null };
        factory.Setup(instance => instance.CreateClient(It.IsAny<string>())).Returns(client);
        return factory.Object;
    }

    private static IHttpClientFactory ClientFactory(HttpStatusCode status, string body) =>
        ClientFactory(new StubHandler(status, body));

    /// <summary>
    /// Отдаёт 404 первые <paramref name="failuresBeforeSuccess"/> запросов,
    /// имитируя сервис, который ещё не поднялся.
    /// </summary>
    private sealed class FlakyHandler(int failuresBeforeSuccess, string body) : HttpMessageHandler
    {
        private int _requests;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            var status =
                Interlocked.Increment(ref _requests) <= failuresBeforeSuccess
                    ? HttpStatusCode.NotFound
                    : HttpStatusCode.OK;

            return Task.FromResult(Response(status, body));
        }
    }

    private sealed class CountingHandler(string body) : HttpMessageHandler
    {
        private int _requests;

        public int RequestCount => Volatile.Read(ref _requests);

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            Interlocked.Increment(ref _requests);
            return Task.FromResult(Response(HttpStatusCode.OK, body));
        }
    }

    private sealed class CountingStatusHandler(HttpStatusCode status, string body)
        : HttpMessageHandler
    {
        private int _requests;

        public int RequestCount => Volatile.Read(ref _requests);

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            Interlocked.Increment(ref _requests);
            return Task.FromResult(Response(status, body));
        }
    }

    /// <summary>
    /// Отдаёт 404 на документ хабов первые <paramref name="notFoundTimes"/>
    /// запросов, затем — рабочий документ: так сервис ведёт себя, когда
    /// хаб-сваггер подключили уже после старта агрегатора.
    /// </summary>
    private sealed class HubsAppearHandler(int notFoundTimes) : HttpMessageHandler
    {
        private int _hubsRequests;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            if (request.RequestUri?.AbsolutePath.Contains("/swagger/hubs/") != true)
            {
                return Task.FromResult(Response(HttpStatusCode.OK, Spec));
            }

            var attempt = Interlocked.Increment(ref _hubsRequests);

            return Task.FromResult(
                attempt <= notFoundTimes
                    ? Response(HttpStatusCode.NotFound, string.Empty)
                    : Response(HttpStatusCode.OK, Spec)
            );
        }
    }

    private static HttpResponseMessage Response(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static async Task StartAndStopAsync(
        SwaggerAggregatorService aggregator,
        bool hasHubs = false,
        int? expectedCachedCount = null,
        int? expectedHubsCachedCount = null
    )
    {
        await aggregator.StartAsync(TestContext.Current.CancellationToken);

        // ExecuteAsync зациклен с паузой в пять минут, поэтому ждать его нельзя:
        // достаточно дождаться первого обхода и остановить сервис.
        var targetCount = expectedCachedCount ?? 1;
        for (var attempt = 0; attempt < 50 && aggregator.CachedDocs.Count < targetCount; attempt++)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }

        if (hasHubs)
        {
            var targetHubsCount = expectedHubsCachedCount ?? 1;
            for (
                var attempt = 0;
                attempt < 50 && aggregator.CachedHubsDocs.Count < targetHubsCount;
                attempt++
            )
            {
                await Task.Delay(20, TestContext.Current.CancellationToken);
            }
        }

        await aggregator.StopAsync(TestContext.Current.CancellationToken);
    }

    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => Task.FromResult(Response(status, body));
    }
}
