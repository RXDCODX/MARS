using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using MARS.Admin.Api.Contracts;
using MARS.Admin.Application.Services.ServiceManager;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using Npgsql;

namespace MARS.Admin.Api.Services;

/// <summary>
/// Собирает обзор дашборда и держит готовый снимок, чтобы открытие страницы не
/// ждало health-check'ов и запросов в Prometheus.
/// </summary>
public sealed class DashboardOverviewService(
    IServiceManager serviceManager,
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    IMarsGrpcClient grpcClient,
    RabbitMqOptions rabbitMqOptions,
    ILogger<DashboardOverviewService> logger
) : IDashboardOverviewService
{
    private static readonly TimeSpan MaxSnapshotAge = TimeSpan.FromSeconds(30);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private volatile DashboardOverviewResponse? _snapshot;

    public DashboardOverviewResponse? Current => _snapshot;

    public async Task<DashboardOverviewResponse> GetSnapshotAsync(
        CancellationToken cancellationToken = default
    )
    {
        var snapshot = _snapshot;
        if (
            snapshot is not null
            && DateTimeOffset.UtcNow - snapshot.GeneratedAtUtc < MaxSnapshotAge
        )
        {
            return snapshot;
        }

        return await RefreshAsync(cancellationToken);
    }

    public async Task<DashboardOverviewResponse> RefreshAsync(
        CancellationToken cancellationToken = default
    )
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var snapshot = await BuildAsync(cancellationToken);
            _snapshot = snapshot;
            return snapshot;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<DashboardOverviewResponse> BuildAsync(CancellationToken cancellationToken)
    {
        var response = new DashboardOverviewResponse { GeneratedAtUtc = DateTimeOffset.UtcNow };

        try
        {
            var services = (await serviceManager.GetAllServicesAsync()).ToList();
            var metrics = await FetchPrometheusMetricsAsync(cancellationToken);

            foreach (var svc in services)
            {
                var entry = new DashboardServiceEntry
                {
                    Name = svc.Name,
                    DisplayName = svc.DisplayName,
                    Status = svc.Status.ToString(),
                };

                if (metrics.TryGetValue(svc.Name, out var m))
                {
                    entry.CpuPercent = m.CpuPercent;
                    entry.MemoryBytes = m.MemoryBytes;
                    entry.GcHeapBytes = m.GcHeapBytes;
                    entry.ThreadsCount = m.ThreadsCount;
                    entry.UptimeSeconds = m.UptimeSeconds;
                    response.MetricsAvailable = true;
                }

                response.Services.Add(entry);
            }

            response.Infrastructure.Add(
                new DashboardInfraEntry
                {
                    Name = "postgres",
                    Status = await ProbePostgresAsync(cancellationToken) ? "online" : "offline",
                }
            );
            response.Infrastructure.Add(
                new DashboardInfraEntry
                {
                    Name = "rabbitmq",
                    Status = await ProbeRabbitMqAsync(cancellationToken) ? "online" : "offline",
                }
            );
            response.ActiveAlerts = await FetchActiveAlertsCountAsync(cancellationToken);

            await PopulateConnectionsAsync(response, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to build dashboard overview");
        }

        return response;
    }

    private async Task<
        Dictionary<
            string,
            (
                double? CpuPercent,
                long? MemoryBytes,
                long? GcHeapBytes,
                long? ThreadsCount,
                double? UptimeSeconds
            )
        >
    > FetchPrometheusMetricsAsync(CancellationToken ct)
    {
        var result = new Dictionary<string, (double?, long?, long?, long?, double?)>(
            StringComparer.OrdinalIgnoreCase
        );

        try
        {
            var baseUrl = configuration["Prometheus:BaseUrl"] ?? "http://prometheus:9090";
            var client = httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(5);

            var queries = new Dictionary<string, string>
            {
                ["mem"] = "process_working_set_bytes{job=\"mars-services\"}",
                ["cpu"] = "rate(process_cpu_seconds_total{job=\"mars-services\"}[1m])",
                // prometheus-net.SystemMetrics отдаёт heap в мегабайтах
                // (help: "(MB) GC Heap Size"), поэтому приводим к байтам, чтобы
                // контракт GcHeapBytes остался прежним.
                ["gc"] = "system_runtime_gc_heap_size{job=\"mars-services\"} * 1024 * 1024",
                ["threads"] = "process_num_threads{job=\"mars-services\"}",
                ["uptime"] = "process_start_time_seconds{job=\"mars-services\"}",
            };

            var responses = new Dictionary<string, JsonDocument?>();
            var queryLock = new object();
            var queryTasks = queries
                .Select(async kvp =>
                {
                    var (key, q) = kvp;
                    try
                    {
                        var url = $"{baseUrl}/api/v1/query?query={Uri.EscapeDataString(q)}";
                        using var resp = await client.GetAsync(url, ct);
                        if (resp.IsSuccessStatusCode)
                        {
                            var doc = await JsonDocument.ParseAsync(
                                await resp.Content.ReadAsStreamAsync(ct),
                                cancellationToken: ct
                            );
                            lock (queryLock)
                            {
                                responses[key] = doc;
                            }
                        }
                    }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        logger.LogDebug(ex, "Prometheus query {Key} failed", key);
                    }
                })
                .ToArray();
            await Task.WhenAll(queryTasks);

            var memByInstance = ParseVector(responses.GetValueOrDefault("mem"));
            var cpuByInstance = ParseVector(responses.GetValueOrDefault("cpu"));
            var gcByInstance = ParseVector(responses.GetValueOrDefault("gc"));
            var threadsByInstance = ParseVector(responses.GetValueOrDefault("threads"));
            var upByInstance = ParseVector(responses.GetValueOrDefault("uptime"));

            var instances = memByInstance
                .Keys.Union(cpuByInstance.Keys)
                .Union(gcByInstance.Keys)
                .Union(threadsByInstance.Keys)
                .Union(upByInstance.Keys);

            foreach (var inst in instances)
            {
                double? cpu = cpuByInstance.TryGetValue(inst, out var c) ? c * 100 : null;
                long? mem = memByInstance.TryGetValue(inst, out var m) ? (long)m : null;
                long? gc = gcByInstance.TryGetValue(inst, out var g) ? (long)g : null;
                long? threads = threadsByInstance.TryGetValue(inst, out var t) ? (long)t : null;
                double? uptime = null;
                if (upByInstance.TryGetValue(inst, out var u))
                {
                    uptime = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - u;
                }

                result[inst] = (cpu, mem, gc, threads, uptime);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Prometheus metrics fetch failed");
        }

        return result;
    }

    private Dictionary<string, double> ParseVector(JsonDocument? doc)
    {
        var result = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        if (doc is null)
        {
            return result;
        }

        try
        {
            var data = doc.RootElement.GetProperty("data");
            var resultList = data.GetProperty("result");
            foreach (var item in resultList.EnumerateArray())
            {
                var instance = "unknown";
                if (
                    item.TryGetProperty("metric", out var metric)
                    && metric.TryGetProperty("instance", out var inst)
                )
                {
                    instance = inst.GetString() ?? "unknown";
                }

                if (item.TryGetProperty("value", out var value) && value.GetArrayLength() >= 2)
                {
                    var valStr = value[1].GetString();
                    if (
                        double.TryParse(
                            valStr,
                            NumberStyles.Float,
                            CultureInfo.InvariantCulture,
                            out var val
                        )
                    )
                    {
                        result[instance] = val;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Failed to parse Prometheus vector");
        }

        return result;
    }

    private async Task<bool> ProbePostgresAsync(CancellationToken ct)
    {
        try
        {
            var cs = configuration.GetConnectionString("AdminDb");
            if (string.IsNullOrWhiteSpace(cs))
            {
                return false;
            }

            await using var conn = new NpgsqlConnection(cs);
            await conn.OpenAsync(ct);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogDebug(ex, "PostgreSQL probe failed");
            return false;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
    }

    /// <summary>
    /// Проверяет RabbitMQ через management API. Учётные данные берутся из той же
    /// секции <c>RabbitMq</c>, что и AMQP-подключение: у брокера отключён guest,
    /// поэтому анонимный запрос получал 401 и панель показывала offline при
    /// живом контейнере.
    /// </summary>
    private async Task<bool> ProbeRabbitMqAsync(CancellationToken ct)
    {
        try
        {
            var client = httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(3);

            using var request = new HttpRequestMessage(HttpMethod.Get, BuildRabbitMqOverviewUri());
            request.Headers.Authorization = new AuthenticationHeaderValue(
                "Basic",
                BuildRabbitMqBasicCredentials()
            );

            using var resp = await client.SendAsync(request, ct);
            return resp.IsSuccessStatusCode;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "RabbitMQ management probe failed");
            return false;
        }
    }

    private Uri BuildRabbitMqOverviewUri()
    {
        var baseUrl = rabbitMqOptions.ManagementUrl;
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            baseUrl = $"http://{rabbitMqOptions.Host}:15672";
        }

        return new Uri($"{baseUrl.TrimEnd('/')}/api/overview");
    }

    private string BuildRabbitMqBasicCredentials() =>
        Convert.ToBase64String(
            Encoding.UTF8.GetBytes($"{rabbitMqOptions.UserName}:{rabbitMqOptions.Password}")
        );

    private async Task<int> FetchActiveAlertsCountAsync(CancellationToken ct)
    {
        try
        {
            var client = httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(3);
            using var resp = await client.GetAsync("http://alertmanager:9093/api/v2/alerts", ct);
            if (!resp.IsSuccessStatusCode)
            {
                return 0;
            }

            using var doc = await JsonDocument.ParseAsync(
                await resp.Content.ReadAsStreamAsync(ct),
                cancellationToken: ct
            );
            return doc.RootElement.GetArrayLength();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogDebug(ex, "Active alerts count fetch failed");
            return 0;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
    }

    private async Task PopulateConnectionsAsync(
        DashboardOverviewResponse response,
        CancellationToken ct
    )
    {
        try
        {
            var state = await grpcClient.Twitch.GetConnectionStateAsync(ct);
            response.Connections["eventSub"] = state.IsEventSubConnected;
            response.Connections["twitchChat"] = state.IsTwitchChatConnected;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogDebug(ex, "Failed to populate connections");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
    }
}
