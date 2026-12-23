using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Serialization;
using MARS.SoundRequest.Application.Configuration;
using MARS.SoundRequest.Application.Models;
using Microsoft.Extensions.Options;

namespace MARS.SoundRequest.Infrastructure.Services.Spotify;

/// <summary>
/// Клиент Spotify Web API по Client Credentials: метаданные трека без входа
/// пользователя. Токен кешируется до истечения срока.
/// </summary>
public sealed class SpotifyApiClient(
    HttpClient httpClient,
    IOptions<SpotifyConfiguration> options,
    ILogger<SpotifyApiClient> logger
)
{
    private readonly SemaphoreSlim _tokenLock = new(1, 1);
    private readonly SpotifyConfiguration _settings = options.Value;
    private string? _accessToken;
    private DateTimeOffset _accessTokenExpiresAt;

    public bool IsConfigured => _settings.IsConfigured;

    public async Task<SpotifyTrackMetadata?> GetTrackAsync(
        string trackId,
        CancellationToken cancellationToken
    )
    {
        SpotifyTrackMetadata? result = null;

        if (!string.IsNullOrWhiteSpace(trackId))
        {
            var accessToken = await GetAccessTokenAsync(cancellationToken);

            if (!string.IsNullOrWhiteSpace(accessToken))
            {
                using var request = new HttpRequestMessage(
                    HttpMethod.Get,
                    $"{_settings.EffectiveApiBaseUrl}/v1/tracks/{Uri.EscapeDataString(trackId)}"
                );
                request.Headers.Authorization = new AuthenticationHeaderValue(
                    "Bearer",
                    accessToken
                );

                using var response = await httpClient.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken
                );

                if (response.IsSuccessStatusCode)
                {
                    var dto = await response.Content.ReadFromJsonAsync<SpotifyTrackDto>(
                        cancellationToken
                    );
                    result = dto is null ? null : Map(dto, trackId);
                }
                else if (response.StatusCode == HttpStatusCode.Unauthorized)
                {
                    // Токен отозван или истёк раньше срока: следующий запрос получит новый.
                    _accessToken = null;
                    _accessTokenExpiresAt = default;
                    logger.LogWarning(
                        "Токен Spotify отклонён при запросе трека {TrackId}; сбрасываю кеш токена",
                        trackId
                    );
                }
                else if (response.StatusCode != HttpStatusCode.NotFound)
                {
                    logger.LogWarning(
                        "Запрос трека Spotify {TrackId} завершился статусом {StatusCode}",
                        trackId,
                        response.StatusCode
                    );
                }
            }
        }

        return result;
    }

    private async Task<string?> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        string? result = null;

        if (_settings.IsConfigured)
        {
            if (HasValidToken())
            {
                result = _accessToken;
            }
            else
            {
                await _tokenLock.WaitAsync(cancellationToken);

                try
                {
                    if (HasValidToken())
                    {
                        result = _accessToken;
                    }
                    else
                    {
                        result = await RequestAccessTokenAsync(cancellationToken);
                    }
                }
                finally
                {
                    _tokenLock.Release();
                }
            }
        }

        return result;
    }

    private bool HasValidToken() =>
        !string.IsNullOrWhiteSpace(_accessToken)
        && _accessTokenExpiresAt > DateTimeOffset.UtcNow.AddMinutes(1);

    private async Task<string?> RequestAccessTokenAsync(CancellationToken cancellationToken)
    {
        string? result = null;

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"{_settings.EffectiveAccountsBaseUrl}/api/token"
        );
        request.Content = new FormUrlEncodedContent(
            new Dictionary<string, string> { ["grant_type"] = "client_credentials" }
        );
        var credentials = Convert.ToBase64String(
            Encoding.UTF8.GetBytes($"{_settings.ClientId}:{_settings.ClientSecret}")
        );
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);

        using var response = await httpClient.SendAsync(request, cancellationToken);

        if (response.IsSuccessStatusCode)
        {
            var token = await response.Content.ReadFromJsonAsync<SpotifyTokenDto>(
                cancellationToken
            );

            if (token is not null && !string.IsNullOrWhiteSpace(token.AccessToken))
            {
                _accessToken = token.AccessToken;
                _accessTokenExpiresAt = DateTimeOffset.UtcNow.AddSeconds(
                    Math.Max(60, token.ExpiresIn)
                );
                result = _accessToken;
            }
        }
        else
        {
            logger.LogWarning(
                "Запрос токена Spotify завершился статусом {StatusCode}",
                response.StatusCode
            );
        }

        return result;
    }

    private static SpotifyTrackMetadata Map(SpotifyTrackDto dto, string trackId)
    {
        var authors = (dto.Artists ?? [])
            .Select(artist => artist.Name)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name!)
            .ToArray();

        var artwork = (dto.Album?.Images ?? [])
            .Where(image => Uri.TryCreate(image.Url, UriKind.Absolute, out _))
            .OrderByDescending(image => image.Width)
            .Select(image => new Uri(image.Url!))
            .FirstOrDefault();

        return new SpotifyTrackMetadata(
            trackId,
            string.IsNullOrWhiteSpace(dto.Name) ? "Unknown Spotify Track" : dto.Name,
            authors,
            TimeSpan.FromMilliseconds(Math.Max(0, dto.DurationMs)),
            artwork
        );
    }

    private sealed record SpotifyTokenDto(
        [property: JsonPropertyName("access_token")] string? AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn
    );

    private sealed record SpotifyTrackDto(
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("duration_ms")] int DurationMs,
        [property: JsonPropertyName("artists")] SpotifyArtistDto[]? Artists,
        [property: JsonPropertyName("album")] SpotifyAlbumDto? Album
    );

    private sealed record SpotifyArtistDto([property: JsonPropertyName("name")] string? Name);

    private sealed record SpotifyAlbumDto(
        [property: JsonPropertyName("images")] SpotifyImageDto[]? Images
    );

    private sealed record SpotifyImageDto(
        [property: JsonPropertyName("url")] string? Url,
        [property: JsonPropertyName("width")] int Width
    );
}
