using System.Net;
using System.Text.Json;
using MARS.Shared.Constants.Twitch;
using MARS.Twitch.Infrastructure.Extensions;
using Microsoft.Extensions.Logging;

namespace MARS.Twitch.Infrastructure.Services.Emotes;

internal sealed class BttvEmoteProvider(
    IHttpClientFactory httpClientFactory,
    ILogger<BttvEmoteProvider> logger
) : IEmoteProviderClient
{
    private const string BaseUrl = "https://api.betterttv.net/3/cached";
    private const string CdnUrl = "https://cdn.betterttv.net/emote";

    public string Provider => EmoteProviderConstants.Bttv;

    public async Task<IReadOnlyList<ProviderEmote>> FetchAsync(CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(EmoteProviderConstants.HttpClientName);
        var result = new Dictionary<string, ProviderEmote>(StringComparer.Ordinal);

        using (var response = await client.GetAsync($"{BaseUrl}/emotes/global", cancellationToken))
        {
            response.EnsureSuccessStatusCode();
            foreach (
                var emote in await ParseEmoteArrayAsync(
                    response,
                    EmoteProviderConstants.GlobalScope,
                    cancellationToken
                )
            )
            {
                result.TryAdd($"{emote.Scope}:{emote.EmoteId}", emote);
            }
        }

        var channelEmotes = await FetchChannelAsync(client, cancellationToken);
        foreach (var emote in channelEmotes)
        {
            result.TryAdd($"{emote.Scope}:{emote.EmoteId}", emote);
        }

        logger.LogDebug("Fetched {Count} BTTV emotes", result.Count);
        return result.Values.ToList();
    }

    private static async Task<List<ProviderEmote>> FetchChannelAsync(
        HttpClient client,
        CancellationToken cancellationToken
    )
    {
        using var response = await client.GetAsync(
            $"{BaseUrl}/users/twitch/{TwitchConstants.ChannelId}",
            cancellationToken
        );
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return [];
        }

        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(
            stream,
            cancellationToken: cancellationToken
        );
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            return [];
        }

        var result = new List<ProviderEmote>();
        if (document.RootElement.TryGetProperty("channelEmotes", out var channelEmotes))
        {
            result.AddRange(ParseEmoteArray(channelEmotes, EmoteProviderConstants.ChannelScope));
        }

        if (document.RootElement.TryGetProperty("sharedEmotes", out var sharedEmotes))
        {
            result.AddRange(ParseEmoteArray(sharedEmotes, EmoteProviderConstants.ChannelScope));
        }

        return result;
    }

    private static async Task<List<ProviderEmote>> ParseEmoteArrayAsync(
        HttpResponseMessage response,
        string scope,
        CancellationToken cancellationToken
    )
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(
            stream,
            cancellationToken: cancellationToken
        );
        return ParseEmoteArray(document.RootElement, scope);
    }

    private static List<ProviderEmote> ParseEmoteArray(JsonElement root, string scope)
    {
        var result = new List<ProviderEmote>();
        if (root.ValueKind != JsonValueKind.Array)
        {
            return result;
        }

        foreach (var emote in root.EnumerateArray())
        {
            var id = ReadString(emote, "id");
            var code = ReadString(emote, "code");
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(code))
            {
                continue;
            }

            var imageType = ReadString(emote, "imageType") ?? "webp";
            var animated = ReadBool(emote, "animated") ?? false;
            var modifier = ReadBool(emote, "modifier") ?? false;
            var urls = new List<string>
            {
                $"{CdnUrl}/{id}/3x.webp",
                $"{CdnUrl}/{id}/3x.{imageType}",
                $"{CdnUrl}/{id}/3x.gif",
                $"{CdnUrl}/{id}/3x.png",
            };

            result.Add(
                new ProviderEmote(
                    EmoteProviderConstants.Bttv,
                    scope,
                    id,
                    code,
                    modifier ? 1 : 0,
                    animated,
                    modifier,
                    null,
                    null,
                    urls
                )
            );
        }

        return result;
    }

    private static string? ReadString(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(property, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static bool? ReadBool(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(property, out var value)
        && (value.ValueKind == JsonValueKind.True || value.ValueKind == JsonValueKind.False)
            ? value.GetBoolean()
            : null;
}
