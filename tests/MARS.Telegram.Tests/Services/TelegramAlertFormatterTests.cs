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
}
