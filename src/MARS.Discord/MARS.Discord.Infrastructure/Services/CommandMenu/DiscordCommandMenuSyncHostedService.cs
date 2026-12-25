using System.Diagnostics.CodeAnalysis;
using MARS.Discord.Infrastructure.Observability;

namespace MARS.Discord.Infrastructure.Services.CommandMenu;

/// <summary>
/// Публикует меню slash-команд при старте и обновляет его, пока работает хост.
/// </summary>
/// <remarks>
/// Неудачная попытка повторяется через полминуты, удачная — через несколько
/// часов, чтобы меню не отставало от каталога MARS.Commands. Публикация не
/// зависит от готовности gateway: пока Discord не подключён, ошибка приводит к
/// повтору, а не к остановке фонового сервиса.
/// </remarks>
[ExcludeFromCodeCoverage]
public sealed class DiscordCommandMenuSyncHostedService(
    IDiscordCommandMenuPublisher publisher,
    ILogger<DiscordCommandMenuSyncHostedService> logger,
    TimeProvider timeProvider
) : BackgroundService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(30);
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
                    "Меню slash-команд Discord не синхронизировано; повтор через {Seconds} с. ({Error})",
                    RetryDelay.TotalSeconds,
                    DiscordLogSanitizer.Describe(exception)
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
