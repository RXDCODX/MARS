using MARS.YouTube.Application.Ports;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.YouTube.Infrastructure.YtDlp;

/// <summary>
/// Бутстрапит yt-dlp при старте и обновляет его по расписанию.
/// Ошибки сети не роняют сервис: текущая версия остаётся рабочей.
/// </summary>
public sealed class YtDlpUpdateWorker(
    IYtDlpBinaryManager binaryManager,
    IOptions<YouTubeOptions> options,
    ILogger<YtDlpUpdateWorker> logger,
    IYtDlpPluginInstaller? pluginInstaller = null
) : BackgroundService
{
    private static readonly TimeSpan BootstrapRetryDelay = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;

        await BootstrapWithRetryAsync(stoppingToken);

        if (pluginInstaller is not null)
        {
            try
            {
                await pluginInstaller.EnsureInstalledAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogWarning(
                    exception,
                    "yt-dlp plugin installation failed; continuing without it."
                );
            }
        }

        WarnIfPoTokenPluginIsMissing(settings);

        using var timer = new PeriodicTimer(settings.UpdateInterval);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await UpdateSafelyAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Штатное завершение хоста.
        }
    }

    private async Task BootstrapWithRetryAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await binaryManager.GetExecutablePathAsync(stoppingToken);

                return;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogWarning(
                    exception,
                    "yt-dlp bootstrap failed; retrying in {Delay}.",
                    BootstrapRetryDelay
                );

                try
                {
                    await Task.Delay(BootstrapRetryDelay, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
            }
        }
    }

    /// <summary>
    /// Один шаг проверки обновления. <c>internal</c> для теста: расписание
    /// (раз в <see cref="YouTubeOptions.UpdateInterval"/>) в тесте не ускорить,
    /// поведение шага при этом не меняется.
    /// </summary>
    internal async Task UpdateSafelyAsync(CancellationToken stoppingToken)
    {
        try
        {
            var outcome = await binaryManager.UpdateAsync(stoppingToken);

            if (outcome.Updated)
            {
                logger.LogInformation("yt-dlp update check installed {Version}.", outcome.Version);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Штатное завершение хоста.
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "yt-dlp update failed; the current version stays active.");
        }
    }

    private void WarnIfPoTokenPluginIsMissing(YouTubeOptions settings)
    {
        if (!settings.HasPoTokenProvider)
        {
            return;
        }

        try
        {
            var hasPlugin =
                Directory.Exists(settings.PluginsDirectory)
                && Directory.EnumerateFileSystemEntries(settings.PluginsDirectory).Any();

            if (!hasPlugin)
            {
                logger.LogWarning(
                    "YouTube:PoTokenProviderUrl is set, but no yt-dlp plugin is installed in {PluginsDirectory}."
                        + " PO tokens will not be provided until the bgutil plugin is present.",
                    settings.PluginsDirectory
                );
            }
        }
        catch (IOException exception)
        {
            logger.LogWarning(exception, "Failed to inspect the yt-dlp plugins directory.");
        }
    }
}
