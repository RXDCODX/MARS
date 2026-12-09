using MARS.MediaStorage.Application.MemoryStorage;
using MARS.MediaStorage.Application.Storage;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.MediaStorage.Host.Services;

/// <summary>
/// Убирает из памяти файлы с истёкшим TTL и файлы, которые никто не запросил.
/// </summary>
/// <remarks>
/// Удаление по первому GET заменено на отсроченное: оверлеев и перезагрузок
/// страницы может быть несколько, и второй запрос раньше получал 400 на уже
/// удалённый файл.
/// </remarks>
public sealed class MemoryFileSweeper(
    IOptions<MediaStorageOptions> options,
    TimeProvider timeProvider,
    ILogger<MemoryFileSweeper> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(
            Math.Max(1, options.Value.MemoryCleanupIntervalSeconds)
        );

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(interval, timeProvider, stoppingToken);

                var removed = await MemoryStorage.SweepExpiredAsync(
                    timeProvider.GetUtcNow(),
                    options.Value.MemoryFileTtl,
                    options.Value.MemoryFileMaxAge
                );

                if (removed > 0)
                {
                    logger.LogDebug("Из memory-хранилища удалено файлов: {Count}", removed);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Штатная остановка хоста.
        }
    }
}
