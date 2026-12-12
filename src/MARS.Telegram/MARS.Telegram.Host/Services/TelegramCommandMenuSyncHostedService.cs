using System.Diagnostics.CodeAnalysis;
using MARS.Telegram.Host.Services.BotApi;

namespace MARS.Telegram.Host.Services;

/// <summary>
/// Публикует меню команд бота при старте и обновляет его, пока работает хост.
/// </summary>
/// <remarks>
/// Раньше синхронизация делалась ровно один раз и не дожидалась ни подключения,
/// ни готовности MARS.Commands: единственная неудача оставляла бота без меню до
/// перезапуска службы. Публикация через Bot API не зависит от MTProto-сессии,
/// поэтому повтор безопасен: неудачная попытка повторяется через полминуты, а
/// удачная — через несколько часов, чтобы меню не отставало от каталога команд.
/// </remarks>
[ExcludeFromCodeCoverage]
public sealed class TelegramCommandMenuSyncHostedService(
    ITelegramCommandMenuPublisher publisher,
    ILogger<TelegramCommandMenuSyncHostedService> logger,
    TimeProvider timeProvider
) : BackgroundService
{
    /// <summary>Пауза перед повтором неудачной публикации.</summary>
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(30);

    /// <summary>Как часто повторять успешную публикацию: каталог меняется.</summary>
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromHours(6);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            TimeSpan delay;

            try
            {
                await publisher.PublishAsync(stoppingToken);

                delay = RefreshInterval;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogWarning(
                    exception,
                    "Меню команд бота не опубликовано; повтор через {Seconds} с.",
                    RetryDelay.TotalSeconds
                );

                delay = RetryDelay;
            }

            try
            {
                await Task.Delay(delay, timeProvider, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}
