using System;
using System.Net.Http;
using MARS.Platform.Infrastructure.Http.MediaArtifact;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Shared.Constants.Platform;
using Microsoft.Extensions.DependencyInjection;

namespace MARS.Shared.Tests.Extensions;

public class MediaArtifactServiceCollectionExtensionsTests
{
    [Fact]
    public void DownloaderResolvesWithNamedHttpClient()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.Configure<ServiceAuthOptions>(_ => { });
        services.AddMediaArtifactDownloader();

        using var provider = services.BuildServiceProvider();
        var downloader = provider.GetRequiredService<IMediaArtifactDownloader>();

        Assert.IsType<MediaArtifactDownloader>(downloader);
        var client = provider
            .GetRequiredService<IHttpClientFactory>()
            .CreateClient(MediaArtifactServiceCollectionExtensionsConstants.HttpClientName);
        Assert.Equal(TimeSpan.FromMinutes(5), client.Timeout);
    }
}
