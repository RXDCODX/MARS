using MARS.Shared.Constants.Twitch;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MARS.Twitch.Infrastructure.Services.VoiceClips;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class VoiceClipNotificationWorker(
    VoiceClipNotificationProcessor processor,
    ILogger<VoiceClipNotificationWorker> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(VoiceClipConstants.NotificationPollIntervalSeconds);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await processor.ProcessPendingAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Ошибка обработки уведомлений о голосовых клипах");
            }

            try
            {
                await Task.Delay(interval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
