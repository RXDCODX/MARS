using System.Xml.Linq;
using MARS.Tekken.Application.Models;
using MARS.Tekken.Application.Ports;
using Microsoft.Extensions.Logging;
using static MARS.Shared.Constants.Tekken.SteamPublicProfileClientConstants;

namespace MARS.Tekken.Infrastructure.Steam;

/// <summary>Публичный Steam-профиль (ник и аватар) через XML без Web API key.</summary>
public sealed class SteamPublicProfileClient(
    IHttpClientFactory httpClientFactory,
    ILogger<SteamPublicProfileClient> logger
) : ISteamProfileClient
{
    public async Task<SteamPublicProfile?> GetPublicProfileAsync(
        string steamId64,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            using var response = await httpClientFactory
                .CreateClient(HttpClientName)
                .GetAsync($"profiles/{Uri.EscapeDataString(steamId64)}/?xml=1", cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var xml = await response.Content.ReadAsStringAsync(cancellationToken);
            var root = XDocument.Parse(xml).Root;

            if (root is null)
            {
                return null;
            }

            var nickname = root.Element("steamID")?.Value;
            var avatar = root.Element("avatarFull")?.Value;

            return string.IsNullOrWhiteSpace(nickname)
                ? null
                : new SteamPublicProfile(
                    nickname,
                    string.IsNullOrWhiteSpace(avatar) ? null : avatar
                );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
            when (ex is HttpRequestException or TaskCanceledException or System.Xml.XmlException)
        {
            logger.LogDebug(
                ex,
                "Не удалось получить публичный Steam-профиль {SteamId64}",
                steamId64
            );
            return null;
        }
    }
}
