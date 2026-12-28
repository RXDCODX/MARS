using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using MARS.Shared.Constants.Twitch;
using TwitchLib.Api.Interfaces;

namespace MARS.Twitch.Infrastructure.Services.VoiceClips;

/// <summary>
/// Создаёт клип от имени владельца канала и читает публичную ссылку готового клипа.
/// TwitchLib 3.10.2 не передаёт title в Create Clip, поэтому создание идёт
/// напрямую в Helix с тем же токеном и Client-Id.
/// </summary>
public sealed class TwitchClipsApi(
    ITwitchAPI api,
    TokenService tokenService,
    IHttpClientFactory httpClientFactory,
    ILogger<TwitchClipsApi> logger
) : ITwitchClipsApi
{
    private const string CreateClipUrl = "https://api.twitch.tv/helix/clips";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<TwitchCreatedClip> CreateClipAsync(
        string title,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var token = await tokenService.GetValidTokenAsync(cancellationToken);
        if (token is null || string.IsNullOrWhiteSpace(token.AccessToken))
        {
            throw new InvalidOperationException("Токен владельца канала Twitch недоступен.");
        }

        var clientId = api.Settings?.ClientId;
        if (string.IsNullOrWhiteSpace(clientId))
        {
            throw new InvalidOperationException("ClientId Twitch не настроен.");
        }

        var url =
            $"{CreateClipUrl}?broadcaster_id={Uri.EscapeDataString(TwitchConstants.ChannelId)}"
            + $"&title={Uri.EscapeDataString(title)}";
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.TryAddWithoutValidation("Client-Id", clientId);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);

        var client = httpClientFactory.CreateClient(VoiceClipConstants.HttpClientName);
        using var response = await client.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning(
                "Twitch Create Clip вернул HTTP {StatusCode}",
                (int)response.StatusCode
            );
            throw new InvalidOperationException(
                $"Twitch Create Clip вернул HTTP {(int)response.StatusCode}."
            );
        }

        var payload = string.IsNullOrWhiteSpace(body)
            ? null
            : JsonSerializer.Deserialize<CreateClipEnvelope>(body, JsonOptions);
        var clip = payload?.Data?.FirstOrDefault(item => !string.IsNullOrWhiteSpace(item?.Id));
        if (clip is null)
        {
            throw new InvalidOperationException(
                "Twitch Create Clip не вернул идентификатор клипа."
            );
        }

        return new TwitchCreatedClip
        {
            Id = clip.Id!,
            EditUrl = string.IsNullOrWhiteSpace(clip.EditUrl) ? null : clip.EditUrl,
        };
    }

    public async Task<string?> GetClipUrlAsync(string clipId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var token = await tokenService.GetValidTokenAsync(cancellationToken);
        if (token is null || string.IsNullOrWhiteSpace(token.AccessToken))
        {
            throw new InvalidOperationException("Токен владельца канала Twitch недоступен.");
        }

        var response = await api.Helix.Clips.GetClipsAsync(
            clipIds: [clipId],
            accessToken: token.AccessToken
        );
        cancellationToken.ThrowIfCancellationRequested();
        var clip = response?.Clips?.FirstOrDefault(item =>
            item is not null && string.Equals(item.Id, clipId, StringComparison.Ordinal)
        );

        return string.IsNullOrWhiteSpace(clip?.Url) ? null : clip.Url;
    }

    private sealed class CreateClipEnvelope
    {
        [JsonPropertyName("data")]
        public CreateClipItem[]? Data { get; set; }
    }

    private sealed class CreateClipItem
    {
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("edit_url")]
        public string? EditUrl { get; set; }
    }
}
