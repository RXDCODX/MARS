using System.Text.Json;
using System.Text.RegularExpressions;
using MARS.Twitch.Infrastructure.Extensions;
using Microsoft.Extensions.Logging;

namespace MARS.Twitch.Infrastructure.Services.Emotes;

internal sealed partial class SevenTvEmoteProvider(
    IHttpClientFactory httpClientFactory,
    ILogger<SevenTvEmoteProvider> logger
) : IEmoteProviderClient
{
    private const string BaseUrl = "https://7tv.io/v3";

    public string Provider => EmoteProviderConstants.SevenTv;

    public async Task<IReadOnlyList<ProviderEmote>> FetchAsync(CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(EmoteProviderConstants.HttpClientName);
        var result = new Dictionary<string, ProviderEmote>(StringComparer.Ordinal);

        foreach (
            var emote in await FetchSetAsync(
                client,
                $"{BaseUrl}/emote-sets/global",
                EmoteProviderConstants.GlobalScope,
                cancellationToken
            )
        )
        {
            result.TryAdd($"{emote.Scope}:{emote.EmoteId}", emote);
        }

        var setIds = await FetchChannelSetIdsAsync(client, cancellationToken);
        foreach (var setId in setIds)
        {
            foreach (
                var emote in await FetchSetAsync(
                    client,
                    $"{BaseUrl}/emote-sets/{Uri.EscapeDataString(setId)}",
                    EmoteProviderConstants.ChannelScope,
                    cancellationToken
                )
            )
            {
                result.TryAdd($"{emote.Scope}:{emote.EmoteId}", emote);
            }
        }

        logger.LogDebug("Fetched {Count} 7TV emotes", result.Count);
        return result.Values.ToList();
    }

    private static async Task<List<string>> FetchChannelSetIdsAsync(
        HttpClient client,
        CancellationToken cancellationToken
    )
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        using var response = await client.GetAsync(
            $"{BaseUrl}/users/{TwitchConstants.SevenTvUserId}",
            cancellationToken
        );
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(
            stream,
            cancellationToken: cancellationToken
        );
        var root = document.RootElement;

        if (TryGetStringInContainer(root, "emote_set", "id", out var currentSetId))
        {
            ids.Add(currentSetId);
        }

        if (
            root.TryGetProperty("emote_sets", out var sets)
            && sets.ValueKind == JsonValueKind.Array
        )
        {
            foreach (var set in sets.EnumerateArray())
            {
                var setId = ReadString(set, "id");
                if (!string.IsNullOrWhiteSpace(setId))
                {
                    ids.Add(setId);
                }
            }
        }

        return ids.ToList();
    }

    private static async Task<List<ProviderEmote>> FetchSetAsync(
        HttpClient client,
        string url,
        string scope,
        CancellationToken cancellationToken
    )
    {
        using var response = await client.GetAsync(url, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(
            stream,
            cancellationToken: cancellationToken
        );

        var result = new List<ProviderEmote>();
        if (
            document.RootElement.TryGetProperty("emotes", out var emotes)
            && emotes.ValueKind == JsonValueKind.Array
        )
        {
            foreach (var emote in emotes.EnumerateArray())
            {
                var parsed = ParseEmote(emote, scope);
                if (parsed is not null)
                {
                    result.Add(parsed);
                }
            }
        }

        return result;
    }

    private static ProviderEmote? ParseEmote(JsonElement emote, string scope)
    {
        var id = ReadString(emote, "id");
        var data =
            emote.TryGetProperty("data", out var dataElement)
            && dataElement.ValueKind == JsonValueKind.Object
                ? dataElement
                : emote;
        var name = ReadString(data, "name") ?? ReadString(emote, "name");
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var flags = ReadInt(data, "flags") ?? ReadInt(emote, "flags") ?? 0;
        var animated = ReadBool(data, "animated") ?? ReadBool(emote, "animated") ?? false;
        var zeroWidth = ReadBool(data, "zero_width") ?? ((flags & 1) != 0);
        var host = data.TryGetProperty("host", out var hostElement) ? hostElement : emote;

        var hostUrl = ReadString(host, "url");
        var files = new List<EmoteFile>();
        if (
            host.TryGetProperty("files", out var filesElement)
            && filesElement.ValueKind == JsonValueKind.Array
        )
        {
            foreach (var file in filesElement.EnumerateArray())
            {
                var fileName = ReadString(file, "name");
                if (string.IsNullOrWhiteSpace(fileName))
                {
                    continue;
                }

                files.Add(new EmoteFile(fileName, ReadInt(file, "width"), ReadInt(file, "height")));
            }
        }

        var orderedFiles = files
            .OrderByDescending(file => WebpSize(file.Name))
            .ThenByDescending(file => ScaleSize(file.Name))
            .ToList();

        var urls = new List<string>();
        if (!string.IsNullOrWhiteSpace(hostUrl))
        {
            var baseUrl = hostUrl.EndsWith('/') ? hostUrl : hostUrl + "/";
            foreach (var file in orderedFiles)
            {
                var url = EmoteUrlHelper.Normalize(baseUrl + file.Name);
                if (url is not null)
                {
                    urls.Add(url);
                }
            }

            if (urls.Count == 0)
            {
                var fallback = EmoteUrlHelper.Normalize(baseUrl + "4x.webp");
                if (fallback is not null)
                {
                    urls.Add(fallback);
                }
            }
        }

        var chosen = orderedFiles.FirstOrDefault();
        return new ProviderEmote(
            EmoteProviderConstants.SevenTv,
            scope,
            id,
            name,
            flags,
            animated,
            zeroWidth,
            chosen?.Width,
            chosen?.Height,
            urls
        );
    }

    private static int WebpSize(string fileName)
    {
        var match = WebpFileRegex().Match(fileName);
        return match.Success && int.TryParse(match.Groups[1].Value, out var size) ? size : 0;
    }

    private static int ScaleSize(string fileName)
    {
        var match = ScaleFileRegex().Match(fileName);
        return match.Success && int.TryParse(match.Groups[1].Value, out var size) ? size : 0;
    }

    private static string? ReadString(JsonElement element, string property)
    {
        if (
            element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(property, out var value)
        )
        {
            if (value.ValueKind == JsonValueKind.String)
            {
                return value.GetString();
            }

            if (value.ValueKind == JsonValueKind.Number)
            {
                return value.GetRawText();
            }
        }

        return null;
    }

    private static bool TryGetStringInContainer(
        JsonElement element,
        string container,
        string property,
        out string value
    )
    {
        value = string.Empty;
        if (
            !element.TryGetProperty(container, out var nested)
            || nested.ValueKind != JsonValueKind.Object
        )
        {
            return false;
        }

        var parsed = ReadString(nested, property);
        if (string.IsNullOrWhiteSpace(parsed))
        {
            return false;
        }

        value = parsed;
        return true;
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

    private static bool? ReadBool(JsonElement element, string property)
    {
        return
            element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(property, out var value)
            && (value.ValueKind == JsonValueKind.True || value.ValueKind == JsonValueKind.False)
            ? value.GetBoolean()
            : null;
    }

    private sealed record EmoteFile(string Name, int? Width, int? Height);

    [GeneratedRegex(@"^(\d+)x\.webp$", RegexOptions.IgnoreCase)]
    private static partial Regex WebpFileRegex();

    [GeneratedRegex(@"^(\d+)x\.(gif|png|avif|webp)$", RegexOptions.IgnoreCase)]
    private static partial Regex ScaleFileRegex();
}

internal static class EmoteUrlHelper
{
    public static string? Normalize(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        url = url.Trim();
        if (url.StartsWith("//", StringComparison.Ordinal))
        {
            url = "https:" + url;
        }

        return
            Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            ? uri.ToString()
            : null;
    }
}
