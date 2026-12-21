using MARS.Shared.Constants.Twitch;
using MARS.Twitch.Infrastructure.Services.Synthesizer;
using Microsoft.Extensions.DependencyInjection;

namespace MARS.Twitch.Infrastructure.Services.Emotes;

public static class EmoteCatalogServiceCollectionExtensions
{
    public static IServiceCollection AddEmoteCatalog(this IServiceCollection services)
    {
        services.AddHttpClient(
            EmoteProviderConstants.HttpClientName,
            client => client.Timeout = TimeSpan.FromSeconds(30)
        );
        services.AddSingleton<IEmoteCatalogCache, RedisEmoteCatalogCache>();
        services.AddSingleton<IEmoteImageDownloader, EmoteImageDownloader>();
        services.AddSingleton<IEmoteProviderClient, SevenTvEmoteProvider>();
        services.AddSingleton<IEmoteProviderClient, BttvEmoteProvider>();
        services.AddSingleton<IEmoteProviderClient, FfzEmoteProvider>();
        services.AddSingleton<IEmoteProviderClient, TwitchEmoteProvider>();
        services.AddSingleton<EmoteCatalogService>();
        services.AddHostedService(provider => provider.GetRequiredService<EmoteCatalogService>());
        services.AddSingleton<ISevenTvEmoteService>(provider =>
            provider.GetRequiredService<EmoteCatalogService>()
        );
        return services;
    }
}
