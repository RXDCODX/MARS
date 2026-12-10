using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Application.PyroAlerts;
using MARS.Telegram.Infrastructure.MTProto.BotService;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.Telegram.Infrastructure.MTProto.PyroAlerts;

/// <summary>
/// Периодически сверяет состав донатного чата с базой.
/// </summary>
/// <remarks>
/// События участников могут не дойти после рестарта или обрыва соединения;
/// полная сверка возвращает базу к фактическому составу чата. Запускается с
/// задержкой, чтобы бот успел войти.
/// </remarks>
public sealed class PyroAlertsMembershipSyncService(
    ITelegramBotSession botSession,
    IOptions<TelegramConfiguration> options,
    PyroAlertsAccessService accessService,
    TimeProvider timeProvider,
    ILogger<PyroAlertsMembershipSyncService> logger
) : BackgroundService
{
    private static readonly TimeSpan StartupDelay = TimeSpan.FromSeconds(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (options.Value.PyroAlertsChatId is null)
        {
            logger.LogInformation("PyroAlerts: донатный чат не задан, сверка состава выключена");
            return;
        }

        try
        {
            await Task.Delay(StartupDelay, timeProvider, stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                await SyncAsync(stoppingToken);

                var interval = TimeSpan.FromMinutes(
                    Math.Max(1, options.Value.PyroAlertsSyncIntervalMinutes)
                );
                await Task.Delay(interval, timeProvider, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Штатная остановка хоста.
        }
    }

    /// <summary>Одна полная сверка. Публичный — для тестов и ручного запуска.</summary>
    public async Task SyncAsync(CancellationToken cancellationToken = default)
    {
        if (options.Value.PyroAlertsChatId is not { } configuredChatId)
        {
            return;
        }

        try
        {
            var connection = await botSession.GetAsync(cancellationToken);
            var channel = await connection.ResolveChannelAsync(
                PyroAlertsChatId.ToNative(configuredChatId),
                cancellationToken
            );
            if (channel is null)
            {
                logger.LogWarning(
                    "PyroAlerts: не удалось разрешить донатный чат, сверка пропущена"
                );
                return;
            }

            var members = await connection.GetChannelParticipantsAsync(channel, cancellationToken);
            var present = members.Select(member => member.UserId).ToHashSet();

            foreach (var member in members)
            {
                await accessService.ApplyMembershipAsync(
                    member.UserId,
                    member.DisplayName,
                    isMember: true,
                    cancellationToken
                );
            }

            var tracked = await accessService.GetChatMembersAsync(cancellationToken);
            foreach (var userId in tracked.Where(id => !present.Contains(id)))
            {
                await accessService.ApplyMembershipAsync(
                    userId,
                    name: null,
                    isMember: false,
                    cancellationToken
                );
            }

            logger.LogInformation(
                "PyroAlerts: состав донатного чата сверен, участников {Count}",
                members.Count
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "PyroAlerts: не удалось сверить состав донатного чата");
        }
    }
}
