using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using MARS.Tekken.Application.Models;
using MARS.Tekken.Application.Ports;
using MARS.Tekken.Domain.Entities;
using Microsoft.Extensions.Logging;
using static MARS.Shared.Constants.Tekken.TekkenCosmosClientConstants;

namespace MARS.Tekken.Infrastructure.Cosmos;

/// <summary>
/// HTTP-клиент Cosmos/Polaris: MessagePack, rolling-сессия и авторизация по
/// Steam-тикету, который выдаёт MARS.Steam.
/// </summary>
public sealed class TekkenCosmosClient(
    IHttpClientFactory httpClientFactory,
    ISteamAuthTicketProvider tickets,
    ITekkenSessionProtector protector,
    ITekkenRepository repository,
    ILogger<TekkenCosmosClient> logger
) : ITekkenApiClient
{
    private const string TitleCode = "025448";
    private const int Platform = 3;
    private const int BattleVersion = 30305;
    private const int SummaryVersion = 30310;

    private const string AuthUrl = "https://cosmos.channel.or.jp/000000/api/user/auth";
    private const string RunUrl = "https://polaris.cosmos.channel.or.jp/025448/api/apimanager/run";

    private readonly SemaphoreSlim _chainGate = new(1, 1);

    public async Task<string> ResolveUserIdAsync(
        string polarisId,
        CancellationToken cancellationToken = default
    )
    {
        var payload = JsonSerializer.Serialize(new { searchType = 2, word = polarisId });
        var data = await RunAsync(102, payload, cancellationToken);

        using var document = TekkenJson.Parse(data);

        if (
            document.RootElement.TryGetProperty("userList", out var list)
            && list.ValueKind == JsonValueKind.Array
        )
        {
            foreach (var item in list.EnumerateArray())
            {
                if (
                    item.TryGetProperty("userListData", out var user)
                    && TekkenJson.GetString(user, "userId") is { Length: > 0 } userId
                )
                {
                    return userId;
                }
            }
        }

        // Себя поиск не показывает (userList пуст), поэтому сверяем с
        // собственным профилем сессии.
        var connection = await repository.GetConnectionAsync(cancellationToken);

        if (connection?.BackendUserId is { Length: > 0 } ownUserId)
        {
            var own = await GetProfileAsync(ownUserId, cancellationToken);

            if (string.Equals(own.PolarisId, polarisId, StringComparison.OrdinalIgnoreCase))
            {
                return ownUserId;
            }
        }

        throw new TekkenApiException("Игрок с таким Tekken ID не найден.");
    }

    public async Task<TekkenProfile> GetProfileAsync(
        string userId,
        CancellationToken cancellationToken = default
    )
    {
        var payload = JsonSerializer.Serialize(new { userId });
        var data = await RunAsync(601, payload, cancellationToken);

        return ParseProfile(data);
    }

    public async Task<IReadOnlyList<TekkenBattleRecord>> GetRankedHistoryAsync(
        string polarisId,
        CancellationToken cancellationToken = default
    )
    {
        var payload = JsonSerializer.Serialize(
            new
            {
                playerType = 0,
                // Все режимы: серверный фильтр по battleType отсекал бы записи,
                // а ParseHistory сам оставляет только ранговые (battleType=2).
                battleType = 0,
                charaId = string.Empty,
                enemyCharaId = string.Empty,
                tagType = 0,
                highlightFlag = false,
                battleVersion = BattleVersion,
                polarisId,
            }
        );

        var data = await RunAsync(2600, payload, cancellationToken);

        return ParseHistory(data, polarisId);
    }

    public async Task<TekkenCharacterRank?> GetFriendCharacterRankAsync(
        string pUserId,
        string polarisId,
        string charaId,
        CancellationToken cancellationToken = default
    )
    {
        var seasonId = await GetCurrentSeasonIdAsync(pUserId, cancellationToken);
        var payload = JsonSerializer.Serialize(
            new
            {
                leaderboardType = 2,
                seasonId,
                upperRanking = 1,
                platformFlag = false,
                charaId,
                seasonFlag = true,
                friendFlag = true,
            }
        );
        var data = await RunAsync(2700, payload, cancellationToken);

        return ParseFriendCharacterRank(data, polarisId, charaId);
    }

    private async Task<string> GetCurrentSeasonIdAsync(
        string pUserId,
        CancellationToken cancellationToken
    )
    {
        var payload = JsonSerializer.Serialize(
            new
            {
                areaId = "6",
                language = "ru",
                place = "5",
                version = SummaryVersion,
                pUserId,
            }
        );
        var data = await RunAsync(100, payload, cancellationToken);

        using var document = TekkenJson.Parse(data);
        var seasonId = TekkenJson.GetInt(document.RootElement, "seasonId");

        return seasonId?.ToString(CultureInfo.InvariantCulture)
            ?? throw new TekkenApiException("Cosmos API не вернул сезон для лидерборда.");
    }

    private async Task<string> RunAsync(
        int opcode,
        string payloadJson,
        CancellationToken cancellationToken
    )
    {
        await _chainGate.WaitAsync(cancellationToken);
        try
        {
            var connection = await GetOrAuthenticateAsync(cancellationToken);

            try
            {
                return await SendRunAsync(opcode, payloadJson, connection, cancellationToken);
            }
            catch (SessionExpiredException)
            {
                // result=1: один раз переавторизуемся по новому тикету и повторяем вызов.
                connection = await AuthenticateAsync(cancellationToken);

                try
                {
                    return await SendRunAsync(opcode, payloadJson, connection, cancellationToken);
                }
                catch (SessionExpiredException)
                {
                    throw new TekkenApiException(
                        "Cosmos API отклонил сессию после повторной авторизации."
                    );
                }
            }
        }
        finally
        {
            _chainGate.Release();
        }
    }

    private async Task<TekkenConnectionState> GetOrAuthenticateAsync(
        CancellationToken cancellationToken
    )
    {
        var connection = await repository.GetConnectionAsync(cancellationToken);

        if (connection is not null)
        {
            var session = connection.ProtectedSession is null
                ? null
                : protector.Unprotect(connection.ProtectedSession);

            if (
                !string.IsNullOrWhiteSpace(session)
                && !string.IsNullOrWhiteSpace(connection.BackendUserId)
            )
            {
                return connection;
            }
        }

        return await AuthenticateAsync(cancellationToken);
    }

    private async Task<TekkenConnectionState> AuthenticateAsync(CancellationToken cancellationToken)
    {
        SteamAuthTicket ticket;

        try
        {
            ticket = await tickets.GetTicketAsync(cancellationToken);
        }
        catch (TekkenSteamException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Не удалось получить Steam-тикет для Cosmos API");
            throw new TekkenSteamException(
                "MARS.Steam не выдал Steam-тикет. Проверьте вход в Steam и доступ к Tekken 8."
            );
        }

        var header = new Dictionary<string, object?>
        {
            ["titleCd"] = TitleCode,
            ["userId"] = string.Empty,
            ["session"] = string.Empty,
            ["platform"] = Platform,
        };

        // Третий элемент: 0 — так шлёт сама игра (docs/research/tekken_reverse/02-authentication.md).
        // С 1 Cosmos отвечает result=1 и не выдаёт сессию.
        var body = MsgPackCodec.Encode(
            new object?[] { header, new object?[] { ticket.SteamId64, ticket.TicketHex, 0 } }
        );

        var envelope = await SendAsync(AuthUrl, body, cancellationToken);

        if (
            envelope.Count < 2
            || envelope[0] is not Dictionary<string, object?> meta
            || MetaLong(meta, "result") != 0
        )
        {
            throw new TekkenApiException(
                "Steam-аккаунт не имеет доступа к Tekken 8 или Steam-тикет отклонён."
            );
        }

        var session = MetaString(meta, "session");

        if (string.IsNullOrWhiteSpace(session))
        {
            throw new TekkenApiException("Cosmos API не вернул сессию после авторизации.");
        }

        var backendUserId = ExtractBackendUserId(envelope[1]);

        if (string.IsNullOrWhiteSpace(backendUserId))
        {
            throw new TekkenApiException("Cosmos API не вернул идентификатор аккаунта.");
        }

        var connection =
            await repository.GetConnectionAsync(cancellationToken) ?? new TekkenConnectionState();
        connection.BackendUserId = backendUserId;
        connection.ProtectedSession = protector.Protect(session);
        connection.LastAuthorizedAtUtc = DateTimeOffset.UtcNow;
        await repository.SaveConnectionAsync(connection, cancellationToken);

        return connection;
    }

    private async Task<string> SendRunAsync(
        int opcode,
        string payloadJson,
        TekkenConnectionState connection,
        CancellationToken cancellationToken
    )
    {
        var session = protector.Unprotect(connection.ProtectedSession ?? string.Empty);

        if (
            string.IsNullOrWhiteSpace(session)
            || string.IsNullOrWhiteSpace(connection.BackendUserId)
        )
        {
            throw new SessionExpiredException();
        }

        var header = new Dictionary<string, object?>
        {
            ["titleCd"] = TitleCode,
            ["userId"] = connection.BackendUserId,
            ["session"] = session,
            ["platform"] = Platform,
        };

        var body = MsgPackCodec.Encode(
            new object?[] { header, new object?[] { opcode, payloadJson } }
        );
        var envelope = await SendAsync(RunUrl, body, cancellationToken);

        if (envelope.Count == 0 || envelope[0] is not Dictionary<string, object?> meta)
        {
            throw new TekkenApiException("Cosmos API вернул некорректный ответ.");
        }

        var result = MetaLong(meta, "result");

        if (result == 1)
        {
            throw new SessionExpiredException();
        }

        if (result != 0)
        {
            throw new TekkenApiException($"Cosmos API вернул ошибку result={result}.");
        }

        var newSession = MetaString(meta, "session");

        if (!string.IsNullOrWhiteSpace(newSession) && newSession != session)
        {
            connection.ProtectedSession = protector.Protect(newSession);
            await repository.SaveConnectionAsync(connection, cancellationToken);
        }

        if (envelope.Count <= 2)
        {
            throw new TekkenApiException("Cosmos API вернул пустой ответ.");
        }

        return envelope[2] switch
        {
            string text => text,
            byte[] bytes => Encoding.UTF8.GetString(bytes),
            null => throw new TekkenApiException("Cosmos API вернул пустой ответ."),
            var other => other.ToString() ?? string.Empty,
        };
    }

    private async Task<List<object?>> SendAsync(
        string url,
        byte[] body,
        CancellationToken cancellationToken
    )
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Version = HttpVersion.Version20;
        request.VersionPolicy = HttpVersionPolicy.RequestVersionOrLower;
        request.Content = new ByteArrayContent(body);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/x-msgpack");
        request.Headers.TryAddWithoutValidation("User-Agent", "Pola/473324 (Cosmos 0.3.0; W64)");

        HttpResponseMessage response;

        try
        {
            var client = httpClientFactory.CreateClient(HttpClientName);
            response = await client.SendAsync(request, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new TekkenApiException("Нет связи с Tekken API. Попробуйте позже.");
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw new TekkenApiException($"Tekken API вернул HTTP {(int)response.StatusCode}.");
            }

            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            var decoded = MsgPackCodec.Decode(bytes, out _);

            return decoded as List<object?>
                ?? throw new TekkenApiException("Cosmos API вернул неожиданный формат ответа.");
        }
    }

    private static TekkenProfile ParseProfile(string json)
    {
        using var document = TekkenJson.Parse(json);
        var root = document.RootElement;

        return new TekkenProfile(
            TekkenJson.GetString(root, "pUserId"),
            TekkenJson.GetString(root, "playerName"),
            TekkenJson.GetString(root, "polarisId"),
            TekkenJson.GetString(root, "onlineId"),
            TekkenJson.GetInt(root, "platform"),
            TekkenJson.GetString(root, "mainCharaId"),
            TekkenJson.GetInt(root, "mainCharaRank"),
            TekkenJson.GetInt(root, "mainCharaRankPoint"),
            TekkenJson.GetInt(root, "tekkenPower")
        );
    }

    private static TekkenCharacterRank? ParseFriendCharacterRank(
        string json,
        string polarisId,
        string charaId
    )
    {
        using var document = TekkenJson.Parse(json);

        if (
            !document.RootElement.TryGetProperty("rankingList", out var list)
            || list.ValueKind != JsonValueKind.Array
        )
        {
            return null;
        }

        foreach (var item in list.EnumerateArray())
        {
            if (
                !string.Equals(
                    TekkenJson.GetString(item, "polarisId"),
                    polarisId,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                continue;
            }

            var rank = TekkenJson.GetInt(item, "rank");
            var score = TekkenJson.GetInt(item, "score");

            return rank is not null && score is not null
                ? new TekkenCharacterRank(charaId, rank, score)
                : null;
        }

        return null;
    }

    private static IReadOnlyList<TekkenBattleRecord> ParseHistory(string json, string polarisId)
    {
        using var document = TekkenJson.Parse(json);

        if (
            !document.RootElement.TryGetProperty("replayDetailList", out var list)
            || list.ValueKind != JsonValueKind.Array
        )
        {
            return [];
        }

        var result = new List<TekkenBattleRecord>();

        foreach (var item in list.EnumerateArray())
        {
            var battleId = TekkenJson.GetString(item, "battleId");
            var battleAt = TekkenJson.GetLong(item, "battleAt");
            var winResult = TekkenJson.GetInt(item, "winResult");

            if (
                string.IsNullOrWhiteSpace(battleId)
                || battleAt is null
                || winResult is null
                || TekkenJson.GetInt(item, "battleType") is not null and not 2
            )
            {
                continue;
            }

            var firstPolarisId = TekkenJson.GetString(item, "1pPolarisId");
            var secondPolarisId = TekkenJson.GetString(item, "2pPolarisId");
            var isFirst = string.Equals(
                firstPolarisId,
                polarisId,
                StringComparison.OrdinalIgnoreCase
            );
            var isSecond = string.Equals(
                secondPolarisId,
                polarisId,
                StringComparison.OrdinalIgnoreCase
            );

            if (!isFirst && !isSecond)
            {
                continue;
            }

            var isWin = isFirst ? winResult == 1 : winResult == 2;
            var prefix = isFirst ? "1p" : "2p";
            var opponentPrefix = isFirst ? "2p" : "1p";

            result.Add(
                new TekkenBattleRecord(
                    battleId,
                    DateTimeOffset.FromUnixTimeSeconds(battleAt.Value),
                    isWin,
                    TekkenJson.GetString(item, $"{prefix}CharaId"),
                    TekkenJson.GetString(item, $"{opponentPrefix}PolarisId"),
                    TekkenJson.GetString(item, $"{opponentPrefix}PlayerName")
                )
            );
        }

        return result;
    }

    private static long MetaLong(Dictionary<string, object?> meta, string key) =>
        meta.TryGetValue(key, out var value) && value is not null ? Convert.ToInt64(value) : 0;

    private static string? MetaString(Dictionary<string, object?> meta, string key) =>
        meta.TryGetValue(key, out var value) ? value?.ToString() : null;

    private static string? ExtractBackendUserId(object? payload)
    {
        if (payload is not List<object?> outer || outer.Count < 2)
        {
            return null;
        }

        if (Convert.ToInt64(outer[0] ?? 1) != 0)
        {
            return null;
        }

        return outer[1] is List<object?> inner && inner.Count > 0 ? inner[0]?.ToString() : null;
    }

    private sealed class SessionExpiredException : Exception;
}
