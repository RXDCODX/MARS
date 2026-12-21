using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Text.Json;
using MARS.Steam.Application.Ports;
using MARS.Steam.Domain.Entities;
using Microsoft.Extensions.Logging;
using static MARS.Shared.Constants.Steam.SteamStoreAppNamesConstants;

namespace MARS.Steam.Infrastructure.External;

/// <summary>
/// Имя игры из публичного каталога Steam: <c>store.steampowered.com/api/appdetails</c>
/// без ключа, с кэшем в базе и в памяти.
/// </summary>
/// <remarks>
/// Ответ вида <c>{"440":{"success":true,"data":{"name":"Team Fortress 2"}}}</c>.
/// Неудачный ответ не кэшируется: иначе одна сетевая ошибка навсегда оставила
/// бы в сообщениях голый appid.
/// </remarks>
public sealed class SteamStoreAppNames(
    IHttpClientFactory httpClientFactory,
    ISteamAppNameRepository repository,
    TimeProvider timeProvider,
    ILogger<SteamStoreAppNames> logger
) : ISteamAppNameResolver
{
    private readonly ConcurrentDictionary<int, string> _cache = new();

    public async Task<string?> ResolveAsync(
        int appId,
        CancellationToken cancellationToken = default
    )
    {
        if (_cache.TryGetValue(appId, out var cached))
        {
            return cached;
        }

        var stored = await repository.GetAsync(appId, cancellationToken);

        if (stored is not null)
        {
            _cache[appId] = stored.Name;

            return stored.Name;
        }

        var resolved = await FetchAsync(appId, cancellationToken);

        if (resolved is null)
        {
            return null;
        }

        _cache[appId] = resolved;

        await repository.SaveAsync(
            new SteamAppName
            {
                AppId = appId,
                Name = resolved,
                ResolvedAtUtc = timeProvider.GetUtcNow().UtcDateTime,
            },
            cancellationToken
        );

        return resolved;
    }

    private async Task<string?> FetchAsync(int appId, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await httpClientFactory
                .CreateClient(HttpClientName)
                .GetAsync($"api/appdetails?appids={appId}&l=russian", cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogDebug(
                    "Справочник Steam ответил {Status} на appid {AppId}",
                    (int)response.StatusCode,
                    appId
                );

                return null;
            }

            using var document = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken),
                cancellationToken: cancellationToken
            );

            if (
                document.RootElement.TryGetProperty(
                    appId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    out var entry
                )
                && entry.TryGetProperty("success", out var success)
                && success.ValueKind == JsonValueKind.True
                && entry.TryGetProperty("data", out var data)
                && data.TryGetProperty("name", out var name)
            )
            {
                var value = name.GetString();

                return string.IsNullOrWhiteSpace(value) ? null : value;
            }

            return null;
        }
        catch (Exception ex)
            when (ex is HttpRequestException or JsonException or TaskCanceledException)
        {
            logger.LogDebug(ex, "Не удалось получить имя игры для appid {AppId}", appId);

            return null;
        }
    }
}
