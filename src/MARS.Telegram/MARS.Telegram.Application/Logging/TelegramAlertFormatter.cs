using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using MARS.Telegram.Models;
using static MARS.Shared.Constants.Telegram.TelegramAlertFormatterConstants;

namespace MARS.Telegram.Application.Logging;

/// <summary>
/// Формирование текста алерта Prometheus/Alertmanager для чата.
/// </summary>
/// <remarks>
/// Сообщение читает человек в чате, поэтому здесь важны имя алерта, статистика
/// группы (уровень, службы и число записей) и аннотации. Текст аннотаций
/// содержит произвольные символы, поэтому он экранируется, а разметку добавляем
/// только сами: ссылки прячем в короткие подписи, иначе длинный URL занимает
/// пол-сообщения.
/// </remarks>
public static class TelegramAlertFormatter
{
    private const int MaxAlerts = 10;

    private const string GrafanaLabel = "Grafana Explore";

    /// <summary>Запрос всех ошибок для общей ссылки: те же уровни, что у правил журнала.</summary>
    private const string AllErrorsQuery = "{level=~\"Error|Fatal\"}";

    private const string LogAlertType = "log";

    private const string LoopbackAddress = "127.0.0.1";

    private static readonly HashSet<string> LogAlertNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "MarsLogError",
        "MarsTelegramFatalLog",
    };

    /// <summary>Ссылка Grafana Explore в аннотации алерта.</summary>
    private static readonly Regex GrafanaExploreLink = new(
        $@"{GrafanaLabel}: (https?://\S+)",
        RegexOptions.Compiled
    );

    /// <summary>Ссылки в тексте: из аннотаций и общая ссылка на ошибки.</summary>
    private static readonly Regex TextLink = new(
        $@"({GrafanaLabel}|Все ошибки за [0-9a-z]+): (https?://\S+)",
        RegexOptions.Compiled
    );

    /// <summary>Хост localhost в начале адреса.</summary>
    /// <remarks>
    /// Telegram не делает кликабельной inline-ссылку с хостом без точки:
    /// сущность text_link молча снимается сервером, и подпись остаётся
    /// обычным текстом. 127.0.0.1 ведёт туда же и кликабелен.
    /// </remarks>
    private static readonly Regex LocalhostHost = new(
        @"^(https?://)localhost(?=[:/?#]|$)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase
    );

    public static string Format(
        TelegramAlertWebhookRequest? request,
        LogAlertPeriod? logAlertPeriod = null
    )
    {
        var period = logAlertPeriod ?? LogAlertPeriod.Default;
        var result = new StringBuilder();

        var status = (request?.Status ?? string.Empty).Trim().ToLowerInvariant();
        var resolved = string.Equals(status, "resolved", StringComparison.Ordinal);

        result.Append(resolved ? "✅ Восстановлено" : "🚨 Алерт");
        result.Append(": ");
        result.Append(AlertName(request));
        result.Append('\n');

        var alerts = request?.Alerts ?? [];

        AppendStatistics(result, alerts);
        AppendAllErrorsLink(result, alerts, period);

        // Для лог-правил в чат идёт только сводка за период: подробности по
        // каждой категории остаются в Grafana Explore, а не раздувают сообщение.
        if (!IsLogAlertRequest(request))
        {
            var shown = Math.Min(alerts.Count, MaxAlerts);

            for (var i = 0; i < shown; i++)
            {
                var alert = alerts[i];
                var summary = Value(alert.Annotations, "summary");
                var description = Value(alert.Annotations, "description");

                if (i > 0)
                {
                    result.Append("\n---\n");
                }

                if (!string.IsNullOrWhiteSpace(summary))
                {
                    result.Append(summary);
                    result.Append('\n');
                }

                if (!string.IsNullOrWhiteSpace(description))
                {
                    result.Append(description);
                    result.Append('\n');
                }

                var moment = alert.StartsAt ?? alert.EndsAt;

                if (moment is { } whenValue)
                {
                    result.Append(
                        string.Format(
                            CultureInfo.InvariantCulture,
                            "С {0:yyyy-MM-dd HH:mm:ss} UTC",
                            whenValue.ToUniversalTime()
                        )
                    );
                    result.Append('\n');
                }
            }

            if (alerts.Count > shown)
            {
                result.Append(
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "(+{0} ещё)\n",
                        alerts.Count - shown
                    )
                );
            }
        }

        var text = result.ToString();

        if (text.Length > MaxMessageLength)
        {
            text = string.Concat(text.AsSpan(0, MaxMessageLength - 1), "…");
        }

        return ToHtml(text);
    }

    /// <summary>Алерт из правил журнала (а не произвольный Prometheus-алерт).</summary>
    public static bool IsLogAlert(TelegramAlertWebhookItem alert) =>
        string.Equals(
            Value(alert.Labels, "alert_type"),
            LogAlertType,
            StringComparison.OrdinalIgnoreCase
        ) || LogAlertNames.Contains(Value(alert.Labels, "alertname"));

    /// <summary>Запрос целиком состоит из алертов журнала.</summary>
    public static bool IsLogAlertRequest(TelegramAlertWebhookRequest? request) =>
        request is not null && request.Alerts.Count > 0 && request.Alerts.All(IsLogAlert);

    /// <summary>
    /// Краткая статистика группы: уровень, службы и число записей.
    /// </summary>
    /// <remarks>
    /// Alertmanager группирует по имени алерта, поэтому в одном сообщении
    /// сходятся разные службы и категории: шапка с одной «Службой» врала бы,
    /// а разбивка сразу даёт картину всплеска.
    /// </remarks>
    private static void AppendStatistics(
        StringBuilder result,
        IReadOnlyList<TelegramAlertWebhookItem> alerts
    )
    {
        if (alerts.Count == 0)
        {
            return;
        }

        var stats = alerts.Select(ToStat).ToArray();

        var levels = stats
            .Where(stat => stat.Level.Length > 0)
            .GroupBy(stat => stat.Level, StringComparer.Ordinal)
            .ToArray();

        if (levels.Length == 1)
        {
            result.Append("Уровень: ").Append(levels[0].Key).Append('\n');
        }
        else if (levels.Length > 1)
        {
            result
                .Append("Уровни: ")
                .Append(string.Join(", ", levels.Select(group => $"{group.Key} {Total(group)}")))
                .Append('\n');
        }

        var services = stats
            .Where(stat => stat.Service.Length > 0)
            .GroupBy(stat => stat.Service, StringComparer.Ordinal)
            .ToArray();

        if (services.Length > 0)
        {
            result
                .Append("Службы: ")
                .Append(string.Join(", ", services.Select(group => $"{group.Key} {Total(group)}")))
                .Append(" (всего ")
                .Append(stats.Sum(stat => stat.Count))
                .Append(")\n");
        }
    }

    private static int Total(IEnumerable<AlertStat> stats) => stats.Sum(stat => stat.Count);

    /// <summary>Служба, уровень и число записей одного алерта.</summary>
    private readonly record struct AlertStat(string Service, string Level, int Count);

    private static AlertStat ToStat(TelegramAlertWebhookItem alert) =>
        new(Service(alert), Value(alert.Labels, "level"), RecordCount(alert));

    /// <summary>
    /// Имя службы алерта: метка service, а у старых записей её заменяют
    /// container или service_name.
    /// </summary>
    private static string Service(TelegramAlertWebhookItem alert) =>
        new[] { "service", "container", "service_name" }
            .Select(key => Value(alert.Labels, key))
            .FirstOrDefault(value => value.Length > 0)
        ?? string.Empty;

    /// <summary>
    /// Сколько записей стоит за алертом: Grafana кладёт счётчик
    /// Reduce-выражения B в аннотацию __values__.
    /// </summary>
    private static int RecordCount(TelegramAlertWebhookItem alert) =>
        alert.Annotations.TryGetValue("__values__", out var values)
        && TryCount(values, out var count)
            ? count
            : 1;

    private static bool TryCount(string values, out int count)
    {
        count = 0;

        try
        {
            using var document = JsonDocument.Parse(values);

            return document.RootElement.TryGetProperty("B", out var value)
                && value.TryGetInt32(out count);
        }
        catch (JsonException)
        {
            // Счётчик не разобрался: алерт показываем как одну запись, не теряем.
            return false;
        }
    }

    /// <summary>
    /// Общая ссылка на все ошибки за период. Адрес Grafana берётся из ссылки в
    /// аннотации: отдельная настройка не нужна, а без ссылки нет и адреса.
    /// </summary>
    private static void AppendAllErrorsLink(
        StringBuilder result,
        IReadOnlyList<TelegramAlertWebhookItem> alerts,
        LogAlertPeriod period
    )
    {
        var url = alerts
            .Select(alert => Value(alert.Annotations, "description"))
            .Select(description => GrafanaExploreLink.Match(description))
            .FirstOrDefault(match => match.Success)
            ?.Groups[1]
            .Value;

        var marker = url?.IndexOf("explore?", StringComparison.Ordinal) ?? -1;

        if (url is null || marker < 0)
        {
            return;
        }

        var left = new
        {
            datasource = "loki",
            queries = new[]
            {
                new
                {
                    refId = "A",
                    datasource = new { type = "loki", uid = "loki" },
                    expr = AllErrorsQuery,
                    queryType = "range",
                    editorMode = "code",
                },
            },
            range = new { from = period.ExploreFrom, to = "now" },
        };

        result
            .Append("Все ошибки за ")
            .Append(period.Value)
            .Append(": ")
            .Append(url[..(marker + "explore".Length)])
            .Append("?left=")
            .Append(Uri.EscapeDataString(JsonSerializer.Serialize(left)))
            .Append('\n');
    }

    /// <summary>
    /// Экранирует текст и прячет ссылки в короткие подписи.
    /// </summary>
    /// <remarks>
    /// Экранирование идёт до поиска ссылок, поэтому URL в атрибуте остаётся
    /// экранированным («&amp;amp;» вместо «&amp;») и разбирается обратно на
    /// отправке; произвольные «&lt;» из аннотаций тегами не станут.
    /// </remarks>
    private static string ToHtml(string text) =>
        TextLink.Replace(Escape(text), static match => Link(match));

    private static string Link(Match match) =>
        $"<a href=\"{Clickable(match.Groups[2].Value)}\">{match.Groups[1].Value}</a>";

    /// <summary>Адрес, который Telegram покажет ссылкой: localhost он не считает.</summary>
    private static string Clickable(string url) =>
        LocalhostHost.Replace(url, static match => match.Groups[1].Value + LoopbackAddress);

    /// <summary>
    /// Экранирует только символы разметки: остальной текст (эмодзи, кириллица)
    /// остаётся как есть, иначе сообщение раздувалось бы numeric entities.
    /// </summary>
    private static string Escape(string text) =>
        text.Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;")
            .Replace("\"", "&quot;");

    private static string AlertName(TelegramAlertWebhookRequest? request)
    {
        var result = Value(request?.CommonLabels ?? [], "alertname");

        if (string.IsNullOrWhiteSpace(result) && request?.Alerts.Count > 0)
        {
            result = Value(request.Alerts[0].Labels, "alertname");
        }

        return string.IsNullOrWhiteSpace(result) ? "Alert" : result;
    }

    private static string Value(IDictionary<string, string> source, string key)
    {
        var result = string.Empty;

        if (source.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
        {
            result = value;
        }

        return result;
    }
}
