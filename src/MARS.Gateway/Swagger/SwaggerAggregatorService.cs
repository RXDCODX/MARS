using System.Collections.Concurrent;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;

namespace MARS.Gateway.Swagger;

public class SwaggerAggregatorService(
    IHttpClientFactory httpClientFactory,
    IOptions<ServiceEndpoints> serviceEndpoints,
    ILogger<SwaggerAggregatorService> logger,
    TimeSpan? refreshInterval = null,
    TimeSpan? retryInterval = null
) : BackgroundService
{
    private static readonly TimeSpan DefaultRefreshInterval = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Сразу после релиза сервисы ещё поднимаются: ждать полный интервал
    /// обновления нельзя, иначе документы появляются в агрегаторе до пяти минут.
    /// </summary>
    private static readonly TimeSpan DefaultRetryInterval = TimeSpan.FromSeconds(15);

    /// <summary>
    /// После стольких подряд идущих неудач документ сервиса перестаёт держать
    /// агрегатор в режиме частых повторов: постоянно упавший сервис не должен
    /// заставлять перезапрашивать все документы каждые 15 секунд. Дальше он
    /// проверяется только на обычном интервале обновления.
    /// </summary>
    private const int MaxConsecutiveFailures = 5;

    private readonly TimeSpan _refreshInterval = refreshInterval ?? DefaultRefreshInterval;
    private readonly TimeSpan _retryInterval = retryInterval ?? DefaultRetryInterval;

    /// <summary>
    /// Аудит: карта endpoint'ов была захардкожена и расходилась с секцией
    /// ServiceEndpoints (не содержала Alerts/Discord/TTS/Scoreboard). Теперь она
    /// строится из конфигурации — см. <see cref="SwaggerEndpointMap"/>.
    /// </summary>
    public IReadOnlyDictionary<string, string> ServiceEndpoints =>
        SwaggerEndpointMap.Build(serviceEndpoints.Value);

    /// <summary>
    /// Документы SignalR-хабов: отдельный словарь, потому что это отдельный
    /// документ Swashbuckle (<c>hubs</c>), а не часть REST-спецификации.
    /// </summary>
    public IReadOnlyDictionary<string, string> HubsEndpoints =>
        SwaggerEndpointMap.BuildHubs(serviceEndpoints.Value);

    private readonly ConcurrentDictionary<string, OpenApiDocument> _cachedDocs = new();
    private readonly ConcurrentDictionary<string, OpenApiDocument> _cachedHubsDocs = new();

    /// <summary>
    /// Сервисы, ответившие 404 на документ хабов: у них хаб-сваггера нет вовсе,
    /// поэтому такой документ не должен держать агрегатор в режиме частых повторов.
    /// Пометка снимается, если на обычном обходе документ хабов всё-таки нашёлся.
    /// </summary>
    private readonly ConcurrentDictionary<string, byte> _hubsUnavailable = new();

    /// <summary>
    /// Счётчики подряд идущих неудач по каждому документу. REST и хаб-документ
    /// одного сервиса запрашиваются независимо, поэтому ключи разные —
    /// см. <see cref="FailureKey"/>.
    /// </summary>
    private readonly ConcurrentDictionary<string, int> _consecutiveFailures = new();

    public IReadOnlyDictionary<string, OpenApiDocument> CachedDocs => _cachedDocs;

    public IReadOnlyDictionary<string, OpenApiDocument> CachedHubsDocs => _cachedHubsDocs;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            // В быстром режиме сервисы, исчерпавшие лимит неудач, не опрашиваются:
            // их перепроверит только обычный обход, иначе один упавший сервис
            // продолжал бы дёргать все документы на каждом коротком интервале.
            await FetchAllSpecs(HasPendingDocuments(), stoppingToken);

            var delay = HasPendingDocuments() ? _retryInterval : _refreshInterval;
            await Task.Delay(delay, stoppingToken);
        }
    }

    /// <summary>
    /// Есть ли сервис, чей документ ещё не в кэше и который стоит опрашивать
    /// часто. Отсутствие хабов у сервиса (404) и исчерпанный лимит неудач не
    /// считаются незавершённостью — иначе агрегатор опрашивал бы всё подряд
    /// без остановки.
    /// </summary>
    private bool HasPendingDocuments()
    {
        if (
            ServiceEndpoints.Keys.Any(name =>
                !_cachedDocs.ContainsKey(name)
                && IsRetriedIntensively(FailureKey(name, isHubs: false))
            )
        )
        {
            return true;
        }

        return HubsEndpoints.Keys.Any(name =>
            !_cachedHubsDocs.ContainsKey(name)
            && !_hubsUnavailable.ContainsKey(name)
            && IsRetriedIntensively(FailureKey(name, isHubs: true))
        );
    }

    private bool IsRetriedIntensively(string failureKey) =>
        !_consecutiveFailures.TryGetValue(failureKey, out var failures)
        || failures < MaxConsecutiveFailures;

    private static string FailureKey(string service, bool isHubs) =>
        isHubs ? service + ":hubs" : service;

    private async Task FetchAllSpecs(bool fastMode, CancellationToken cancellationToken)
    {
        var endpoints = ServiceEndpoints;

        logger.LogInformation(
            "Swagger aggregation: discovering {Count} services ({Services})",
            endpoints.Count,
            string.Join(", ", endpoints.Keys)
        );

        await FetchSpecs(endpoints, _cachedDocs, isHubs: false, fastMode, cancellationToken);
        await FetchSpecs(HubsEndpoints, _cachedHubsDocs, isHubs: true, fastMode, cancellationToken);
    }

    private async Task FetchSpecs(
        IReadOnlyDictionary<string, string> endpoints,
        ConcurrentDictionary<string, OpenApiDocument> cache,
        bool isHubs,
        bool fastMode,
        CancellationToken cancellationToken
    )
    {
        var client = httpClientFactory.CreateClient();

        foreach (var (name, url) in endpoints)
        {
            var failureKey = FailureKey(name, isHubs);

            if (
                fastMode
                && _consecutiveFailures.TryGetValue(failureKey, out var failures)
                && failures >= MaxConsecutiveFailures
            )
            {
                continue;
            }

            try
            {
                var response = await client.GetAsync(url, cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    // Хаб-документ есть не у каждого сервиса, поэтому 404 — это
                    // норма, а не повод для предупреждения в логе.
                    if (isHubs && response.StatusCode == System.Net.HttpStatusCode.NotFound)
                    {
                        _hubsUnavailable[name] = 0;
                        continue;
                    }

                    RegisterFailure(
                        failureKey,
                        name,
                        isHubs,
                        url,
                        $"HTTP {(int)response.StatusCode}"
                    );
                    continue;
                }

                await using var stream = await response.Content.ReadAsStreamAsync(
                    cancellationToken
                );
                var result = await OpenApiDocument.LoadAsync(
                    stream,
                    cancellationToken: cancellationToken
                );

                if (result.Document is null)
                {
                    RegisterFailure(
                        failureKey,
                        name,
                        isHubs,
                        url,
                        result.Diagnostic?.Errors is { Count: > 0 } errors
                            ? string.Join("; ", errors.Select(error => error.Message))
                            : "unknown parse error"
                    );
                    continue;
                }

                _consecutiveFailures.TryRemove(failureKey, out _);
                if (isHubs)
                {
                    // Документ хабов мог появиться после релиза сервиса: 404 на
                    // старте не должен скрывать его до перезапуска агрегатора.
                    _hubsUnavailable.TryRemove(name, out _);
                }

                cache[name] = result.Document;
                logger.LogInformation(
                    "Swagger {Kind} spec fetched from {Service}",
                    isHubs ? "hubs" : "REST",
                    name
                );
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                RegisterFailure(failureKey, name, isHubs, url, ex.GetType().Name, ex);
            }
        }
    }

    /// <summary>
    /// Учитывает неудачу и пишет её в журнал. Первая неудача и переход в
    /// «медленный» режим — Warning: это смена состояния. Остальные повторы —
    /// Debug, иначе постоянно упавший сервис забивает журнал одинаковыми
    /// предупреждениями каждые 15 секунд.
    /// </summary>
    private void RegisterFailure(
        string failureKey,
        string name,
        bool isHubs,
        string url,
        string reason,
        Exception? exception = null
    )
    {
        var failures = _consecutiveFailures.AddOrUpdate(failureKey, 1, (_, current) => current + 1);

        if (failures == 1 || failures == MaxConsecutiveFailures)
        {
            logger.LogWarning(
                exception,
                "Swagger {Kind} spec from {Service} is unavailable: {Reason} ({Url}); "
                    + "consecutive failures: {Failures}",
                isHubs ? "hubs" : "REST",
                name,
                reason,
                url,
                failures
            );
            return;
        }

        logger.LogDebug(
            exception,
            "Swagger {Kind} spec from {Service} is still unavailable: {Reason} ({Url}); "
                + "consecutive failures: {Failures}",
            isHubs ? "hubs" : "REST",
            name,
            reason,
            url,
            failures
        );
    }
}
