using System.Globalization;
using System.Text.Json;
using static MARS.Shared.Constants.Discord.LavalinkProtocolConstants;

namespace MARS.Discord.Infrastructure.Services.Lavalink;

/// <summary>
/// Чистые операции над JSON-протоколом Lavalink v4: построение запросов
/// и разбор ответов. Выделены отдельно, чтобы проверяться без сети.
/// </summary>
internal static class LavalinkProtocol
{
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
    /// Значение <c>type</c> у <c>op=event</c>; <c>null</c> для остальных
    /// сообщений и мусора. Используется диагностикой входящего потока узла:
    /// без этого не видно, приходит ли событие вообще и в каком виде.
    /// </summary>
    internal static string? ReadEventType(string payload)
    {
        try
        {
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;
            if (
                root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty("op", out var op)
                && op.ValueKind == JsonValueKind.String
                && string.Equals(op.GetString(), "event", StringComparison.Ordinal)
                && root.TryGetProperty("type", out var type)
                && type.ValueKind == JsonValueKind.String
            )
            {
                return type.GetString();
            }
        }
        catch (JsonException)
        {
            // См. ReadOp.
        }

        return null;
    }

    /// <summary>
    /// Разбирает <c>{"op":"event","type":"TrackEndEvent",...}</c>.
    /// </summary>
    /// <remarks>
    /// <c>null</c> возвращается и для прочих событий узла, и для мусора в
    /// сокете: <c>op:event</c> несут ещё TrackStartEvent, TrackExceptionEvent
    /// и TrackStuckEvent, а релею нужно только окончание трека.
    /// <c>guildId</c> в Lavalink v4 приходит строкой, но принимаются оба вида.
    /// </remarks>
    internal static LavalinkTrackEndEvent? ReadTrackEndEvent(string payload)
    {
        try
        {
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            if (
                !root.TryGetProperty("op", out var op)
                || op.ValueKind != JsonValueKind.String
                || !string.Equals(op.GetString(), "event", StringComparison.Ordinal)
            )
            {
                return null;
            }

            if (
                !root.TryGetProperty("type", out var type)
                || type.ValueKind != JsonValueKind.String
                || !string.Equals(type.GetString(), "TrackEndEvent", StringComparison.Ordinal)
            )
            {
                return null;
            }

            if (
                !root.TryGetProperty("guildId", out var guildElement)
                || !TryReadUlong(guildElement, out var guildId)
                || guildId == 0
            )
            {
                return null;
            }

            string? encoded = null;
            string? identifier = null;
            if (
                root.TryGetProperty("track", out var track)
                && track.ValueKind == JsonValueKind.Object
            )
            {
                if (
                    track.TryGetProperty("encoded", out var encodedElement)
                    && encodedElement.ValueKind == JsonValueKind.String
                )
                {
                    encoded = encodedElement.GetString();
                }

                if (
                    track.TryGetProperty("info", out var info)
                    && info.ValueKind == JsonValueKind.Object
                )
                {
                    identifier = ReadString(info, "identifier") ?? ReadString(info, "uri");
                }
            }

            string? reason = null;
            if (
                root.TryGetProperty("reason", out var reasonElement)
                && reasonElement.ValueKind == JsonValueKind.String
            )
            {
                reason = reasonElement.GetString();
            }

            return new LavalinkTrackEndEvent(guildId, encoded, reason, identifier);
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
            // Некорректный ответ узла — считаем, что одиночного трека нет.
            return null;
        }
    }

    private static string? ReadString(JsonElement element, string property)
    {
        return
            element.TryGetProperty(property, out var value)
            && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static bool TryReadUlong(JsonElement element, out ulong value)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                return ulong.TryParse(
                    element.GetString(),
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out value
                );
            case JsonValueKind.Number:
                return element.TryGetUInt64(out value);
            default:
                value = 0;
                return false;
        }
    }

    internal sealed record LoadTracksResponse(string? LoadType, LoadTracksData? Data);

    internal sealed record LoadTracksData(string? Encoded);
}
