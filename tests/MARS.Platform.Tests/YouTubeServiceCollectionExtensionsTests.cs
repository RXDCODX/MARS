using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Platform.Infrastructure.YouTube;
using MARS.Shared.Constants.Platform;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MARS.Platform.Tests;

public class YouTubeServiceCollectionExtensionsTests
{
    [Fact]
    public void AddYtDlpYouTubeConfiguresNamedClientAndApiKey()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["YouTube:BaseUrl"] = "http://custom-youtube:1234",
                    ["YouTube:TimeoutMinutes"] = "5",
                    ["YouTube:SearchLimit"] = "3",
                }
            )
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.Configure<ServiceAuthOptions>(options => options.ApiKey = "secret");
        services.AddYtDlpYouTube();

        using var provider = services.BuildServiceProvider();
        using var client = provider
            .GetRequiredService<IHttpClientFactory>()
            .CreateClient(YtDlpYouTubeApiConstants.HttpClientName);

        Assert.Equal(new Uri("http://custom-youtube:1234/"), client.BaseAddress);
        Assert.Equal(TimeSpan.FromMinutes(5), client.Timeout);
        Assert.Equal(
            "secret",
            Assert.Single(
                client.DefaultRequestHeaders.GetValues(
                    ServiceAuthOptionsConstants.DefaultApiKeyHeaderName
                )
            )
        );
        Assert.IsType<YtDlpYouTubeApi>(provider.GetRequiredService<IYouTubeApi>());
    }

    [Fact]
    public void AddYtDlpYouTubeUsesDefaultsWithoutConfiguration()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.Configure<ServiceAuthOptions>(options => options.ApiKey = string.Empty);
        services.AddYtDlpYouTube();

        using var provider = services.BuildServiceProvider();
        using var client = provider
            .GetRequiredService<IHttpClientFactory>()
            .CreateClient(YtDlpYouTubeApiConstants.HttpClientName);

        Assert.Equal(new Uri("http://youtube:8080/"), client.BaseAddress);
        Assert.Equal(TimeSpan.FromMinutes(30), client.Timeout);
        Assert.False(
            client.DefaultRequestHeaders.Contains(
                ServiceAuthOptionsConstants.DefaultApiKeyHeaderName
            )
        );
    }
}
