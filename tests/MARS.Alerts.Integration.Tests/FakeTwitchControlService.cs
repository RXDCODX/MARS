using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using MARS.Shared.Contracts.Twitch.Control;

namespace MARS.Alerts.Integration.Tests;

/// <summary>
/// Поддельный MARS.Twitch на gRPC-границе: отдаёт каталог эмодзи, пользователя,
/// успешные возвраты и запоминает сообщения чата.
/// </summary>
/// <remarks>
/// Живой Twitch за этой границей требует OAuth-токена и действия пользователя
/// (вход, реальное погашение награды), поэтому в интеграционном тесте подменяется
/// только он: Alerts ходит в заглушку своим боевым gRPC-клиентом.
/// </remarks>
internal sealed class FakeTwitchControlService : TwitchControlService.TwitchControlServiceBase
{
    private readonly List<string> _chatMessages = [];
    private int _catalogRequests;

    /// <summary>Каталог, который отдаёт эмодзи-рулетке <c>GetEmoteCatalog</c>.</summary>
    public IReadOnlyList<EmoteCatalogEntry> Catalog { get; set; } =
    [
        new()
        {
            Provider = "twitch",
            Scope = "global",
            EmoteId = "25",
            Name = "Kappa",
        },
        new()
        {
            Provider = "twitch",
            Scope = "global",
            EmoteId = "1902",
            Name = "Keepo",
        },
        new()
        {
            Provider = "twitch",
            Scope = "global",
            EmoteId = "88",
            Name = "PogChamp",
        },
        new()
        {
            Provider = "twitch",
            Scope = "global",
            EmoteId = "425618",
            Name = "LUL",
        },
    ];

    /// <summary>Сколько раз рулетка запросила каталог.</summary>
    public int CatalogRequests => Volatile.Read(ref _catalogRequests);

    /// <summary>Сообщения, отправленные в чат.</summary>
    public IReadOnlyList<string> ChatMessages
    {
        get
        {
            lock (_chatMessages)
            {
                return [.. _chatMessages];
            }
        }
    }

    public override Task<EmoteCatalogResponse> GetEmoteCatalog(
        Empty request,
        ServerCallContext context
    )
    {
        Interlocked.Increment(ref _catalogRequests);
        var response = new EmoteCatalogResponse();
        response.Entries.AddRange(Catalog);
        return Task.FromResult(response);
    }

    public override Task<TwitchUser> GetFullUserById(
        GetUserByIdRequest request,
        ServerCallContext context
    ) => Task.FromResult(ToUser(request.TwitchId));

    public override Task<TwitchUser> EnsureUserByLogin(
        GetUserByLoginRequest request,
        ServerCallContext context
    ) => Task.FromResult(ToUser("42", request.Login));

    public override Task<BoolResult> SendChatMessage(
        TwitchChatSendRequest request,
        ServerCallContext context
    )
    {
        lock (_chatMessages)
        {
            _chatMessages.Add(request.Message);
        }

        return Task.FromResult(new BoolResult { Success = true });
    }

    public override Task<BoolResult> RefundReward(
        RewardRefundRequest request,
        ServerCallContext context
    ) => Task.FromResult(new BoolResult { Success = true });

    public override Task<UserRefundResponse> RefundUserPendingRedemptions(
        UserRefundRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            new UserRefundResponse
            {
                Success = true,
                RefundedCount = 1,
                RefundedPoints = 8,
            }
        );

    private static TwitchUser ToUser(string twitchId, string login = "viewer") =>
        new()
        {
            TwitchId = twitchId,
            UserLogin = login,
            DisplayName = login,
        };
}
