using System.Globalization;
using System.Text.Json;

namespace MARS.Discord.Infrastructure.Services.Lavalink;

/// <summary>
/// Чистые операции над JSON-протоколом Lavalink v4: построение запросов
/// и разбор ответов. Выделены отдельно, чтобы проверяться без сети.
/// </summary>
internal static class LavalinkProtocol
{
    internal const int DefaultVolume = 100;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>
    /// <c>GET /v4/loadtracks?identifier=...</c>. Значение identifier
    /// экранируется: URL трека содержит <c>&amp;</c> и <c>?</c>.
    /// </summary>
    internal static string BuildLoadTracksPath(string identifier) =>
        $"v4/loadtracks?identifier={Uri.EscapeDataString(identifier)}";

    /// <summary>
    /// <c>/v4/sessions/{sessionId}/players/{guildId}</c>, где sessionId — id узла
    /// из <c>ready</c>, а не голосовая сессия Discord.
    /// </summary>
    internal static string BuildPlayerPath(string sessionId, ulong guildId) =>
        string.Create(CultureInfo.InvariantCulture, $"v4/sessions/{sessionId}/players/{guildId}");

    /// <summary>
    /// Тело PATCH с voice-состоянием. channelId передаётся строкой, как в
    /// протоколе Lavalink v4; при нуле поле не отправляется (узлы до 4.2).
    /// </summary>
    internal static string BuildVoiceStatePayload(
        string sessionId,
        string token,
        string endpoint,
        ulong channelId
    )
    {
        if (channelId == 0)
        {
            return JsonSerializer.Serialize(
                new
                {
                    voice = new
                    {
                        token,
                        endpoint,
                        sessionId,
                    },
                },
                JsonOptions
            );
        }

        return JsonSerializer.Serialize(
            new
            {
                voice = new
                {
                    token,
                    endpoint,
                    sessionId,
                    channelId = channelId.ToString(CultureInfo.InvariantCulture),
                },
            },
            JsonOptions
        );
    }

    /// <summary>
    /// Тело PATCH с треком. noReplace в v4 — query-параметр, а не поле тела;
    /// значение по умолчанию (false) устраивает, поэтому не передаётся.
    /// </summary>
    internal static string BuildPlayPayload(string encodedTrack, int volume = DefaultVolume) =>
        JsonSerializer.Serialize(
            new { track = new { encoded = encodedTrack }, volume },
            JsonOptions
        );

    /// <summary>
    /// Остановка без уничтожения плеера: encoded = null.
    /// </summary>
    internal static string BuildStopPayload() =>
        JsonSerializer.Serialize(new { track = new { encoded = (string?)null } }, JsonOptions);

    /// <summary>
    /// Значение op входящего сообщения; <c>null</c>, если это не JSON-объект.
    /// </summary>
    internal static string? ReadOp(string payload)
    {
        try
        {
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;
            if (
                root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty("op", out var op)
                && op.ValueKind == JsonValueKind.String
            )
            {
                return op.GetString();
            }
        }
        catch (JsonException)
        {
            // Мусор в сокете не должен ронять приём сообщений.
        }

        return null;
    }

    /// <summary>
    /// sessionId из <c>{"op":"ready",...}</c>; <c>null</c> для остальных сообщений.
    /// </summary>
    internal static string? ReadReadySessionId(string payload)
    {
        try
        {
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;
            if (
                root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty("op", out var op)
                && op.ValueKind == JsonValueKind.String
                && string.Equals(op.GetString(), "ready", StringComparison.Ordinal)
                && root.TryGetProperty("sessionId", out var sessionId)
                && sessionId.ValueKind == JsonValueKind.String
            )
            {
                return sessionId.GetString();
            }
        }
        catch (JsonException)
        {
            // См. ReadOp.
        }

        return null;
    }

    /// <summary>
    /// encoded трека из ответа loadtracks. Для playlist/search/empty/error
    /// возвращает <c>null</c>.
    /// </summary>
    internal static string? ExtractEncodedTrack(string payload)
    {
        try
        {
            var result = JsonSerializer.Deserialize<LoadTracksResponse>(payload, JsonOptions);
            if (
                !string.Equals(result?.LoadType, "track", StringComparison.OrdinalIgnoreCase)
                || string.IsNullOrWhiteSpace(result?.Data?.Encoded)
            )
            {
                return null;
            }

            return result.Data.Encoded;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal sealed record LoadTracksResponse(string? LoadType, LoadTracksData? Data);

    internal sealed record LoadTracksData(string? Encoded);
}
