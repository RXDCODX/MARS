using System.Text.RegularExpressions;
using MARS.Shared.Constants.Telegram;
using MARS.Telegram.Application.Logging;
using MARS.Telegram.Models;

namespace MARS.Telegram.Tests.Services;

public class TelegramAlertFormatterTests
{
    [Fact]
    public void Пустой_Запрос_Не_Падает()
    {
        var text = TelegramAlertFormatter.Format(null);
        Assert.False(string.IsNullOrWhiteSpace(text));
    }

    [Fact]
    public void Firing_Содержит_Имя_Алерта_И_Аннотации()
    {
        var request = new TelegramAlertWebhookRequest
        {
            Status = "firing",
            CommonLabels = new Dictionary<string, string>
            {
                ["alertname"] = "MarsContainerHighCpu",
                ["service"] = "twitch-core",
                ["instance"] = "twitch-core",
            },
            Alerts =
            [
                new TelegramAlertWebhookItem
                {
                    Status = "firing",
                    Labels = new Dictionary<string, string>
                    {
                        ["alertname"] = "MarsContainerHighCpu",
                        ["service"] = "twitch-core",
                        ["instance"] = "twitch-core",
                    },
                    Annotations = new Dictionary<string, string>
                    {
                        ["summary"] = "Ошибки в журнале",
                        ["description"] = "За последние 5 минут: 3.",
                    },
                },
            ],
        };

        var text = TelegramAlertFormatter.Format(request);

        Assert.Contains("🚨", text);
        Assert.Contains("MarsContainerHighCpu", text);
        Assert.Contains("twitch-core", text);
        Assert.Contains("Ошибки в журнале", text);
        Assert.Contains("За последние 5 минут", text);
    }

    [Fact]
    public void Лог_Алерт_Содержит_Только_Сводку_И_Ссылку()
    {
        const string url =
            "http://localhost:9155/grafana/explore?left=%7B%22datasource%22%3A%22loki%22%7D";
        var request = new TelegramAlertWebhookRequest
        {
            Status = "firing",
            Alerts =
            [
                new TelegramAlertWebhookItem
                {
                    Status = "firing",
                    Labels = new Dictionary<string, string>
                    {
                        ["alert_type"] = "log",
                        ["alertname"] = "MarsLogError",
                        ["container"] = "commands",
                        ["level"] = "Error",
                    },
                    Annotations = new Dictionary<string, string>
                    {
                        ["__values__"] = "{\"B\":3}",
                        ["summary"] = "Ошибки в журнале commands: 3 за 12h",
                        ["description"] = $"За 12h записей: 3. Grafana Explore: {url}",
                    },
                    StartsAt = new DateTimeOffset(2026, 12, 25, 7, 16, 0, TimeSpan.Zero),
                },
            ],
        };

        var text = TelegramAlertFormatter.Format(request, LogAlertPeriod.Parse("12h"));

        Assert.Contains("🚨 Алерт", text);
        Assert.Contains("Уровень: Error", text);
        Assert.Contains("Службы: commands 3 (всего 3)", text);
        Assert.Contains(">Все ошибки за 12h</a>", text);
        Assert.DoesNotContain("Ошибки в журнале commands", text);
        Assert.DoesNotContain("За 12h записей", text);
        Assert.DoesNotContain("С 2026-12-25", text);
        Assert.DoesNotContain("---", text);
    }

    [Fact]
    public void Лог_Алерт_Ссылка_Использует_Период()
    {
        const string url =
            "http://localhost:9155/grafana/explore?left=%7B%22datasource%22%3A%22loki%22%7D";
        var request = new TelegramAlertWebhookRequest
        {
            Status = "resolved",
            Alerts =
            [
                new TelegramAlertWebhookItem
                {
                    Status = "resolved",
                    Labels = new Dictionary<string, string>
                    {
                        ["alert_type"] = "log",
                        ["alertname"] = "MarsLogError",
                        ["container"] = "commands",
                        ["level"] = "Error",
                    },
                    Annotations = new Dictionary<string, string>
                    {
                        ["description"] = $"Grafana Explore: {url}",
                    },
                },
            ],
        };

        var text = TelegramAlertFormatter.Format(request, LogAlertPeriod.Parse("30m"));

        Assert.Contains("✅ Восстановлено", text);
        Assert.Contains(">Все ошибки за 30m</a>", text);

        var href = Regex
            .Match(text, @"<a href=""(?<url>[^""]+)"">Все ошибки за 30m</a>")
            .Groups["url"]
            .Value;
        var decoded = Uri.UnescapeDataString(href);

        Assert.Contains("\"range\":{\"from\":\"now-30m\",\"to\":\"now\"}", decoded);
    }

    [Fact]
    public void Resolved_Содержит_Галочку()
    {
        var request = new TelegramAlertWebhookRequest
        {
            Status = "resolved",
            Alerts = [new TelegramAlertWebhookItem { Status = "resolved" }],
        };

        var text = TelegramAlertFormatter.Format(request);

        Assert.Contains("✅", text);
    }

    [Theory]
    [InlineData("container")]
    [InlineData("service_name")]
    public void Служба_Берётся_Из_Запасных_Меток(string label)
    {
        var request = new TelegramAlertWebhookRequest
        {
            Status = "firing",
            Alerts =
            [
                new TelegramAlertWebhookItem
                {
                    Status = "firing",
                    Labels = new Dictionary<string, string> { [label] = "twitch-core" },
                },
            ],
        };

        var text = TelegramAlertFormatter.Format(request);

        Assert.Contains("Службы: twitch-core 1", text);
    }

    [Fact]
    public void Уровень_Берётся_Из_Меток_Алерта()
    {
        var request = new TelegramAlertWebhookRequest
        {
            Status = "firing",
            Alerts =
            [
                new TelegramAlertWebhookItem
                {
                    Status = "firing",
                    Labels = new Dictionary<string, string> { ["level"] = "Error" },
                },
            ],
        };

        var text = TelegramAlertFormatter.Format(request);

        Assert.Contains("Уровень: Error", text);
    }

    /// <summary>
    /// Группа по имени алерта сходится из разных служб: в сообщении должна быть
    /// сводка по уровням и службам со счётчиками, иначе по чату не понять
    /// масштаб всплеска. Шапки с одной категорией при этом быть не должно.
    /// </summary>
    [Fact]
    public void Статистика_Считает_Уровни_И_Службы()
    {
        var request = new TelegramAlertWebhookRequest
        {
            Status = "firing",
            Alerts =
            [
                Alert("media-storage", "Error", 3),
                Alert("media-storage", "Error", 1),
                Alert("twitch-core", "Fatal", 2),
            ],
        };

        var text = TelegramAlertFormatter.Format(request);

        Assert.Contains("Уровни: Error 4, Fatal 2", text);
        Assert.Contains("Службы: media-storage 4, twitch-core 2 (всего 6)", text);
        Assert.DoesNotContain("Категория:", text);
    }

    [Fact]
    public void Длинный_Текст_Обрезается_До_Лимита()
    {
        var request = new TelegramAlertWebhookRequest
        {
            Status = "firing",
            Alerts =
            [
                new TelegramAlertWebhookItem
                {
                    Status = "firing",
                    Annotations = new Dictionary<string, string>
                    {
                        ["description"] = new string('x', 5000),
                    },
                },
            ],
        };

        var text = TelegramAlertFormatter.Format(request);

        Assert.True(text.Length <= TelegramAlertFormatterConstants.MaxMessageLength);
    }

    [Fact]
    public void Ссылка_Grafana_Explore_Прячется_В_Текст()
    {
        const string url =
            "http://localhost:9155/grafana/explore?left=%7B%22datasource%22%3A%22loki%22%7D";
        const string clickableUrl =
            "http://127.0.0.1:9155/grafana/explore?left=%7B%22datasource%22%3A%22loki%22%7D";
        var request = new TelegramAlertWebhookRequest
        {
            Status = "firing",
            Alerts =
            [
                new TelegramAlertWebhookItem
                {
                    Status = "firing",
                    Annotations = new Dictionary<string, string>
                    {
                        ["description"] = $"За последнюю минуту: 1. Grafana Explore: {url}",
                    },
                },
            ],
        };

        var text = TelegramAlertFormatter.Format(request);

        Assert.Contains($"<a href=\"{clickableUrl}\">Grafana Explore</a>", text);
        Assert.DoesNotContain($": {url}", text);
    }

    /// <summary>
    /// Telegram не делает кликабельными ссылки с хостом без точки, поэтому
    /// localhost подменяется на 127.0.0.1; чужой хост, даже начинающийся с
    /// «localhost», остаётся как есть.
    /// </summary>
    [Theory]
    [InlineData("http://grafana.example.org:6001/grafana/explore")]
    [InlineData("http://localhost.example.org:6001/grafana/explore")]
    public void Не_Локальный_Хост_Не_Подменяется(string url)
    {
        var request = new TelegramAlertWebhookRequest
        {
            Status = "firing",
            Alerts =
            [
                new TelegramAlertWebhookItem
                {
                    Status = "firing",
                    Annotations = new Dictionary<string, string>
                    {
                        ["description"] = $"Grafana Explore: {url}",
                    },
                },
            ],
        };

        var text = TelegramAlertFormatter.Format(request);

        Assert.Contains($"<a href=\"{url}\">Grafana Explore</a>", text);
    }

    /// <summary>
    /// Общая ссылка ведёт в Explore на все ошибки за период: адрес берётся из
    /// ссылки аннотации, а запрос не сужается до одной категории.
    /// </summary>
    [Fact]
    public void Общая_Ссылка_На_Ошибки_Собирается_Из_Адреса_Аннотации()
    {
        const string url =
            "http://localhost:9155/grafana/explore?left=%7B%22datasource%22%3A%22loki%22%7D";
        var request = new TelegramAlertWebhookRequest
        {
            Status = "firing",
            Alerts =
            [
                new TelegramAlertWebhookItem
                {
                    Status = "firing",
                    Annotations = new Dictionary<string, string>
                    {
                        ["description"] = $"Grafana Explore: {url}",
                    },
                },
            ],
        };

        var text = TelegramAlertFormatter.Format(request);

        Assert.Contains(">Все ошибки за 12h</a>", text);

        var href = Regex
            .Match(text, @"<a href=""(?<url>[^""]+)"">Все ошибки за 12h</a>")
            .Groups["url"]
            .Value;
        var decoded = Uri.UnescapeDataString(href);

        Assert.StartsWith("http://127.0.0.1:9155/grafana/explore?left=", href);
        Assert.Contains("\"expr\":\"{level=~\\u0022Error|Fatal\\u0022}\"", decoded);
        Assert.Contains("\"range\":{\"from\":\"now-12h\",\"to\":\"now\"}", decoded);
    }

    private static TelegramAlertWebhookItem Alert(string service, string level, int count) =>
        new()
        {
            Status = "firing",
            Labels = new Dictionary<string, string> { ["service"] = service, ["level"] = level },
            Annotations = new Dictionary<string, string>
            {
                ["__values__"] = $"{{\"B\":{count},\"C\":{count}}}",
            },
        };

    [Fact]
    public void Аннотации_Экранируются()
    {
        var request = new TelegramAlertWebhookRequest
        {
            Status = "firing",
            Alerts =
            [
                new TelegramAlertWebhookItem
                {
                    Status = "firing",
                    Annotations = new Dictionary<string, string>
                    {
                        ["summary"] = "<b>не тег</b> & просто текст",
                    },
                },
            ],
        };

        var text = TelegramAlertFormatter.Format(request);

        Assert.Contains("&lt;b&gt;не тег&lt;/b&gt; &amp; просто текст", text);
    }
}
