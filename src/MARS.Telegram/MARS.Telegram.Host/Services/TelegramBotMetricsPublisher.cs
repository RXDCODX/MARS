using MARS.Platform.Infrastructure.Observability.Telemetry;
using MARS.Shared.Kernel.Observability;
using MARS.Telegram.Application.Models;
using MARS.Telegram.Infrastructure.MTProto.BotService;
using Microsoft.Extensions.Hosting;

namespace MARS.Telegram.Host.Services;

/// <summary>
/// Публикует состояние подключения бота: метрику для алертов и запись бизнес-активности
/// на каждый авторитетный переход.
/// </summary>
/// <remarks>
/// Живёт в Host, а не в Infrastructure.MTProto: метрики и журнал бизнес-активности —
/// сквозная инфраструктура, и слой MTProto не должен ради одного gauge зависеть от
/// телеметрии платформы.
/// </remarks>
public sealed class TelegramBotMetricsPublisher(
    ITelegramBotSession session,
    IBusinessActivityLogger activity,
    ILogger<TelegramBotMetricsPublisher> logger
) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        session.StateChanged += OnStateChanged;
        PublishMetric(session.State);

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        session.StateChanged -= OnStateChanged;

        return Task.CompletedTask;
    }

    private void OnStateChanged(TelegramConnectionState state)
    {
        try
        {
            PublishMetric(state);
            LogTransition(state);
        }
        catch (Exception exception)
        {
            // Подписчик не должен мешать циклу подключения: метрика и журнал —
            // вспомогательные, а смена состояния уже состоялась.
            logger.LogWarning(exception, "Не удалось опубликовать состояние подключения бота");
        }
    }

    private static void PublishMetric(TelegramConnectionState state) =>
        MarsMetrics.TelegramBotConnected.Add(state == TelegramConnectionState.Connected ? 1 : 0);

    private void LogTransition(TelegramConnectionState state)
    {
        switch (state)
        {
            case TelegramConnectionState.Connected:
                activity.Log(
                    new BusinessActivity
                    {
                        Category = "telegram-bot",
                        Action = "connected",
                        Outcome = BusinessActivityOutcome.Succeeded,
                        ActorType = "system",
                        Summary = "Бот подключён к Telegram и принимает обновления",
                    }
                );
                break;

            case TelegramConnectionState.Disconnected:
                activity.Log(
                    new BusinessActivity
                    {
                        Category = "telegram-bot",
                        Action = "disconnected",
                        Outcome = BusinessActivityOutcome.Failed,
                        Level = BusinessActivityLevel.Error,
                        ActorType = "system",
                        Summary =
                            "Подключение бота к Telegram потеряно, выполняется переподключение",
                    }
                );
                break;

            case TelegramConnectionState.AwaitingAuth:
                activity.Log(
                    new BusinessActivity
                    {
                        Category = "telegram-bot",
                        Action = "authorization-required",
                        Outcome = BusinessActivityOutcome.Rejected,
                        ActorType = "system",
                        Summary = "Telegram требует повторной авторизации бота",
                    }
                );
                break;

            default:
                // Connecting — промежуточное состояние, отдельной активности не заслуживает.
                break;
        }
    }
}
