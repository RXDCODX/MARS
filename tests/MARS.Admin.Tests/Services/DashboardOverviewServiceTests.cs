using System.Net;
using System.Text;
using System.Text.Json;
using MARS.Admin.Api.Services;
using MARS.Admin.Application.Services.ServiceManager;
using MARS.Admin.Domain.Entities;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Twitch;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Admin.Tests.Services;

/// <summary>
/// Снимок обзора дашборда: какие запросы уходят в Prometheus и RabbitMQ и как
/// ответы превращаются в поля контракта. Сеть не поднимается — HttpClient
/// получает заглушку, поэтому проверяется логика, а не живой стенд.
/// </summary>
public class DashboardOverviewServiceTests
{
    private const long GcHeapBytes = 22_544_384;

    [Fact]
    public async Task GcHeapIsRequestedFromExistingSystemRuntimeMetricInBytes()
    {
        var (service, handler) = CreateService();

        var response = await service.RefreshAsync(TestContext.Current.CancellationToken);

        var gcQuery = Assert.Single(
            handler.Queries,
            query => query.Contains("system_runtime_gc_heap_size", StringComparison.Ordinal)
        );
        Assert.Contains("* 1024 * 1024", gcQuery, StringComparison.Ordinal);
        Assert.DoesNotContain(
            handler.Queries,
            query => query.Contains("dotnet_gc_heap_size_bytes", StringComparison.Ordinal)
        );

        var entry = Assert.Single(response.Services);
        Assert.Equal(GcHeapBytes, entry.GcHeapBytes);
        Assert.True(response.MetricsAvailable);
    }

    [Fact]
    public async Task OtherMetricsAreMappedFromPrometheusVector()
    {
        var (service, _) = CreateService();

        var response = await service.RefreshAsync(TestContext.Current.CancellationToken);

        var entry = Assert.Single(response.Services);
        Assert.Equal(25, entry.CpuPercent);
        Assert.Equal(268_435_456, entry.MemoryBytes);
        Assert.Equal(42, entry.ThreadsCount);
        Assert.NotNull(entry.UptimeSeconds);
        Assert.True(entry.UptimeSeconds > 0);
    }

    /// <summary>
    /// У брокера отключён guest, поэтому без Basic-аутентификации management API
    /// отвечает 401 и панель показывала rabbitmq offline при живом контейнере.
    /// </summary>
    [Fact]
    public async Task RabbitMqProbeSendsConfiguredCredentials()
    {
        var (service, handler) = CreateService();

        var response = await service.RefreshAsync(TestContext.Current.CancellationToken);

        var rabbit = Assert.Single(response.Infrastructure, item => item.Name == "rabbitmq");
        Assert.Equal("online", rabbit.Status);

        var probe = Assert.Single(
            handler.Requests,
            request => request.Path.Contains("/api/overview", StringComparison.Ordinal)
        );
        Assert.Equal("http://rabbitmq:15672/api/overview", probe.Path);
        Assert.Equal(
            $"Basic {Convert.ToBase64String(Encoding.UTF8.GetBytes("mars:mars"))}",
            probe.Authorization
        );
    }

    [Fact]
    public async Task RabbitMqProbeFallsBackToManagementPortWhenUrlIsNotConfigured()
    {
        var (service, handler) = CreateService(managementUrl: null);

        await service.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.Contains(
            handler.Requests,
            request => request.Path == "http://rabbitmq:15672/api/overview"
        );
    }

    [Fact]
    public async Task RabbitMqProbeFallsBackToOfflineWhenManagementApiRejectsCredentials()
    {
        var (service, _) = CreateService(rabbitMqStatusCode: HttpStatusCode.Unauthorized);

        var response = await service.RefreshAsync(TestContext.Current.CancellationToken);

        var rabbit = Assert.Single(response.Infrastructure, item => item.Name == "rabbitmq");
        Assert.Equal("offline", rabbit.Status);
    }

    [Fact]
    public async Task MetricsStayEmptyWhenPrometheusIsUnavailable()
    {
        var (service, _) = CreateService(prometheusAvailable: false);

        var response = await service.RefreshAsync(TestContext.Current.CancellationToken);

        var entry = Assert.Single(response.Services);
        Assert.Null(entry.GcHeapBytes);
        Assert.Null(entry.MemoryBytes);
        Assert.False(response.MetricsAvailable);
    }

    /// <summary>
    /// Свежий снимок отдаётся без нового обхода Prometheus и RabbitMQ: страница
    /// и REST-эндпоинт не должны платить за каждый запрос.
    /// </summary>
    [Fact]
    public async Task SnapshotIsCachedUntilMaxAge()
    {
        var (service, handler) = CreateService();
        var cancellationToken = TestContext.Current.CancellationToken;

        Assert.Null(service.Current);

        var first = await service.GetSnapshotAsync(cancellationToken);
        var requestsAfterFirst = handler.Requests.Count;

        var second = await service.GetSnapshotAsync(cancellationToken);

        Assert.Same(first, second);
        Assert.Same(first, service.Current);
        Assert.Equal(requestsAfterFirst, handler.Requests.Count);
    }

    [Fact]
    public async Task PrometheusQueryCancellationIsRethrown()
    {
        using var cts = new CancellationTokenSource();
        var (service, _) = CreateService(
            onRequest: (request, token) =>
            {
                if (
                    request
                        .RequestUri!.ToString()
                        .Contains("/api/v1/query", StringComparison.Ordinal)
                )
                {
                    cts.Cancel();
                    token.ThrowIfCancellationRequested();
                }
            }
        );

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.RefreshAsync(cts.Token)
        );
    }

    [Fact]
    public async Task RabbitMqProbeCancellationIsRethrown()
    {
        using var cts = new CancellationTokenSource();
        var (service, _) = CreateService(
            onRequest: (request, token) =>
            {
                if (
                    request
                        .RequestUri!.ToString()
                        .Contains("/api/overview", StringComparison.Ordinal)
                )
                {
                    cts.Cancel();
                    token.ThrowIfCancellationRequested();
                }
            }
        );

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.RefreshAsync(cts.Token)
        );
    }

    private static (DashboardOverviewService Service, StubHandler Handler) CreateService(
        HttpStatusCode rabbitMqStatusCode = HttpStatusCode.OK,
        bool prometheusAvailable = true,
        string? managementUrl = "http://rabbitmq:15672",
        Action<HttpRequestMessage, CancellationToken>? onRequest = null
    )
    {
        var handler = new StubHandler(rabbitMqStatusCode, prometheusAvailable, onRequest);

        var httpClientFactory = new Mock<IHttpClientFactory>();
        httpClientFactory
            .Setup(instance => instance.CreateClient(It.IsAny<string>()))
            .Returns(() => new HttpClient(handler, disposeHandler: false));

        var serviceManager = new Mock<IServiceManager>();
        serviceManager
            .Setup(instance => instance.GetAllServicesAsync())
            .ReturnsAsync([
                new ServiceInfo
                {
                    Name = "twitch-core",
                    DisplayName = "Twitch Core",
                    Status = ServiceStatus.Running,
                    HealthEndpoint = "http://twitch-core:8080/health",
                },
            ]);

        var twitch = new Mock<ITwitchApi>();
        twitch
            .Setup(api => api.GetConnectionStateAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TwitchConnectionState(true, false));
        var grpcClient = new Mock<IMarsGrpcClient>();
        grpcClient.SetupGet(client => client.Twitch).Returns(twitch.Object);

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Prometheus:BaseUrl"] = "http://prometheus:9090",
                }
            )
            .Build();

        var service = new DashboardOverviewService(
            serviceManager.Object,
            httpClientFactory.Object,
            configuration,
            grpcClient.Object,
            new RabbitMqOptions
            {
                Host = "rabbitmq",
                UserName = "mars",
                Password = "mars",
                ManagementUrl = managementUrl,
            },
            NullLogger<DashboardOverviewService>.Instance
        );

        return (service, handler);
    }

    /// <summary>
    /// Обработчик без сети: отвечает на запросы Prometheus, Alertmanager и
    /// management API, запоминая, что именно ушло в каждый из них.
    /// </summary>
    private sealed class StubHandler(
        HttpStatusCode rabbitMqStatusCode,
        bool prometheusAvailable,
        Action<HttpRequestMessage, CancellationToken>? onRequest = null
    ) : HttpMessageHandler
    {
        public List<(string Path, string? Authorization)> Requests { get; } = [];

        public List<string> Queries { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            onRequest?.Invoke(request, cancellationToken);

            var path = request.RequestUri?.ToString() ?? string.Empty;
            Requests.Add((path, request.Headers.Authorization?.ToString()));

            if (path.Contains("/api/v1/query", StringComparison.Ordinal))
            {
                if (!prometheusAvailable)
                {
                    return Task.FromResult(
                        new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                    );
                }

                var query = Uri.UnescapeDataString(request.RequestUri!.Query);
                Queries.Add(query);

                if (query.Contains("process_working_set_bytes", StringComparison.Ordinal))
                {
                    return Vector("268435456");
                }

                if (query.Contains("process_cpu_seconds_total", StringComparison.Ordinal))
                {
                    return Vector("0.25");
                }

                if (query.Contains("system_runtime_gc_heap_size", StringComparison.Ordinal))
                {
                    return Vector(
                        GcHeapBytes.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    );
                }

                if (query.Contains("process_num_threads", StringComparison.Ordinal))
                {
                    return Vector("42");
                }

                if (query.Contains("process_start_time_seconds", StringComparison.Ordinal))
                {
                    var start = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 120;
                    return Vector(
                        start.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    );
                }

                return Vector("0");
            }

            if (path.Contains("/api/overview", StringComparison.Ordinal))
            {
                return Task.FromResult(new HttpResponseMessage(rabbitMqStatusCode));
            }

            if (path.Contains("/api/v2/alerts", StringComparison.Ordinal))
            {
                return Task.FromResult(
                    new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("[]") }
                );
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }

        private static Task<HttpResponseMessage> Vector(string value)
        {
            var body =
                "{\"status\":\"success\",\"data\":{\"resultType\":\"vector\",\"result\":["
                + "{\"metric\":{\"instance\":\"twitch-core\"},\"value\":[1700000000.0,"
                + JsonSerializer.Serialize(value)
                + "]}]}}";

            return Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(body, Encoding.UTF8, "application/json"),
                }
            );
        }
    }
}
