using System.Text.RegularExpressions;
using MARS.Steam.Application.Ports;
using MARS.Steam.Application.Services;
using Microsoft.Extensions.Logging;
using static MARS.Shared.Constants.Steam.SteamCommunityProfileResolverConstants;

namespace MARS.Steam.Infrastructure.External;

/// <summary>
/// Разрешение ссылок на профиль Steam без Web API key.
/// </summary>
/// <remarks>
/// Числовой SteamID64 берётся из ссылки сразу, vanity-имя разрешается публичным
/// XML профиля (<c>steamcommunity.com/id/&lt;vanity&gt;/?xml=1</c>,
/// тег <c>&lt;steamID64&gt;</c>). Так же работает сама страница профиля, и
/// ключ для этого не нужен.
/// </remarks>
public sealed partial class SteamCommunityProfileResolver(
    IHttpClientFactory httpClientFactory,
    ILogger<SteamCommunityProfileResolver> logger
) : ISteamProfileResolver
{
    public async Task<string?> ResolveAsync(
        string input,
        CancellationToken cancellationToken = default
    )
    {
        if (!SteamProfileReferenceParser.TryParse(input, out var reference))
        {
            return null;
        }

        if (reference.Kind == SteamProfileReferenceKind.SteamId64)
        {
            return reference.Value;
        }

        var xml = await FetchProfileXmlAsync(reference.Value, cancellationToken);

        if (xml is null)
        {
            return null;
        }

        var match = SteamId64Tag().Match(xml);

        return match.Success ? match.Groups["id"].Value : null;
    }

    private async Task<string?> FetchProfileXmlAsync(
        string vanity,
        CancellationToken cancellationToken
    )
    {
        try
        {
            using var response = await httpClientFactory
                .CreateClient(HttpClientName)
                .GetAsync($"id/{Uri.EscapeDataString(vanity)}/?xml=1", cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogDebug(
                    "Vanity {Vanity} не разрешён: Steam ответил {Status}",
                    vanity,
                    (int)response.StatusCode
                );

                return null;
            }

            return await response.Content.ReadAsStringAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Не удалось разрешить vanity {Vanity}", vanity);

            return null;
        }
    }

    [GeneratedRegex(@"<steamID64>(?<id>\d{17})</steamID64>")]
    private static partial Regex SteamId64Tag();
}
