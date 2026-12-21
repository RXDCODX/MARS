using System.Globalization;
using System.Text.Json;
using MARS.Admin.Api.Contracts;
using MARS.Admin.Api.Services;
using MARS.Admin.Application.Services.Logging;
using MARS.Admin.Domain.Entities;
using MARS.Admin.Infrastructure.Postgres.Data;
using MARS.Platform.Infrastructure.Web.AspNetCore.Extensions;
using MARS.Shared.Constants.Platform;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MARS.Admin.Api.Controllers;

[ApiController]
[Authorize(Policy = ServiceAuthExtensionsConstants.PolicyName)]
[Route("api/[controller]")]
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class DashboardController(
    ILogQueryService logQueryService,
    IHttpClientFactory httpClientFactory,
    IDbContextFactory<AdminDbContext> dbContextFactory,
    IConfiguration configuration,
    IDashboardOverviewService overviewService,
    ILogger<DashboardController> logger
) : ControllerBase
{
    [HttpGet("overview")]
    public async Task<ActionResult<AdminOperationResult<DashboardOverviewResponse>>> GetOverview(
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var overview = await overviewService.GetSnapshotAsync(cancellationToken);
            return Ok(
                AdminOperationResult<DashboardOverviewResponse>.Ok("Обзор получен", overview)
            );
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to build dashboard overview");
            return Ok(
                AdminOperationResult<DashboardOverviewResponse>.Ok(
                    "Обзор получен",
                    new DashboardOverviewResponse { GeneratedAtUtc = DateTimeOffset.UtcNow }
                )
            );
        }
    }

    [HttpGet("events")]
    public async Task<ActionResult<AdminOperationResult<List<DashboardEventDto>>>> GetEvents(
        [FromQuery] string? type,
        [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
            var query = db.EventLogs.AsNoTracking().OrderByDescending(e => e.OccurredAtUtc);
            if (!string.IsNullOrWhiteSpace(type))
            {
                query = (IOrderedQueryable<EventLog>)query.Where(e => e.Type == type);
            }

            var items = await query.Take(Math.Clamp(limit, 1, 500)).ToListAsync(cancellationToken);
            var dto = items
                .Select(e => new DashboardEventDto
                {
                    Id = e.Id,
                    Type = e.Type,
                    SourceService = e.SourceService,
                    OccurredAtUtc = e.OccurredAtUtc,
                    ActorDisplayName = e.ActorDisplayName,
                    PayloadJson = e.PayloadJson,
                })
                .ToList();

            return Ok(AdminOperationResult<List<DashboardEventDto>>.Ok("События получены", dto));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to load dashboard events");
            return Ok(
                AdminOperationResult<List<DashboardEventDto>>.Bad("Ошибка загрузки событий", [])
            );
        }
    }

    [HttpPost("events")]
    public async Task<ActionResult<AdminOperationResult>> PushEvent(
        [FromBody] DashboardEventDto dto,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
            var entry = new EventLog
            {
                Type = dto.Type,
                SourceService = dto.SourceService,
                OccurredAtUtc = dto.OccurredAtUtc == default ? DateTime.UtcNow : dto.OccurredAtUtc,
                ActorDisplayName = dto.ActorDisplayName,
                PayloadJson = string.IsNullOrWhiteSpace(dto.PayloadJson) ? "{}" : dto.PayloadJson,
            };
            await db.EventLogs.AddAsync(entry, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);

            // Broadcast to live subscribers.
            // (hub context not injected here; clients polling /events will see it)
            return Ok(AdminOperationResult.Ok("Событие сохранено"));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to push dashboard event");
            return Ok(AdminOperationResult.Bad("Ошибка сохранения события"));
        }
    }

    [HttpGet("activities")]
    public async Task<ActionResult<AdminOperationResult<List<DashboardActivityDto>>>> GetActivities(
        [FromQuery] int hours = 24,
        [FromQuery] string? service = null,
        [FromQuery] string? type = null,
        [FromQuery] string? category = null,
        [FromQuery] string? platform = null,
        [FromQuery] string? outcome = null,
        [FromQuery] string? search = null,
        [FromQuery] int limit = 100,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var logs = await logQueryService.QueryAsync(
                new ServiceLogQuery
                {
                    Service = service,
                    ActivityType = type,
                    Category = category,
                    Platform = platform,
                    Outcome = outcome,
                    Search = search,
                    BusinessOnly = true,
                    Hours = hours,
                    Limit = limit,
                },
                cancellationToken
            );

            var dto = logs.Select(item => new DashboardActivityDto
                {
                    OccurredAtUtc = item.Timestamp,
                    Level = item.Level,
                    Service = item.Service,
                    ActivityType = item.ActivityType,
                    Category = item.Category,
                    Platform = item.Platform,
                    Outcome = item.Outcome,
                    ActorDisplayName = item.ActorDisplayName,
                    Message = item.Message,
                    RawMessage = item.RawMessage,
                })
                .ToList();

            return Ok(
                AdminOperationResult<List<DashboardActivityDto>>.Ok("Активности получены", dto)
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Клиент закрыл запрос (перезапрос дашборда, уход со страницы) — это
            // не ошибка: не засоряем журнал Error и сохраняем контракт деградации.
            logger.LogDebug("Запрос активностей отменён клиентом.");
            return Ok(
                AdminOperationResult<List<DashboardActivityDto>>.Bad(
                    "Не удалось загрузить активности",
                    []
                )
            );
        }
        catch (LokiQueryTimeoutException ex)
        {
            logger.LogWarning(ex, "Таймаут запроса активностей к Loki.");
            return Ok(
                AdminOperationResult<List<DashboardActivityDto>>.Bad(
                    "Не удалось загрузить активности",
                    []
                )
            );
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to load dashboard activities");
            return Ok(
                AdminOperationResult<List<DashboardActivityDto>>.Bad(
                    "Не удалось загрузить активности",
                    []
                )
            );
        }
    }

    [HttpGet("activity-stats")]
    public async Task<
        ActionResult<AdminOperationResult<DashboardActivityStatsResponse>>
    > GetActivityStats([FromQuery] int hours = 24, CancellationToken cancellationToken = default)
    {
        var response = new DashboardActivityStatsResponse();
        try
        {
            var logs = await logQueryService.QueryAsync(
                new ServiceLogQuery
                {
                    BusinessOnly = true,
                    Hours = hours,
                    Limit = 5000,
                },
                cancellationToken
            );

            response.Total = logs.Count;
            response.Warnings = logs.Count(item =>
                string.Equals(item.Level, "Warning", StringComparison.OrdinalIgnoreCase)
            );
            response.Errors = logs.Count(item =>
                string.Equals(item.Level, "Error", StringComparison.OrdinalIgnoreCase)
            );

            foreach (var group in logs.GroupBy(item => item.ActivityType ?? "business"))
            {
                response.ByAction[group.Key] = group.Count();
            }

            foreach (var group in logs.GroupBy(item => item.Service))
            {
                response.ByService[group.Key] = group.Count();
            }

            foreach (var group in logs.GroupBy(item => item.Platform ?? "unknown"))
            {
                response.ByPlatform[group.Key] = group.Count();
            }

            var clampedHours = Math.Clamp(hours, 1, 168);
            var start = DateTime.UtcNow.AddHours(-clampedHours);
            var bucketCounts = new int[clampedHours];
            foreach (var item in logs)
            {
                var bucketIndex = (int)(item.Timestamp - start).TotalHours;
                if (bucketIndex >= 0 && bucketIndex < clampedHours)
                {
                    bucketCounts[bucketIndex]++;
                }
            }

            for (var bucket = 0; bucket < clampedHours; bucket++)
            {
                var from = start.AddHours(bucket);
                response.Timeline.Add(
                    new DashboardActivityTimelinePoint
                    {
                        TimestampUtc = from,
                        Count = bucketCounts[bucket],
                    }
                );
            }

            response.TopActors = logs.Where(item =>
                    !string.IsNullOrWhiteSpace(item.ActorDisplayName)
                )
                .GroupBy(item => item.ActorDisplayName!)
                .Select(group => new DashboardActivityActor
                {
                    ActorDisplayName = group.Key,
                    Count = group.Count(),
                })
                .OrderByDescending(item => item.Count)
                .Take(8)
                .ToList();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogDebug("Запрос статистики активностей отменён клиентом.");
        }
        catch (LokiQueryTimeoutException ex)
        {
            logger.LogWarning(ex, "Таймаут запроса статистики активностей к Loki.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to compute activity stats");
        }

        return Ok(
            AdminOperationResult<DashboardActivityStatsResponse>.Ok(
                "Статистика активностей получена",
                response
            )
        );
    }

    [HttpGet("metrics/history")]
    public async Task<
        ActionResult<AdminOperationResult<DashboardMetricsHistoryResponse>>
    > GetMetricsHistory([FromQuery] int hours = 24, CancellationToken cancellationToken = default)
    {
        var response = await FetchMetricsHistoryAsync(hours, cancellationToken);

        return Ok(
            AdminOperationResult<DashboardMetricsHistoryResponse>.Ok(
                "История метрик получена",
                response
            )
        );
    }

    [HttpGet("event-stats")]
    public async Task<
        ActionResult<AdminOperationResult<DashboardEventStatsResponse>>
    > GetEventStats([FromQuery] int hours = 24, CancellationToken cancellationToken = default)
    {
        var stats = new DashboardEventStatsResponse();
        try
        {
            var since = DateTime.UtcNow.AddHours(-Math.Clamp(hours, 1, 168));
            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
            var items = await db
                .EventLogs.AsNoTracking()
                .Where(e => e.OccurredAtUtc >= since)
                .ToListAsync(cancellationToken);

            stats.Total = items.Count;
            foreach (var g in items.GroupBy(e => e.Type))
            {
                stats.ByType[g.Key] = g.Count();
            }

            stats.TopActors = items
                .Where(e => !string.IsNullOrWhiteSpace(e.ActorDisplayName))
                .GroupBy(e => e.ActorDisplayName!)
                .Select(g => (g.Key, g.Count()))
                .OrderByDescending(x => x.Item2)
                .Take(5)
                .ToList();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to compute event stats");
        }

        return Ok(
            AdminOperationResult<DashboardEventStatsResponse>.Ok("Статистика получена", stats)
        );
    }

    private async Task<DashboardMetricsHistoryResponse> FetchMetricsHistoryAsync(
        int hours,
        CancellationToken ct
    )
    {
        var response = new DashboardMetricsHistoryResponse();
        var clampedHours = Math.Clamp(hours, 1, 168);
        var end = DateTimeOffset.UtcNow;
        var start = end.AddHours(-clampedHours);
        var step =
            clampedHours <= 6 ? 60
            : clampedHours <= 24 ? 300
            : 900;

        var baseUrl = configuration["Prometheus:BaseUrl"] ?? "http://prometheus:9090";
        var client = httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(5);

        var queries = new Dictionary<string, string>
        {
            ["cpu"] =
                "sum(rate(process_cpu_seconds_total{job=~\"mars-services|mars-local\"}[5m]))*100",
            ["mem"] = "sum(process_working_set_bytes{job=~\"mars-services|mars-local\"})",
            // prometheus-net.SystemMetrics отдаёт heap в мегабайтах — приводим к байтам.
            ["gc"] =
                "sum(system_runtime_gc_heap_size{job=~\"mars-services|mars-local\"}) * 1024 * 1024",
        };

        var series = new Dictionary<string, Dictionary<long, double>>();

        foreach (var (key, query) in queries)
        {
            try
            {
                var url =
                    $"{baseUrl}/api/v1/query_range?query={Uri.EscapeDataString(query)}"
                    + $"&start={start.ToUnixTimeSeconds()}"
                    + $"&end={end.ToUnixTimeSeconds()}"
                    + $"&step={step}";

                using var httpResponse = await client.GetAsync(url, ct);
                if (!httpResponse.IsSuccessStatusCode)
                {
                    continue;
                }

                using var document = await JsonDocument.ParseAsync(
                    await httpResponse.Content.ReadAsStreamAsync(ct),
                    cancellationToken: ct
                );

                if (
                    !document.RootElement.TryGetProperty("data", out var data)
                    || !data.TryGetProperty("result", out var resultArray)
                    || resultArray.ValueKind != JsonValueKind.Array
                    || resultArray.GetArrayLength() == 0
                )
                {
                    continue;
                }

                var values = resultArray[0].GetProperty("values");
                var points = new Dictionary<long, double>();

                foreach (var value in values.EnumerateArray())
                {
                    if (value.GetArrayLength() < 2)
                    {
                        continue;
                    }

                    var timestamp = (long)value[0].GetDouble();
                    var text = value[1].GetString();
                    if (
                        double.TryParse(
                            text,
                            NumberStyles.Float,
                            CultureInfo.InvariantCulture,
                            out var parsed
                        )
                    )
                    {
                        points[timestamp] = parsed;
                    }
                }

                series[key] = points;
            }
            catch (Exception ex)
            {
                logger.LogDebug(ex, "Prometheus range query {Key} failed", key);
            }
        }

        var timestamps = series
            .Values.SelectMany(item => item.Keys)
            .Distinct()
            .OrderBy(item => item);

        foreach (var timestamp in timestamps)
        {
            response.Points.Add(
                new DashboardMetricsPoint
                {
                    TimestampUtc = DateTimeOffset.FromUnixTimeSeconds(timestamp).UtcDateTime,
                    CpuPercent =
                        series.TryGetValue("cpu", out var cpu)
                        && cpu.TryGetValue(timestamp, out var cpuValue)
                            ? cpuValue
                            : null,
                    MemoryBytes =
                        series.TryGetValue("mem", out var mem)
                        && mem.TryGetValue(timestamp, out var memValue)
                            ? (long)memValue
                            : null,
                    GcHeapBytes =
                        series.TryGetValue("gc", out var gc)
                        && gc.TryGetValue(timestamp, out var gcValue)
                            ? (long)gcValue
                            : null,
                }
            );
        }

        return response;
    }
}
