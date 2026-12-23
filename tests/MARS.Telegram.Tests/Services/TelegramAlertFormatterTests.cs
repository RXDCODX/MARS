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
                ["alertname"] = "MarsLogError",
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
                        ["alertname"] = "MarsLogError",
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
        Assert.Contains("MarsLogError", text);
        Assert.Contains("twitch-core", text);
        Assert.Contains("Ошибки в журнале", text);
        Assert.Contains("За последние 5 минут", text);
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
            CommonLabels = new Dictionary<string, string> { [label] = "twitch-core" },
        };

        var text = TelegramAlertFormatter.Format(request);

        Assert.Contains("Служба: twitch-core", text);
    }

    [Fact]
    public void Уровень_И_Категория_Берутся_Из_Меток_Алерта_И_Группы()
    {
        var request = new TelegramAlertWebhookRequest
        {
            Status = "firing",
            GroupLabels = new Dictionary<string, string> { ["category"] = "chat" },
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
        Assert.Contains("Категория: chat", text);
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

    /// <summary>
    /// Telegram не делает кликабельными ссылки с хостом без точки, поэтому
    /// localhost подменяется на 127.0.0.1; чужой хост, даже начинающийся с
    /// «localhost», остаётся как есть.
    /// </summary>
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
