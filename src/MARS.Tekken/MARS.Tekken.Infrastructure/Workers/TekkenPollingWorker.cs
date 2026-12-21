using MARS.Shared.Constants.Tekken;
using MARS.Tekken.Application.Ports;
using MARS.Tekken.Application.Services;
using MARS.Tekken.Domain.Entities;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MARS.Tekken.Infrastructure.Workers;

/// <summary>Фоновый опрос активной цели с настраиваемым интервалом.</summary>
public sealed class TekkenPollingWorker(
    TekkenService service,
    ITekkenRepository repository,
    TekkenPollSignal signal,
    ILogger<TekkenPollingWorker> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = TimeSpan.FromSeconds(TrackerSettingsConstants.DefaultPollIntervalSeconds);

            try
            {
                var settings = await repository.GetSettingsAsync(stoppingToken);
                delay = TimeSpan.FromSeconds(settings.PollIntervalSeconds);

                var target = await repository.GetTargetAsync(stoppingToken);

                if (target is not null)
                {
                    await service.PollAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Ошибка фонового опроса MARS.Tekken");
            }

            try
            {
                await signal.WaitAsync(delay, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
