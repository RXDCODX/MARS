using System.Net;
using System.Text.Json;
using MARS.Shared.Constants.Twitch;
using MARS.Twitch.Infrastructure.Extensions;
using Microsoft.Extensions.Logging;

namespace MARS.Twitch.Infrastructure.Services.Emotes;

internal sealed class FfzEmoteProvider(
    IHttpClientFactory httpClientFactory,
    ILogger<FfzEmoteProvider> logger
) : IEmoteProviderClient
{
    private const string BaseUrl = "https://api.frankerfacez.com/v1";

    public string Provider => EmoteProviderConstants.Ffz;

    public async Task<IReadOnlyList<ProviderEmote>> FetchAsync(CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(EmoteProviderConstants.HttpClientName);
        var result = new Dictionary<string, ProviderEmote>(StringComparer.Ordinal);

        await FetchSetsAsync(
            client,
            $"{BaseUrl}/set/3",
            EmoteProviderConstants.GlobalScope,
            allowNotFound: false,
            result,
            cancellationToken
        );
        await FetchSetsAsync(
            client,
            $"{BaseUrl}/room/id/{TwitchConstants.ChannelId}",
            EmoteProviderConstants.ChannelScope,
            allowNotFound: true,
            result,
            cancellationToken
        );

        logger.LogDebug("Fetched {Count} FFZ emotes", result.Count);
        return result.Values.ToList();
    }

    private static async Task FetchSetsAsync(
        HttpClient client,
        string url,
        string scope,
        bool allowNotFound,
        Dictionary<string, ProviderEmote> result,
        CancellationToken cancellationToken
    )
    {
        using var response = await client.GetAsync(url, cancellationToken);
        if (allowNotFound && response.StatusCode == HttpStatusCode.NotFound)
        {
            return;
        }

        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(
            stream,
            cancellationToken: cancellationToken
        );
        var setObjects = new List<JsonElement>();
        if (
            document.RootElement.TryGetProperty("set", out var singleSet)
            && singleSet.ValueKind == JsonValueKind.Object
        )
        {
            setObjects.Add(singleSet);
        }

        if (document.RootElement.TryGetProperty("sets", out var sets))
        {
            if (sets.ValueKind == JsonValueKind.Object)
            {
                setObjects.AddRange(
                    sets.EnumerateObject()
                        .Where(entry => entry.Value.ValueKind == JsonValueKind.Object)
                        .Select(entry => entry.Value)
                );
            }
            else if (sets.ValueKind == JsonValueKind.Array)
            {
                setObjects.AddRange(
                    sets.EnumerateArray().Where(set => set.ValueKind == JsonValueKind.Object)
                );
            }
        }

        foreach (var set in setObjects)
        {
            if (
                !set.TryGetProperty("emoticons", out var emoticons)
                || emoticons.ValueKind != JsonValueKind.Array
            )
            {
                continue;
            }

            foreach (var emote in emoticons.EnumerateArray())
            {
                var parsed = ParseEmote(emote, scope);
                if (parsed is not null)
                {
                    result.TryAdd($"{parsed.Scope}:{parsed.EmoteId}", parsed);
                }
            }
        }
    }

    private static ProviderEmote? ParseEmote(JsonElement emote, string scope)
    {
        var id = ReadString(emote, "id");
        var name = ReadString(emote, "name");
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var animatedUrls = new List<string>();
        var staticUrls = new List<(int Scale, string Url)>();
        if (emote.TryGetProperty("urls", out var urls) && urls.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in urls.EnumerateObject())
            {
                if (string.Equals(property.Name, "animated", StringComparison.OrdinalIgnoreCase))
                {
                    CollectAnimatedUrls(property.Value, animatedUrls);
                    continue;
                }

                if (property.Value.ValueKind == JsonValueKind.String)
                {
                    var value = property.Value.GetString();
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        staticUrls.Add(
                            (int.TryParse(property.Name, out var scale) ? scale : 0, value)
                        );
                    }
                }
            }
        }

        var candidates = animatedUrls
            .Concat(staticUrls.OrderByDescending(entry => entry.Scale).Select(entry => entry.Url))
            .Select(EmoteUrlHelper.Normalize)
            .Where(url => url is not null)
            .Select(url => url!)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var width = ReadInt(emote, "width");
        var height = ReadInt(emote, "height");

        return new ProviderEmote(
            EmoteProviderConstants.Ffz,
            scope,
            id,
            name,
            0,
            animatedUrls.Count > 0,
            false,
            width,
            height,
            candidates
        );
    }

    private static void CollectAnimatedUrls(JsonElement value, List<string> target)
    {
        if (value.ValueKind == JsonValueKind.String)
        {
            var url = value.GetString();
            if (!string.IsNullOrWhiteSpace(url))
            {
                target.Add(url);
            }
            return;
        }

        if (value.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        foreach (
            var property in value
                .EnumerateObject()
                .OrderByDescending(entry => int.TryParse(entry.Name, out var scale) ? scale : 0)
        )
        {
            if (property.Value.ValueKind == JsonValueKind.String)
            {
                var url = property.Value.GetString();
                if (!string.IsNullOrWhiteSpace(url))
                {
                    target.Add(url);
                }
            }
        }
    }

    private static string? ReadString(JsonElement element, string property)
    {
        if (
            element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty(property, out var value)
        )
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null,
        };
    }

    private static int? ReadInt(JsonElement element, string property)
    {
        return
            element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(property, out var value)
            && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt32(out var result)
            ? result
            : null;
    }
}
