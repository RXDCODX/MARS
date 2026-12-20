using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using MARS.YouTube.Application.Services;
using MARS.YouTube.Infrastructure.YtDlp.Binaries;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;
using MARS.YouTube.Infrastructure.YtDlp.Cookies;
using MARS.YouTube.Infrastructure.YtDlp.Processes;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace MARS.YouTube.Infrastructure.YtDlp.Extensions;

/// <summary>
/// Регистрация yt-dlp-адаптеров и прикладных сценариев сервиса.
/// </summary>
public static class YouTubeServiceCollectionExtensions
{
    public static IServiceCollection AddYouTubeYtDlp(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        services
            .AddOptions<YouTubeOptions>()
            .Bind(configuration.GetSection(YouTubeOptions.SectionName));

        services.TryAddSingleton(TimeProvider.System);
        services.AddDataProtection();

        services.AddHttpClient(
            YtDlpPluginInstaller.HttpClientName,
            client =>
            {
                client.Timeout = TimeSpan.FromMinutes(1);
                client.DefaultRequestHeaders.UserAgent.ParseAdd("MARS.YouTube/1.0");
            }
        );

        services.AddHttpClient(
            HttpYtDlpBinaryDownloader.HttpClientName,
            client =>
            {
                // Релизный ассет GitHub отдаётся редиректом на objects.githubusercontent.com;
                // HttpClient следует за ним сам. Таймаут отключён: 30 МБ через прокси
                // не должны обрываться на 100 секундах по умолчанию.
                client.Timeout = Timeout.InfiniteTimeSpan;
                client.DefaultRequestHeaders.UserAgent.ParseAdd("MARS.YouTube/1.0");
            }
        );

        services.AddSingleton<IYtDlpBinaryDownloader, HttpYtDlpBinaryDownloader>();
        services.AddSingleton<IYtDlpProcessExecutor, SystemYtDlpProcessExecutor>();
        services.AddSingleton<IYtDlpBinaryValidator, ProcessYtDlpBinaryValidator>();
        services.AddSingleton<IYtDlpPluginInstaller, YtDlpPluginInstaller>();
        services.AddSingleton<IYtDlpBinaryManager, YtDlpBinaryManager>();
        services.TryAddSingleton<IManagedCookieStore, UnconfiguredManagedCookieStore>();
        services.AddSingleton<ICookiePayloadProtector, DataProtectionCookieProtector>();
        services.AddSingleton<ManagedCookieRuntime>();
        services.AddSingleton<IManagedCookieRuntime>(sp =>
            sp.GetRequiredService<ManagedCookieRuntime>()
        );
        services.AddSingleton<ICookieSourceResolver>(sp =>
            sp.GetRequiredService<ManagedCookieRuntime>()
        );
        services.AddSingleton<ICookieLiveProbe, YtDlpCookieProbe>();
        services.AddSingleton<IManagedCookiesService, ManagedCookiesService>();
        services.AddSingleton<IYtDlpRunner, YtDlpRunner>();
        services.AddSingleton<IYouTubeStatusSource, YtDlpStatusSource>();
        services.AddSingleton<IYouTubeService, YouTubeService>();
        services.AddHostedService<YtDlpUpdateWorker>();
        services.AddHostedService<ManagedCookieRecoveryWorker>();

        return services;
    }
}
