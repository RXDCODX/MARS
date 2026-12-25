using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Application.Services;
using MARS.Telegram.Models;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.Telegram.Application.Logging;

/// <summary>
/// Периодическая сводка ошибок журналов в Telegram.
/// </summary>
/// <remarks>
/// Alertmanager не умеет присылать отчёт строго по расписанию, поэтому
/// шлёт webhook-события, а сводку по активным лог-алертам раз в период строит
/// эта служба. Тик выровнен по границам периода от Unix epoch (для 12h —
/// 00:00 и 12:00 UTC), чтобы рестарт контейнера не сдвигал расписание.
/// </remarks>
public sealed class TelegramLogAlertDigestService(
    AlertmanagerAlertsClient alertsClient,
    ITelegramMessageSender sender,
    IOptions<TelegramConfiguration> configuration,
    TimeProvider timeProvider,
    ILogger<TelegramLogAlertDigestService> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        LogAlertPeriod period;

        try
        {
            period = LogAlertPeriod.Parse(configuration.Value.LogAlertPeriod);
        }
        catch (FormatException error)
        {
            logger.LogError(error, "Периодическая сводка ошибок не запущена");
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = DelayToNextBoundary(timeProvider.GetUtcNow(), period.Duration);

            try
            {
                await Task.Delay(delay, timeProvider, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }

            try
            {
                await SendDigestAsync(period, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                logger.LogError(
                    error,
                    "Не удалось отправить сводку ошибок за {Period}",
                    period.Value
                );
            }
        }
    }

    /// <summary>
    /// Граница периода от Unix epoch: для 12h это 00:00 и 12:00 UTC.
    /// </summary>
    public static TimeSpan DelayToNextBoundary(DateTimeOffset now, TimeSpan period)
    {
        var periodTicks = period.Ticks;
        var remainder = now.UtcTicks % periodTicks;
        var remainingTicks = remainder == 0 ? periodTicks : periodTicks - remainder;

        return TimeSpan.FromTicks(remainingTicks);
    }

    /// <summary>Строит и отправляет одну сводку по активным лог-алертам.</summary>
    public async Task<bool> SendDigestAsync(
        LogAlertPeriod period,
        CancellationToken cancellationToken
    )
    {
        var activeAlerts = await alertsClient.GetActiveAlertsAsync(cancellationToken);
        var logAlerts = activeAlerts.Where(TelegramAlertFormatter.IsLogAlert).ToList();

        if (logAlerts.Count == 0)
        {
            logger.LogInformation(
                "Сводка ошибок за {Period}: активных лог-алертов нет",
                period.Value
            );
            return false;
        }

        var options = configuration.Value;
        var chats = options.LogChatIds.Length == 0 ? options.AdminIds : options.LogChatIds;

        if (string.IsNullOrWhiteSpace(options.BotToken) || chats.Length == 0)
        {
            logger.LogWarning(
                "Сводка ошибок за {Period} не отправлена: Telegram не настроен",
                period.Value
            );
            return false;
        }

        var alertNames = logAlerts
            .Select(alert =>
                alert.Labels.TryGetValue("alertname", out var name) ? name : string.Empty
            )
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var request = new TelegramAlertWebhookRequest
        {
            Status = "firing",
            Alerts = logAlerts,
            CommonLabels = new Dictionary<string, string>
            {
                ["alertname"] =
                    alertNames.Length > 0 ? string.Join(", ", alertNames) : "MarsLogError",
            },
        };
        var text = TelegramAlertFormatter.Format(request, period);
        var delivered = await sender.SendHtmlToChatsAsync(chats, text, cancellationToken);

        if (delivered == 0)
        {
            logger.LogWarning(
                "Сводка ошибок за {Period} не доставлена ни в один чат",
                period.Value
            );
            return false;
        }

        logger.LogInformation(
            "Сводка ошибок за {Period} отправлена в {Delivered} из {Total} чатов",
            period.Value,
            delivered,
            chats.Length
        );
        return true;
    }
}
