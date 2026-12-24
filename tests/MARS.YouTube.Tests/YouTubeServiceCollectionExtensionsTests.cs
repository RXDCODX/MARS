using MARS.Shared.Kernel.Observability;
using MARS.YouTube.Application.Ports;
using MARS.YouTube.Application.Services;
using MARS.YouTube.Infrastructure.YtDlp.Binaries;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;
using MARS.YouTube.Infrastructure.YtDlp.Extensions;
using MARS.YouTube.Infrastructure.YtDlp.Processes;
using MARS.YouTube.Tests.Fakes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.YouTube.Tests;

public class YouTubeServiceCollectionExtensionsTests
{
    [Fact]
    public void RegistersEveryRuntimeDependencyAndBindsOptions()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["YouTube:ProxyUrl"] = "http://egress-proxy:7890",
                    ["YouTube:MaxConcurrentDownloads"] = "3",
                    ["YouTube:MetadataMaxConcurrency"] = "4",
                }
            )
            .Build();
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton<IBusinessActivityLogger>(new RecordingActivityLogger());
        services.AddYouTubeYtDlp(configuration);
        services.RemoveAll<ICookieNotifier>();
        services.AddSingleton<ICookieNotifier>(new RecordingCookieNotifier());

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<YouTubeOptions>>().Value;

        Assert.Equal("http://egress-proxy:7890", options.ProxyUrl);
        Assert.Equal(3, options.MaxConcurrentDownloads);
        Assert.Equal(4, options.MetadataMaxConcurrency);
        Assert.NotNull(provider.GetRequiredService<YouTubeSearchCache>());
        Assert.NotNull(provider.GetRequiredService<IYtDlpRunner>());
        Assert.NotNull(provider.GetRequiredService<IYtDlpBinaryManager>());
        Assert.NotNull(provider.GetRequiredService<IYtDlpBinaryDownloader>());
        Assert.NotNull(provider.GetRequiredService<IYtDlpBinaryValidator>());
        Assert.NotNull(provider.GetRequiredService<IYtDlpProcessExecutor>());
        Assert.NotNull(provider.GetRequiredService<IYouTubeStatusSource>());
        Assert.NotNull(provider.GetRequiredService<IYouTubeService>());
        Assert.NotNull(provider.GetRequiredService<IHttpClientFactory>());
        Assert.NotNull(provider.GetRequiredService<ICookieProbeTargetStore>());
        Assert.NotNull(provider.GetRequiredService<ICookieProbeTargetRecorder>());
        Assert.NotNull(provider.GetRequiredService<ICookieUserscriptStateStore>());
        Assert.NotNull(provider.GetRequiredService<ICookieProbeStateStore>());
        Assert.NotNull(provider.GetRequiredService<ICookieHealthService>());
        Assert.Contains(
            services,
            descriptor =>
                descriptor.ServiceType == typeof(Microsoft.Extensions.Hosting.IHostedService)
                && descriptor.ImplementationType?.Name == "CookieVerificationWorker"
        );
    }

    private sealed class RecordingActivityLogger : IBusinessActivityLogger
    {
        public void Log(BusinessActivity activity) { }

        public void Log(BusinessActivity activity, Exception exception) { }
    }
}
