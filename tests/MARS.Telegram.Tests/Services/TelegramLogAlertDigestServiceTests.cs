using System.Net;
using System.Text;
using System.Text.Json;
using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Application.Logging;
using MARS.Telegram.Application.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace MARS.Telegram.Tests.Services;

public class TelegramLogAlertDigestServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 10, 30, 0, TimeSpan.Zero);

    [Fact]
    public void LogAlertPeriod_Парсит_Секунды_Минуты_Часы_Дни()
    {
        Assert.Equal(TimeSpan.FromSeconds(15), LogAlertPeriod.Parse("15s").Duration);
        Assert.Equal(TimeSpan.FromMinutes(30), LogAlertPeriod.Parse("30m").Duration);
        Assert.Equal(TimeSpan.FromHours(12), LogAlertPeriod.Parse("12h").Duration);
        Assert.Equal(TimeSpan.FromDays(1), LogAlertPeriod.Parse("1d").Duration);
        Assert.Equal("12h", LogAlertPeriod.Parse(null).Value);
        Assert.Equal("12h", LogAlertPeriod.Parse("  ").Value);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("0h")]
    [InlineData("12")]
    [InlineData("12w")]
    public void LogAlertPeriod_Отклоняет_Некорректное_Значение(string value)
    {
        Assert.Throws<FormatException>(() => LogAlertPeriod.Parse(value));
    }

    [Fact]
    public void DelayToNextBoundary_Выравнивает_По_Границам_Периода()
    {
        Assert.Equal(
            TimeSpan.FromMinutes(90),
            TelegramLogAlertDigestService.DelayToNextBoundary(
                Now,
                LogAlertPeriod.Parse("12h").Duration
            )
        );
        Assert.Equal(
            TimeSpan.FromMinutes(30),
            TelegramLogAlertDigestService.DelayToNextBoundary(
                Now,
                LogAlertPeriod.Parse("30m").Duration
            )
        );
        Assert.Equal(
            TimeSpan.FromHours(12),
            TelegramLogAlertDigestService.DelayToNextBoundary(
                new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero),
                LogAlertPeriod.Parse("12h").Duration
            )
        );
    }

    [Fact]
    public async Task Digest_Отправляет_Одну_Сводку_По_Активным_Лог_Алертам()
    {
        var alertsJson = """
            [
              {
                "labels": {
                  "alert_type": "log",
                  "alertname": "MarsLogError",
                  "container": "commands",
                  "level": "Error"
                },
                "annotations": {
                  "__values__": "{\"B\":2}",
                  "summary": "Ошибки в журнале commands: 2",
                  "description": "За 12h записей: 2. Grafana Explore: http://localhost:9155/grafana/explore?left=%7B%7D"
                },
                "status": { "state": "active" }
              },
              {
                "labels": {
                  "alert_type": "log",
                  "alertname": "MarsLogError",
                  "container": "you-tube",
                  "level": "Error"
                },
                "annotations": {
                  "__values__": "{\"B\":1}",
                  "summary": "Ошибки в журнале you-tube: 1",
                  "description": "За 12h записей: 1. Grafana Explore: http://localhost:9155/grafana/explore?left=%7B%7D"
                },
                "status": { "state": "active" }
              },
              {
                "labels": { "alertname": "MarsContainerHighCpu" },
                "annotations": {},
                "status": { "state": "active" }
              }
            ]
            """;
        var sender = new Mock<ITelegramMessageSender>();
        sender
            .Setup(instance =>
                instance.SendHtmlToChatsAsync(
                    It.IsAny<IReadOnlyList<long>>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(1);
        var service = CreateService(alertsJson, sender.Object);

        var sent = await service.SendDigestAsync(
            LogAlertPeriod.Parse("12h"),
            TestContext.Current.CancellationToken
        );

        Assert.True(sent);
        sender.Verify(
            instance =>
                instance.SendHtmlToChatsAsync(
                    It.IsAny<IReadOnlyList<long>>(),
                    It.Is<string>(text =>
                        text.Contains(
                            "Службы: commands 2, you-tube 1 (всего 3)",
                            StringComparison.Ordinal
                        )
                        && text.Contains(">Все ошибки за 12h</a>", StringComparison.Ordinal)
                        && !text.Contains("Ошибки в журнале commands", StringComparison.Ordinal)
                        && !text.Contains("MarsContainerHighCpu", StringComparison.Ordinal)
                    ),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task Digest_Не_Отправляет_Пустую_Сводку()
    {
        var sender = new Mock<ITelegramMessageSender>();
        var service = CreateService("[]", sender.Object);

        var sent = await service.SendDigestAsync(
            LogAlertPeriod.Parse("12h"),
            TestContext.Current.CancellationToken
        );

        Assert.False(sent);
        sender.VerifyNoOtherCalls();
    }

    private static TelegramLogAlertDigestService CreateService(
        string alertsJson,
        ITelegramMessageSender sender
    )
    {
        var httpClient = new HttpClient(new StaticJsonHandler(alertsJson))
        {
            BaseAddress = new Uri("http://alertmanager:9093/"),
        };

        return new TelegramLogAlertDigestService(
            new AlertmanagerAlertsClient(httpClient),
            sender,
            Options.Create(
                new TelegramConfiguration
                {
                    BotToken = "token",
                    LogChatIds = [-100123],
                    LogAlertPeriod = "12h",
                }
            ),
            new FixedTimeProvider(Now),
            NullLogger<TelegramLogAlertDigestService>.Instance
        );
    }

    private sealed class StaticJsonHandler(string json) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            Assert.Contains(
                "/api/v2/alerts",
                request.RequestUri!.AbsoluteUri,
                StringComparison.Ordinal
            );

            return Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json"),
                }
            );
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
