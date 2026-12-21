using MARS.Shared.Constants.Twitch;
using MARS.Twitch.Infrastructure.Extensions;
using MARS.Twitch.Infrastructure.Services;
using Microsoft.Extensions.Logging;
using TwitchLib.Api.Helix.Models.Chat.Emotes;
using TwitchLib.Api.Interfaces;

namespace MARS.Twitch.Infrastructure.Services.Emotes;

internal sealed class TwitchEmoteProvider(
    ITwitchAPI api,
    TokenService tokenService,
    ILogger<TwitchEmoteProvider> logger
) : IEmoteProviderClient
{
    public string Provider => EmoteProviderConstants.Twitch;

    public async Task<IReadOnlyList<ProviderEmote>> FetchAsync(CancellationToken cancellationToken)
    {
        var token = await tokenService.GetValidTokenAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(token?.AccessToken))
        {
            throw new InvalidOperationException(
                "Twitch access token is not available; skipping Twitch emotes"
            );
        }

        var global = await api.Helix.Chat.GetGlobalEmotesAsync(token.AccessToken);
        var channel = await api.Helix.Chat.GetChannelEmotesAsync(
            TwitchConstants.ChannelId,
            token.AccessToken
        );

        var result = new List<ProviderEmote>();
        if (global?.GlobalEmotes is { Length: > 0 })
        {
            foreach (var emote in global.GlobalEmotes)
            {
                var parsed = ParseEmote(emote, EmoteProviderConstants.GlobalScope);
                if (parsed is not null)
                {
                    result.Add(parsed);
                }
            }
        }

        if (channel?.ChannelEmotes is { Length: > 0 })
        {
            foreach (var emote in channel.ChannelEmotes)
            {
                var parsed = ParseEmote(emote, EmoteProviderConstants.ChannelScope);
                if (parsed is not null)
                {
                    result.Add(parsed);
                }
            }
        }

        logger.LogDebug("Fetched {Count} Twitch emotes", result.Count);
        return result;
    }

    private static ProviderEmote? ParseEmote(Emote emote, string scope)
    {
        if (string.IsNullOrWhiteSpace(emote.Id) || string.IsNullOrWhiteSpace(emote.Name))
        {
            return null;
        }

        var images = emote switch
        {
            GlobalEmote global => global.Images,
            ChannelEmote channel => channel.Images,
            _ => null,
        };
        var urls = new List<string>();
        if (images is not null)
        {
            AddUrl(urls, images.Url4X);
            AddUrl(urls, images.Url2X);
            AddUrl(urls, images.Url1X);
        }

        var animated =
            emote.Format?.Any(format =>
                string.Equals(format, "animated", StringComparison.OrdinalIgnoreCase)
            )
            ?? false;

        return new ProviderEmote(
            EmoteProviderConstants.Twitch,
            scope,
            emote.Id,
            emote.Name,
            0,
            animated,
            false,
            null,
            null,
            urls
        );
    }

    private static void AddUrl(ICollection<string> urls, string? url)
    {
        var normalized = EmoteUrlHelper.Normalize(url);
        if (normalized is not null)
        {
            urls.Add(normalized);
        }
    }
}
