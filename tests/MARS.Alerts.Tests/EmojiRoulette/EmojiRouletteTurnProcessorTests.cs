using Grpc.Core;
using MARS.Alerts.Application.TwitchRewards._8_EmojiRoulette;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Twitch;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Contracts.Twitch.Control;
using MARS.Twitch.Models;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Alerts.Tests.EmojiRoulette;

/// <summary>
/// Один ход Эмодзи-рулетки: событие оверлея, возвраты по итогу, их отказ и
/// накопление частичного результата между попытками.
/// </summary>
public class EmojiRouletteTurnProcessorTests
{
    private static readonly IReadOnlyList<EmoteCatalogItemDto> Catalog =
    [
        Item("Kappa"),
        Item("Keepo"),
        Item("PogChamp"),
        Item("LUL"),
        Item("ResidentSleeper"),
    ];

    private readonly List<string> _chat = [];
    private readonly Mock<ITwitchApi> _twitch = new();
    private readonly Mock<IEmojiCatalogCache> _catalogCache = new();
    private readonly TestOverlayHub _hub = new();
    private readonly EmojiRouletteOutcomePicker _picker = new();

    public EmojiRouletteTurnProcessorTests()
    {
        _catalogCache
            .Setup(cache => cache.GetCatalogAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Catalog);

        _twitch
            .Setup(twitch =>
                twitch.SendChatMessageAsync(
                    It.IsAny<TwitchChatSendRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Callback<TwitchChatSendRequest, CancellationToken>(
                (request, _) => _chat.Add(request.Message)
            )
            .ReturnsAsync(true);
    }

    [Fact]
    public async Task MissSendsEventWithZeroRefunds()
    {
        var ct = TestContext.Current.CancellationToken;
        var events = CaptureHubEvents();

        var played = await CreateProcessor(50).ProcessAsync(Redemption(), ct);

        Assert.True(played);
        var sent = Assert.Single(events);
        Assert.Equal(EmojiRouletteOutcome.Miss, sent.Outcome);
        Assert.Equal(0, sent.RefundedPoints);
        Assert.Equal(0, sent.RefundedRedemptions);
        Assert.Equal(3, sent.Slots.Count);
        Assert.Equal("42", sent.User?.TwitchId);
        VerifyNoRefunds();
        Assert.Empty(_chat);
    }

    [Fact]
    public async Task SameEmojiRefundsCurrentRedemption()
    {
        var ct = TestContext.Current.CancellationToken;
        var events = CaptureHubEvents();
        SetupRewardRefund(true);

        await CreateProcessor(0).ProcessAsync(Redemption(), ct);

        var sent = Assert.Single(events);
        Assert.Equal(EmojiRouletteOutcome.SameEmoji, sent.Outcome);
        Assert.Equal(8, sent.RefundedPoints);
        _twitch.Verify(
            twitch =>
                twitch.RefundRewardAsync(
                    "reward-1",
                    It.Is<IReadOnlyList<string>>(ids => ids.Contains("message-1")),
                    It.IsAny<string?>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
        Assert.Empty(_chat);
    }

    /// <summary>
    /// Возвращается стоимость самой активации, а не зашитые 8 баллов.
    /// </summary>
    [Fact]
    public async Task SameEmojiReportsActivationCost()
    {
        var ct = TestContext.Current.CancellationToken;
        var events = CaptureHubEvents();
        SetupRewardRefund(true);

        await CreateProcessor(0).ProcessAsync(Redemption(cost: 12), ct);

        Assert.Equal(12, Assert.Single(events).RefundedPoints);
    }

    [Fact]
    public async Task SameEmojiCommandHasNothingToRefund()
    {
        var ct = TestContext.Current.CancellationToken;
        var events = CaptureHubEvents();

        await CreateProcessor(0)
            .ProcessAsync(new EmojiRouletteActivation(User(), null, null, true, 0), ct);

        var sent = Assert.Single(events);
        Assert.Equal(EmojiRouletteOutcome.SameEmoji, sent.Outcome);
        Assert.Equal(0, sent.RefundedPoints);
        VerifyNoRefunds();
        Assert.Empty(_chat);
    }

    [Fact]
    public async Task JackpotRefundsAllUserRedemptions()
    {
        var ct = TestContext.Current.CancellationToken;
        var events = CaptureHubEvents();
        _twitch
            .Setup(twitch =>
                twitch.RefundUserPendingRedemptionsAsync(
                    "42",
                    It.IsAny<string?>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new UserRefundResult(true, 3, 24));

        await CreateProcessor(15).ProcessAsync(Redemption(), ct);

        var sent = Assert.Single(events);
        Assert.Equal(EmojiRouletteOutcome.Jackpot, sent.Outcome);
        Assert.Equal(24, sent.RefundedPoints);
        Assert.Equal(3, sent.RefundedRedemptions);
        // Джекпот объявляется в чате, обычные итоги молчат.
        Assert.Single(_chat);
    }

    /// <summary>
    /// Вторая попытка возврата после сбоя: событие несёт результат успешной
    /// попытки, а не ноль.
    /// </summary>
    [Fact]
    public async Task JackpotRetryReportsResultOfSecondAttempt()
    {
        var ct = TestContext.Current.CancellationToken;
        var events = CaptureHubEvents();
        _twitch
            .SetupSequence(twitch =>
                twitch.RefundUserPendingRedemptionsAsync(
                    It.IsAny<string>(),
                    It.IsAny<string?>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new RpcException(new Status(StatusCode.Unavailable, "twitch down")))
            .ReturnsAsync(new UserRefundResult(true, 2, 16));

        await CreateProcessor(15).ProcessAsync(Redemption(), ct);

        var sent = Assert.Single(events);
        Assert.Equal(16, sent.RefundedPoints);
        Assert.Equal(2, sent.RefundedRedemptions);
        _twitch.Verify(
            twitch =>
                twitch.RefundUserPendingRedemptionsAsync(
                    It.IsAny<string>(),
                    It.IsAny<string?>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Exactly(2)
        );
        Assert.Single(_chat);
    }

    /// <summary>
    /// Частичный возврат первой попытки не теряется, когда вторая падает.
    /// </summary>
    [Fact]
    public async Task JackpotAccumulatesPartialRefundsBetweenAttempts()
    {
        var ct = TestContext.Current.CancellationToken;
        var events = CaptureHubEvents();
        _twitch
            .SetupSequence(twitch =>
                twitch.RefundUserPendingRedemptionsAsync(
                    It.IsAny<string>(),
                    It.IsAny<string?>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new UserRefundResult(false, 1, 8))
            .ThrowsAsync(new RpcException(new Status(StatusCode.Unavailable, "twitch down")));

        await CreateProcessor(15).ProcessAsync(Redemption(), ct);

        var sent = Assert.Single(events);
        Assert.Equal(8, sent.RefundedPoints);
        Assert.Equal(1, sent.RefundedRedemptions);
        Assert.Single(_chat);
    }

    [Fact]
    public async Task EmptyCatalogRefundsAndSendsNoEvent()
    {
        var ct = TestContext.Current.CancellationToken;
        var events = CaptureHubEvents();
        _catalogCache
            .Setup(cache => cache.GetCatalogAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        SetupRewardRefund(true);

        var played = await CreateProcessor(0).ProcessAsync(Redemption(), ct);

        Assert.False(played);
        Assert.Empty(events);
        _twitch.Verify(
            twitch =>
                twitch.RefundRewardAsync(
                    "reward-1",
                    It.IsAny<IReadOnlyList<string>>(),
                    It.IsAny<string?>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
        Assert.Contains("возвращены", Assert.Single(_chat));
    }

    /// <summary>
    /// Если возврат не удался, чат не должен утверждать, что баллы вернулись:
    /// сообщение одно и говорит о неудаче.
    /// </summary>
    [Fact]
    public async Task EmptyCatalogWithFailedRefundReportsFailure()
    {
        var ct = TestContext.Current.CancellationToken;
        var events = CaptureHubEvents();
        _catalogCache
            .Setup(cache => cache.GetCatalogAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _twitch
            .Setup(twitch =>
                twitch.RefundRewardAsync(
                    It.IsAny<string>(),
                    It.IsAny<IReadOnlyList<string>>(),
                    It.IsAny<string?>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new RpcException(new Status(StatusCode.Unavailable, "twitch down")));

        await CreateProcessor(0).ProcessAsync(Redemption(), ct);

        Assert.Empty(events);
        Assert.Contains("вернуть баллы не удалось", Assert.Single(_chat));
    }

    [Fact]
    public async Task RefundFailureIsRetriedOnceAndReportedAsZero()
    {
        var ct = TestContext.Current.CancellationToken;
        var events = CaptureHubEvents();
        _twitch
            .Setup(twitch =>
                twitch.RefundRewardAsync(
                    It.IsAny<string>(),
                    It.IsAny<IReadOnlyList<string>>(),
                    It.IsAny<string?>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new RpcException(new Status(StatusCode.Unavailable, "twitch down")));

        await CreateProcessor(0).ProcessAsync(Redemption(), ct);

        var sent = Assert.Single(events);
        Assert.Equal(EmojiRouletteOutcome.SameEmoji, sent.Outcome);
        Assert.Equal(0, sent.RefundedPoints);
        _twitch.Verify(
            twitch =>
                twitch.RefundRewardAsync(
                    It.IsAny<string>(),
                    It.IsAny<IReadOnlyList<string>>(),
                    It.IsAny<string?>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Exactly(2)
        );
        Assert.Single(_chat);
    }

    private EmojiRouletteTurnProcessor CreateProcessor(params int[] randomValues)
    {
        var grpc = new Mock<IMarsGrpcClient>();
        grpc.Setup(client => client.Twitch).Returns(_twitch.Object);

        return new EmojiRouletteTurnProcessor(
            grpc.Object,
            _hub,
            _catalogCache.Object,
            _picker,
            NullLogger<EmojiRouletteTurnProcessor>.Instance,
            new SequenceRandom(randomValues)
        );
    }

    private List<EmojiRouletteEvent> CaptureHubEvents()
    {
        var events = new List<EmojiRouletteEvent>();
        _hub.ClientsMock.Setup(hub => hub.EmojiRoulette(It.IsAny<EmojiRouletteEvent>()))
            .Callback<EmojiRouletteEvent>(events.Add)
            .Returns(Task.CompletedTask);

        return events;
    }

    private void SetupRewardRefund(bool result) =>
        _twitch
            .Setup(twitch =>
                twitch.RefundRewardAsync(
                    It.IsAny<string>(),
                    It.IsAny<IReadOnlyList<string>>(),
                    It.IsAny<string?>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(result);

    private void VerifyNoRefunds()
    {
        _twitch.Verify(
            twitch =>
                twitch.RefundRewardAsync(
                    It.IsAny<string>(),
                    It.IsAny<IReadOnlyList<string>>(),
                    It.IsAny<string?>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
        _twitch.Verify(
            twitch =>
                twitch.RefundUserPendingRedemptionsAsync(
                    It.IsAny<string>(),
                    It.IsAny<string?>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    private static EmojiRouletteActivation Redemption(int cost = 8) =>
        new(User(), "reward-1", "message-1", false, cost);

    private static TwitchUserDto User() =>
        new()
        {
            TwitchId = "42",
            UserLogin = "viewer",
            DisplayName = "Viewer",
        };

    private static EmoteCatalogItemDto Item(string name) =>
        new()
        {
            Provider = "twitch",
            Scope = "global",
            EmoteId = name,
            Name = name,
        };

    /// <summary>
    /// Управляемая последовательность бросков: первый вызов выбирает итог,
    /// следующие — барабаны, поэтому тест задаёт нужный сценарий одним числом.
    /// </summary>
    private sealed class SequenceRandom(params int[] values) : Random
    {
        private int _index;

        public override int Next(int maxValue)
        {
            var value = values[Math.Min(_index, values.Length - 1)];
            _index++;
            return maxValue <= 0 ? 0 : Math.Abs(value) % maxValue;
        }
    }
}
