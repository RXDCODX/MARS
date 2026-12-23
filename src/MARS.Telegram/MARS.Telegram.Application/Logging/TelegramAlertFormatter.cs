using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using MARS.Telegram.Models;
using static MARS.Shared.Constants.Telegram.TelegramAlertFormatterConstants;

namespace MARS.Telegram.Application.Logging;

/// <summary>
/// Формирование текста алерта Prometheus/Alertmanager для чата.
/// </summary>
/// <remarks>
/// Сообщение читает человек в чате, поэтому здесь важны имя алерта, служба,
/// инстанс и аннотации. Текст аннотаций содержит произвольные символы, поэтому
/// он экранируется, а разметку добавляем только сами: ссылку Grafana Explore
/// прячем в текст «Grafana Explore», иначе длинный URL занимает пол-сообщения.
/// </remarks>
public static class TelegramAlertFormatter
{
    private const int MaxAlerts = 10;

    private const string LoopbackAddress = "127.0.0.1";

    /// <summary>Ссылка Grafana Explore из аннотации описания.</summary>
    private static readonly Regex ExploreLink = new(
        @"Grafana Explore: (https?://\S+)",
        RegexOptions.Compiled
    );

    /// <summary>Хост localhost в начале адреса.</summary>
    /// <remarks>
    /// Telegram не делает кликабельной inline-ссылку с хостом без точки:
    /// сущность text_link молча снимается сервером, и «Grafana Explore»
    /// остаётся обычным текстом. 127.0.0.1 ведёт туда же и кликабелен.
    /// </remarks>
    private static readonly Regex LocalhostHost = new(
        @"^(https?://)localhost(?=[:/?#]|$)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase
    );

    public static string Format(TelegramAlertWebhookRequest? request)
    {
        var result = new StringBuilder();

        var status = (request?.Status ?? string.Empty).Trim().ToLowerInvariant();
        var resolved = string.Equals(status, "resolved", StringComparison.Ordinal);

        result.Append(resolved ? "✅ Восстановлено" : "🚨 Алерт");
        result.Append(": ");
        result.Append(AlertName(request));
        result.Append('\n');

        var service = FirstLabel(request, "service");
        var instance = FirstLabel(request, "instance");
        var level = FirstLabel(request, "level");
        var category = FirstLabel(request, "category");

        if (!string.IsNullOrWhiteSpace(service))
        {
            result.Append("Служба: ");
            result.Append(service);
            result.Append('\n');
        }

        if (!string.IsNullOrWhiteSpace(instance))
        {
            result.Append("Инстанс: ");
            result.Append(instance);
            result.Append('\n');
        }

        if (!string.IsNullOrWhiteSpace(level))
        {
            result.Append("Уровень: ");
            result.Append(level);
            result.Append('\n');
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            result.Append("Категория: ");
            result.Append(category);
            result.Append('\n');
        }

        var alerts = request?.Alerts ?? [];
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
                string.Format(CultureInfo.InvariantCulture, "(+{0} ещё)\n", alerts.Count - shown)
            );
        }

        var text = result.ToString();

        if (text.Length > MaxMessageLength)
        {
            text = string.Concat(text.AsSpan(0, MaxMessageLength - 1), "…");
        }

        return ToHtml(text);
    }

    /// <summary>
    /// Экранирует текст и прячет ссылку Grafana Explore в короткую подпись.
    /// </summary>
    /// <remarks>
    /// Экранирование идёт до поиска ссылки, поэтому URL в атрибуте остаётся
    /// экранированным («&amp;amp;» вместо «&amp;») и разбирается обратно на
    /// отправке; произвольные «&lt;» из аннотаций тегами не станут.
    /// </remarks>
    private static string ToHtml(string text) =>
        ExploreLink.Replace(Escape(text), static match => Link(match.Groups[1].Value));

    /// <summary>
    /// Ссылка с короткой подписью и кликабельным адресом: длинный URL иначе
    /// занимает пол-сообщения, а localhost Telegram не считает ссылкой.
    /// </summary>
    private static string Link(string url)
    {
        var href = LocalhostHost.Replace(
            url,
            static match => match.Groups[1].Value + LoopbackAddress
        );

        return $"<a href=\"{href}\">Grafana Explore</a>";
    }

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

    private static string FirstLabel(TelegramAlertWebhookRequest? request, string key)
    {
        var keys = key == "service" ? new[] { key, "container", "service_name" } : new[] { key };

        foreach (var currentKey in keys)
        {
            var result = Value(request?.CommonLabels ?? [], currentKey);

            if (string.IsNullOrWhiteSpace(result) && request?.Alerts.Count > 0)
            {
                result = Value(request.Alerts[0].Labels, currentKey);
            }

            if (string.IsNullOrWhiteSpace(result))
            {
                result = Value(request?.GroupLabels ?? [], currentKey);
            }

            if (!string.IsNullOrWhiteSpace(result))
            {
                return result;
            }
        }

        return string.Empty;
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
