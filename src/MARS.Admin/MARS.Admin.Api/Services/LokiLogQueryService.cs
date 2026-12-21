using System.Text.Json;
using System.Text.RegularExpressions;
using MARS.Admin.Application.Services.Logging;
using MARS.Admin.Application.Services.ServiceManager;
using MARS.Shared.Constants.Admin;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace MARS.Admin.Api.Services;

/// <summary>
/// Чтение журналов из Loki. Сервисный ключ не нужен: Loki доступен внутри сети.
/// </summary>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class LokiLogQueryService(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    ILogger<LokiLogQueryService> logger
) : ILogQueryService
{
    private static readonly Regex ActorPrefixPattern = new(
        @"^\[(?<actor>[^\]]+)\]\s*(?<message>.*)$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant
    );

    // Loki ограничивает размер строки, поэтому более крупный объект заведомо не
    // является записью приложения. Разбор такого JSON лишь раздувает память.
    private const int MaxJsonLineLength = 1024 * 1024;

    private const int DefaultQueryLimit = 100;

    // Верхняя граница выборки совпадает с max_entries_limit_per_query Loki по
    // умолчанию (5000). Клам в 500 обрезал статистику дашборда, которая просит
    // 5000 записей и считала итоги только по первым 500.
    private const int MaxQueryLimit = 5000;

    public async Task<IReadOnlyList<ServiceLog>> QueryAsync(
        ServiceLogQuery query,
        CancellationToken cancellationToken = default
    )
    {
        var hours = Math.Clamp(query.Hours <= 0 ? 1 : query.Hours, 1, 168);
        var limit = Math.Clamp(
            query.Limit <= 0 ? DefaultQueryLimit : query.Limit,
            1,
            MaxQueryLimit
        );
        var end = DateTimeOffset.UtcNow;
        var start = end.AddHours(-hours);

        var selector = BuildSelector(query);
        var logQuery = selector;

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            logQuery += $" |= \"{EscapeLogQuery(query.Search)}\"";
        }

        var url =
            $"{GetBaseUrl()}/loki/api/v1/query_range"
            + $"?query={Uri.EscapeDataString(logQuery)}"
            + $"&start={start.ToUnixTimeMilliseconds() * 1_000_000}"
            + $"&end={end.ToUnixTimeMilliseconds() * 1_000_000}"
            + $"&limit={limit}"
            + "&direction=backward";

        try
        {
            using var client = httpClientFactory.CreateClient(LokiOptionsConstants.HttpClientName);

            using var response = await client.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                logger.LogWarning(
                    "Loki вернул {StatusCode}: {Body}",
                    (int)response.StatusCode,
                    body
                );
                throw new HttpRequestException(
                    $"Loki недоступен: HTTP {(int)response.StatusCode}."
                );
            }

            using var document = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken),
                cancellationToken: cancellationToken
            );

            return Parse(document.RootElement);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Дашборд опрашивается каждые 30 с и передаёт AbortSignal: отмена
            // клиентом — штатное завершение, а не дефект Loki. Пробрасываем без
            // записи ошибки, решение о уровне лога принимает граница контроллера.
            throw;
        }
        catch (OperationCanceledException ex) when (ex.InnerException is TimeoutException)
        {
            // HttpClient по истечении Timeout отменяет запрос и вкладывает
            // TimeoutException: это недоступность Loki, но не ошибка клиента.
            logger.LogWarning(ex, "Превышен таймаут запроса к Loki.");
            throw new LokiQueryTimeoutException("Превышено время ожидания ответа Loki.", ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Не удалось прочитать журнал из Loki.");
            throw new HttpRequestException("Не удалось прочитать журнал из Loki.", ex);
        }
    }

    private string BuildSelector(ServiceLogQuery query)
    {
        var labels = new List<string>();

        if (!string.IsNullOrWhiteSpace(query.Service))
        {
            labels.Add($"container=\"{EscapeLabel(query.Service)}\"");
        }

        if (query.BusinessOnly)
        {
            labels.Add("activity_action!=\"\"");
        }

        if (!string.IsNullOrWhiteSpace(query.ActivityType))
        {
            labels.Add($"activity_action=\"{EscapeLabel(query.ActivityType)}\"");
        }

        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            labels.Add($"activity_category=\"{EscapeLabel(query.Category)}\"");
        }

        if (!string.IsNullOrWhiteSpace(query.Platform))
        {
            labels.Add($"activity_platform=\"{EscapeLabel(query.Platform)}\"");
        }

        if (!string.IsNullOrWhiteSpace(query.Outcome))
        {
            labels.Add($"activity_outcome=\"{EscapeLabel(query.Outcome)}\"");
        }

        if (!string.IsNullOrWhiteSpace(query.Level))
        {
            labels.Add($"level=\"{EscapeLabel(NormalizeLevel(query.Level))}\"");
        }

        if (labels.Count == 0)
        {
            labels.Add("container=~\".+\"");
        }

        return "{" + string.Join(",", labels) + "}";
    }

    private static string NormalizeLevel(string level)
    {
        return level.Trim() switch
        {
            "debug" or "Debug" => "Debug",
            "info" or "Info" or "information" or "Information" => "Information",
            "warning" or "Warning" or "warn" or "Warn" => "Warning",
            "error" or "Error" => "Error",
            "fatal" or "Fatal" => "Fatal",
            _ => level.Trim(),
        };
    }

    private static string EscapeLabel(string value)
    {
        return value.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }

    private static string EscapeLogQuery(string value)
    {
        return value.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }

    private string GetBaseUrl()
    {
        var configured = configuration["Loki:Url"] ?? configuration["Loki:BaseUrl"];
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return configured.TrimEnd('/');
        }

        var port = Environment.GetEnvironmentVariable("MARS_PORT_LOKI");
        if (!string.IsNullOrWhiteSpace(port))
        {
            return $"http://localhost:{port.Trim()}";
        }

        return "http://loki:3100";
    }

    private static IReadOnlyList<ServiceLog> Parse(JsonElement root)
    {
        var result = new List<ServiceLog>();

        if (
            !root.TryGetProperty("data", out var data)
            || !data.TryGetProperty("result", out var streams)
            || streams.ValueKind != JsonValueKind.Array
        )
        {
            return result;
        }

        foreach (var stream in streams.EnumerateArray())
        {
            var labels = stream.TryGetProperty("stream", out var streamLabels)
                ? streamLabels
                : default;

            var container = GetLabel(labels, "container");
            var serviceName = GetLabel(labels, "service.name");
            var level = GetLabel(labels, "level");
            var activityType = GetLabel(labels, "activity_action");
            var category = GetLabel(labels, "activity_category");
            var outcome = GetLabel(labels, "activity_outcome");
            var platform = GetLabel(labels, "activity_platform");
            var actor = GetLabel(labels, "activity_actor_display_name");

            if (
                !stream.TryGetProperty("values", out var values)
                || values.ValueKind != JsonValueKind.Array
            )
            {
                continue;
            }

            foreach (var value in values.EnumerateArray())
            {
                if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() < 2)
                {
                    continue;
                }

                var timestampText = value[0].GetString();
                var line = value[1].GetString() ?? string.Empty;

                var timestamp = ParseTimestamp(timestampText);
                var parsedLine = ParseLine(line);

                result.Add(
                    new ServiceLog
                    {
                        Timestamp = timestamp,
                        Level = string.IsNullOrWhiteSpace(level) ? "Information" : level,
                        Service = string.IsNullOrWhiteSpace(serviceName) ? container : serviceName,
                        Message = parsedLine.Message,
                        RawMessage = line,
                        ActivityType = string.IsNullOrWhiteSpace(activityType)
                            ? null
                            : activityType,
                        Category = string.IsNullOrWhiteSpace(category) ? null : category,
                        Outcome = string.IsNullOrWhiteSpace(outcome) ? null : outcome,
                        ActorDisplayName = ResolveActor(parsedLine, actor),
                        Platform = platform,
                    }
                );
            }
        }

        return result.OrderByDescending(item => item.Timestamp).ToList();
    }

    /// <summary>
    /// Приводит строку Loki к отображаемому тексту. Alloy по умолчанию пересылает
    /// OTLP-запись JSON-объектом, поэтому тело записи извлекается из поля body,
    /// а для обычных строк сохраняется прежний разбор префикса актора.
    /// </summary>
    private static ParsedLogLine ParseLine(string line)
    {
        var trimmed = line.TrimStart();
        if (trimmed.StartsWith('{'))
        {
            return ParseJsonLine(line);
        }

        var match = ActorPrefixPattern.Match(line);

        return match.Success
            ? new ParsedLogLine(match.Groups["message"].Value, match.Groups["actor"].Value, null)
            : new ParsedLogLine(line, null, null);
    }

    /// <summary>
    /// Разбирает JSON-запись без исключений: битый или слишком крупный объект,
    /// отсутствие body и нестроковое body дают исходную строку.
    /// </summary>
    private static ParsedLogLine ParseJsonLine(string line)
    {
        if (line.Length > MaxJsonLineLength)
        {
            return new ParsedLogLine(line, null, null);
        }

        try
        {
            using var document = JsonDocument.Parse(line);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return new ParsedLogLine(line, null, null);
            }

            var root = document.RootElement;
            var text = GetStringProperty(root, "body");

            string? summary = null;
            string? actorAttribute = null;
            if (
                root.TryGetProperty("attributes", out var attributes)
                && attributes.ValueKind == JsonValueKind.Object
            )
            {
                summary = GetStringProperty(attributes, "activity_summary");
                actorAttribute = GetStringProperty(attributes, "activity_actor_display_name");
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                text = string.IsNullOrWhiteSpace(summary) ? line : summary;
            }

            var match = ActorPrefixPattern.Match(text);

            // Ветки plain и JSON должны отдавать одинаковый Message: актор
            // уходит в ActorDisplayName, а текст — без префикса [actor].
            var message = match.Success ? match.Groups["message"].Value : text;
            var actor = match.Success ? match.Groups["actor"].Value : null;

            return new ParsedLogLine(message, actor, actorAttribute);
        }
        catch (JsonException)
        {
            return new ParsedLogLine(line, null, null);
        }
    }

    /// <summary>
    /// Актор берётся из префикса текста, затем из атрибута записи, затем из лейблов
    /// потока Loki.
    /// </summary>
    private static string ResolveActor(ParsedLogLine parsedLine, string streamActor)
    {
        if (!string.IsNullOrWhiteSpace(parsedLine.Actor))
        {
            return parsedLine.Actor;
        }

        if (!string.IsNullOrWhiteSpace(parsedLine.ActorAttribute))
        {
            return parsedLine.ActorAttribute;
        }

        return streamActor;
    }

    private static string? GetStringProperty(JsonElement element, string name)
    {
        return
            element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private readonly record struct ParsedLogLine(
        string Message,
        string? Actor,
        string? ActorAttribute
    );

    private static DateTime ParseTimestamp(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return DateTime.UtcNow;
        }

        var digits = value.Length >= 13 ? value[..13] : value.PadRight(13, '0');

        if (long.TryParse(digits, out var milliseconds))
        {
            return DateTimeOffset.FromUnixTimeMilliseconds(milliseconds).UtcDateTime;
        }

        return DateTime.UtcNow;
    }

    private static string GetLabel(JsonElement labels, string name)
    {
        if (labels.ValueKind != JsonValueKind.Object)
        {
            return string.Empty;
        }

        if (labels.TryGetProperty(name, out var value))
        {
            return value.GetString() ?? string.Empty;
        }

        return string.Empty;
    }
}
