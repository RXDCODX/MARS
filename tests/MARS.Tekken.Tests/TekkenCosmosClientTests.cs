using System.Net;
using System.Text;
using MARS.Tekken.Application.Models;
using MARS.Tekken.Application.Ports;
using MARS.Tekken.Domain.Entities;
using MARS.Tekken.Infrastructure.Cosmos;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.Tekken.Tests;

public sealed class TekkenCosmosClientTests
{
    [Fact]
    public async Task GetProfile_AuthenticatesRotatesSessionAndParsesProfile()
    {
        var handler = new QueueHandler(
            EncodeAuth("session-1", "backend-user"),
            EncodeRun(0, "session-2", ProfileJson())
        );
        var repository = new ConnectionRepository();
        var client = new TekkenCosmosClient(
            new SingleClientFactory(handler),
            new FixedTickets(),
            new PrefixProtector(),
            repository,
            NullLogger<TekkenCosmosClient>.Instance
        );

        var profile = await client.GetProfileAsync(
            "2MB5qq2YQ7N8",
            TestContext.Current.CancellationToken
        );

        Assert.Equal("RXDCODX", profile.PlayerName);
        Assert.Equal("chr_0008", profile.MainCharaId);
        Assert.Equal(200_000, profile.MainCharaRankPoint);
        Assert.Equal("P:session-2", repository.Connection!.ProtectedSession);
        Assert.Equal("backend-user", repository.Connection.BackendUserId);
        Assert.Equal(2, handler.Requests.Count);

        // Auth-конверт: [header, [steamId, ticketHex, 0]] — третьим элементом
        // именно 0, как у игры: с 1 Cosmos отвечает result=1.
        var authEnvelope = Assert.IsType<List<object?>>(
            MsgPackCodec.Decode(handler.Bodies[0], out _)
        );
        var authPayload = Assert.IsType<List<object?>>(authEnvelope[1]);

        Assert.Equal(0L, authPayload[2]);
    }

    [Fact]
    public async Task GetProfile_OnResult1ReauthenticatesAndRetriesOnce()
    {
        var handler = new QueueHandler(
            EncodeAuth("session-1", "backend-user"),
            EncodeRun(1, "session-1", null),
            EncodeAuth("session-2", "backend-user"),
            EncodeRun(0, "session-3", ProfileJson())
        );
        var repository = new ConnectionRepository();
        var client = new TekkenCosmosClient(
            new SingleClientFactory(handler),
            new CountingTickets(),
            new PrefixProtector(),
            repository,
            NullLogger<TekkenCosmosClient>.Instance
        );

        var profile = await client.GetProfileAsync(
            "2MB5qq2YQ7N8",
            TestContext.Current.CancellationToken
        );

        Assert.Equal("RXDCODX", profile.PlayerName);
        Assert.Equal("P:session-3", repository.Connection!.ProtectedSession);
        Assert.Equal(4, handler.Requests.Count);
    }

    [Fact]
    public async Task ResolveUserId_SearchesTekkenIdAndReadsUserList()
    {
        var handler = new QueueHandler(
            EncodeAuth("s1", "backend"),
            EncodeRun(
                0,
                "s2",
                "{\"userList\":[{\"userListData\":{\"userId\":\"951220201127081021\",\"polarisId\":\"65B7tD5FDF4E\"}}]}"
            )
        );
        var client = new TekkenCosmosClient(
            new SingleClientFactory(handler),
            new FixedTickets(),
            new PrefixProtector(),
            new ConnectionRepository(),
            NullLogger<TekkenCosmosClient>.Instance
        );

        var userId = await client.ResolveUserIdAsync(
            "65B7tD5FDF4E",
            TestContext.Current.CancellationToken
        );

        Assert.Equal("951220201127081021", userId);

        var envelope = Assert.IsType<List<object?>>(MsgPackCodec.Decode(handler.Bodies[1], out _));
        var call = Assert.IsType<List<object?>>(envelope[1]);

        Assert.Equal(102L, call[0]);
        Assert.Contains("\"searchType\":2", (string)call[1]!, StringComparison.Ordinal);
        Assert.Contains("\"word\":\"65B7tD5FDF4E\"", (string)call[1]!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ResolveUserId_FallsBackToOwnProfileWhenSearchHidesSelf()
    {
        var handler = new QueueHandler(
            EncodeAuth("s1", "backend-user"),
            EncodeRun(0, "s2", "{\"userList\":[]}"),
            EncodeRun(0, "s3", ProfileJson())
        );
        var client = new TekkenCosmosClient(
            new SingleClientFactory(handler),
            new FixedTickets(),
            new PrefixProtector(),
            new ConnectionRepository(),
            NullLogger<TekkenCosmosClient>.Instance
        );

        var userId = await client.ResolveUserIdAsync(
            "2MB5qq2YQ7N8",
            TestContext.Current.CancellationToken
        );

        Assert.Equal("backend-user", userId);
        Assert.Equal(3, handler.Requests.Count);
    }

    [Fact]
    public async Task ResolveUserId_WithoutUserThrows()
    {
        var handler = new QueueHandler(
            EncodeAuth("s1", "backend"),
            EncodeRun(0, "s2", "{\"userList\":[]}"),
            EncodeRun(0, "s3", "{\"polarisId\":\"other\"}")
        );
        var client = new TekkenCosmosClient(
            new SingleClientFactory(handler),
            new FixedTickets(),
            new PrefixProtector(),
            new ConnectionRepository(),
            NullLogger<TekkenCosmosClient>.Instance
        );

        await Assert.ThrowsAsync<TekkenApiException>(() =>
            client.ResolveUserIdAsync("65B7tD5FDF4E", TestContext.Current.CancellationToken)
        );
    }

    [Fact]
    public async Task GetRankedHistory_ParsesTargetAsFirstAndSecondPlayer()
    {
        var history =
            "{\"replayDetailList\":["
            + "{\"battleId\":\"b1\",\"battleType\":2,\"winResult\":1,\"battleAt\":1797249223,\"1pPolarisId\":\"2MB5qq2YQ7N8\",\"1pCharaId\":\"chr_0008\",\"2pPolarisId\":\"other\",\"2pPlayerName\":\"Opponent\"},"
            + "{\"battleId\":\"b2\",\"battleType\":2,\"winResult\":1,\"battleAt\":1797249224,\"1pPolarisId\":\"other\",\"2pPolarisId\":\"2MB5qq2YQ7N8\",\"2pCharaId\":\"chr_0014\"},"
            + "{\"battleId\":\"b3\",\"battleType\":2,\"winResult\":1,\"battleAt\":1797249225,\"1pPolarisId\":\"other\",\"2pPolarisId\":\"another\"}"
            + "]}";
        var handler = new QueueHandler(EncodeAuth("s1", "backend"), EncodeRun(0, "s2", history));
        var client = new TekkenCosmosClient(
            new SingleClientFactory(handler),
            new FixedTickets(),
            new PrefixProtector(),
            new ConnectionRepository(),
            NullLogger<TekkenCosmosClient>.Instance
        );

        var records = await client.GetRankedHistoryAsync(
            "2MB5qq2YQ7N8",
            TestContext.Current.CancellationToken
        );

        Assert.Equal(2, records.Count);
        Assert.True(records[0].IsWin);
        Assert.Equal("chr_0008", records[0].CharaId);
        Assert.False(records[1].IsWin);
        Assert.Equal("chr_0014", records[1].CharaId);

        // Версия боевого протокола из живого захвата 23.12.2026: с устаревшей
        // сервер возвращает пустой replayDetailList.
        var envelope = Assert.IsType<List<object?>>(MsgPackCodec.Decode(handler.Bodies[1], out _));
        var payload = (string)Assert.IsType<List<object?>>(envelope[1])[1]!;

        Assert.Contains("\"battleVersion\":30305", payload, StringComparison.Ordinal);
        Assert.Contains("\"battleType\":0", payload, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetFriendCharacterRank_UsesSeasonFrom100AndFriendsLeaderboard2700()
    {
        var summaryJson =
            "{\"polarisId\":\"2MB5qq2YQ7N8\",\"playerName\":\"tekken_fanat\",\"seasonId\":3,\"charaBattleList\":[]}";
        var leaderboardJson =
            "{\"rankingList\":["
            + "{\"playerName\":\"HowCarried.EWHK\",\"polarisId\":\"5T6rA5EggAyn\",\"score\":355000,\"rank\":34,\"charaId\":\"chr_0018\"},"
            + "{\"playerName\":\"RXDCODX\",\"polarisId\":\"2jDRYgYEBjH4\",\"score\":346110,\"rank\":33,\"charaId\":\"chr_0018\"}"
            + "]}";
        var handler = new QueueHandler(
            EncodeAuth("s1", "backend"),
            EncodeRun(0, "s2", summaryJson),
            EncodeRun(0, "s3", leaderboardJson)
        );
        var client = new TekkenCosmosClient(
            new SingleClientFactory(handler),
            new FixedTickets(),
            new PrefixProtector(),
            new ConnectionRepository(),
            NullLogger<TekkenCosmosClient>.Instance
        );

        var character = await client.GetFriendCharacterRankAsync(
            "76561198065669924",
            "2jDRYgYEBjH4",
            "chr_0018",
            TestContext.Current.CancellationToken
        );

        Assert.Equal(new TekkenCharacterRank("chr_0018", 33, 346_110), character);

        var summaryEnvelope = Assert.IsType<List<object?>>(
            MsgPackCodec.Decode(handler.Bodies[1], out _)
        );
        var summaryCall = Assert.IsType<List<object?>>(summaryEnvelope[1]);
        var summaryPayload = (string)Assert.IsType<List<object?>>(summaryEnvelope[1])[1]!;

        Assert.Equal(100L, summaryCall[0]);
        Assert.Contains("\"areaId\":\"6\"", summaryPayload, StringComparison.Ordinal);
        Assert.Contains("\"language\":\"ru\"", summaryPayload, StringComparison.Ordinal);
        Assert.Contains("\"place\":\"5\"", summaryPayload, StringComparison.Ordinal);
        Assert.Contains("\"version\":30310", summaryPayload, StringComparison.Ordinal);
        Assert.Contains(
            "\"pUserId\":\"76561198065669924\"",
            summaryPayload,
            StringComparison.Ordinal
        );

        var leaderboardEnvelope = Assert.IsType<List<object?>>(
            MsgPackCodec.Decode(handler.Bodies[2], out _)
        );
        var leaderboardCall = Assert.IsType<List<object?>>(leaderboardEnvelope[1]);
        var leaderboardPayload = (string)Assert.IsType<List<object?>>(leaderboardEnvelope[1])[1]!;

        Assert.Equal(2700L, leaderboardCall[0]);
        Assert.Contains("\"leaderboardType\":2", leaderboardPayload, StringComparison.Ordinal);
        Assert.Contains("\"seasonId\":\"3\"", leaderboardPayload, StringComparison.Ordinal);
        Assert.Contains("\"upperRanking\":1", leaderboardPayload, StringComparison.Ordinal);
        Assert.Contains("\"platformFlag\":false", leaderboardPayload, StringComparison.Ordinal);
        Assert.Contains("\"charaId\":\"chr_0018\"", leaderboardPayload, StringComparison.Ordinal);
        Assert.Contains("\"seasonFlag\":true", leaderboardPayload, StringComparison.Ordinal);
        Assert.Contains("\"friendFlag\":true", leaderboardPayload, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetFriendCharacterRank_WhenTargetNotInRanking_ReturnsNull()
    {
        var summaryJson = "{\"seasonId\":3}";
        var leaderboardJson =
            "{\"rankingList\":["
            + "{\"playerName\":\"HowCarried.EWHK\",\"polarisId\":\"5T6rA5EggAyn\",\"score\":355000,\"rank\":34,\"charaId\":\"chr_0018\"}"
            + "]}";
        var handler = new QueueHandler(
            EncodeAuth("s1", "backend"),
            EncodeRun(0, "s2", summaryJson),
            EncodeRun(0, "s3", leaderboardJson)
        );
        var client = new TekkenCosmosClient(
            new SingleClientFactory(handler),
            new FixedTickets(),
            new PrefixProtector(),
            new ConnectionRepository(),
            NullLogger<TekkenCosmosClient>.Instance
        );

        var character = await client.GetFriendCharacterRankAsync(
            "76561198065669924",
            "2jDRYgYEBjH4",
            "chr_0018",
            TestContext.Current.CancellationToken
        );

        Assert.Null(character);
    }

    [Fact]
    public void TekkenJson_EscapesRawControlCharactersInPlayerName()
    {
        using var document = TekkenJson.Parse("{\"playerName\":\"Bad\u0001Name\",\"platform\":3}");

        Assert.Equal("Bad\u0001Name", TekkenJson.GetString(document.RootElement, "playerName"));
    }

    [Fact]
    public void MsgPackCodec_EncodesPositiveIntegersAsUnsigned()
    {
        // Opcode 601 = 0x0259: Cosmos принимает его только как uint16 (0xcd),
        // а int64 (0xd3) отвергает с "API番号が不正です".
        var encoded = MsgPackCodec.Encode(new object?[] { 601, 1 });

        Assert.Equal(new byte[] { 0x92, 0xcd, 0x02, 0x59, 0x01 }, encoded);
        Assert.Equal(
            new long[] { 601, 1 },
            Assert.IsType<List<object?>>(MsgPackCodec.Decode(encoded, out _))!.Cast<long>()
        );
    }

    [Fact]
    public void MsgPackCodec_RoundTripsNestedEnvelope()
    {
        var original = new object?[]
        {
            new Dictionary<string, object?> { ["result"] = 0, ["session"] = "s" },
            0,
            "json",
            "",
        };

        var encoded = MsgPackCodec.Encode(original);
        var decoded = MsgPackCodec.Decode(encoded, out var consumed) as List<object?>;

        Assert.Equal(encoded.Length, consumed);
        Assert.NotNull(decoded);
        var meta = Assert.IsType<Dictionary<string, object?>>(decoded![0]);
        Assert.Equal("s", meta["session"]);

        var binary = MsgPackCodec.Decode([0xc4, 0x02, 0x01, 0x02], out var binaryConsumed);
        Assert.Equal(new byte[] { 1, 2 }, Assert.IsType<byte[]>(binary));
        Assert.Equal(4, binaryConsumed);
    }

    private static string ProfileJson() =>
        "{\"pUserId\":\"76561198000000000\",\"playerName\":\"RXDCODX\",\"polarisId\":\"2MB5qq2YQ7N8\",\"onlineId\":\"76561198000000000\",\"platform\":3,\"mainCharaId\":\"chr_0008\",\"mainCharaRank\":25,\"mainCharaRankPoint\":200000,\"tekkenPower\":400000}";

    private static byte[] EncodeAuth(string session, string backendUserId) =>
        MsgPackCodec.Encode(
            new object?[]
            {
                new Dictionary<string, object?>
                {
                    ["result"] = 0,
                    ["date"] = "2026/12/16 10:00:00",
                    ["session"] = session,
                },
                new object?[] { 0, new object?[] { backendUserId, 0 } },
            }
        );

    private static byte[] EncodeRun(int result, string session, string? json) =>
        MsgPackCodec.Encode(
            new object?[]
            {
                new Dictionary<string, object?>
                {
                    ["result"] = result,
                    ["date"] = "2026/12/16 10:00:00",
                    ["session"] = session,
                },
                0,
                json,
                "",
            }
        );

    private sealed class SingleClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class QueueHandler(params byte[][] responses) : HttpMessageHandler
    {
        private readonly Queue<byte[]> _responses = new(responses);

        public List<string> Requests { get; } = [];

        public List<byte[]> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            Requests.Add(request.RequestUri!.AbsoluteUri);
            var body = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            Assert.NotEmpty(body);
            Bodies.Add(body);
            var response = _responses.Dequeue();

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(response),
            };
        }
    }

    private sealed class FixedTickets : ISteamAuthTicketProvider
    {
        public string SteamId64 => "76561198000000000";

        public Task<SteamAuthTicket> GetTicketAsync(
            CancellationToken cancellationToken = default
        ) => Task.FromResult(new SteamAuthTicket(SteamId64, "AABB"));
    }

    private sealed class CountingTickets : ISteamAuthTicketProvider
    {
        public int Calls { get; private set; }

        public Task<SteamAuthTicket> GetTicketAsync(CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(new SteamAuthTicket("76561198000000000", $"AABB{Calls}"));
        }
    }

    private sealed class PrefixProtector : ITekkenSessionProtector
    {
        public string Protect(string value) => $"P:{value}";

        public string? Unprotect(string protectedValue) =>
            protectedValue.StartsWith("P:", StringComparison.Ordinal) ? protectedValue[2..] : null;
    }

    private sealed class ConnectionRepository : ITekkenRepository
    {
        public TekkenConnectionState? Connection { get; private set; }

        public Task<TekkenConnectionState?> GetConnectionAsync(
            CancellationToken cancellationToken = default
        ) => Task.FromResult(Connection);

        public Task SaveConnectionAsync(
            TekkenConnectionState connection,
            CancellationToken cancellationToken = default
        )
        {
            Connection = connection;
            return Task.CompletedTask;
        }

        public Task<TrackerSettings> GetSettingsAsync(
            CancellationToken cancellationToken = default
        ) => Task.FromResult(new TrackerSettings());

        public Task SaveSettingsAsync(
            TrackerSettings settings,
            CancellationToken cancellationToken = default
        ) => Task.CompletedTask;

        public Task<TrackedTarget?> GetTargetAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<TrackedTarget?>(null);

        public Task SaveTargetAsync(
            TrackedTarget target,
            CancellationToken cancellationToken = default
        ) => Task.CompletedTask;

        public Task<IReadOnlySet<string>> GetKnownBattleIdsAsync(
            string polarisId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<IReadOnlySet<string>>(new HashSet<string>());

        public Task SavePollResultAsync(
            TrackedTarget target,
            IReadOnlyCollection<RankedBattle> newBattles,
            RankPointChange? pointChange,
            CancellationToken cancellationToken = default
        ) => Task.CompletedTask;

        public Task ClearTargetAndDataAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<IReadOnlyList<RankedBattle>> GetBattlesSinceAsync(
            string polarisId,
            DateTimeOffset sinceUtc,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<IReadOnlyList<RankedBattle>>([]);

        public Task<IReadOnlyList<RankPointChange>> GetPointChangesSinceAsync(
            string polarisId,
            DateTimeOffset sinceUtc,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<IReadOnlyList<RankPointChange>>([]);
    }
}
