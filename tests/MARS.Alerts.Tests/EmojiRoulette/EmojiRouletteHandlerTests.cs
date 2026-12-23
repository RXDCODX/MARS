using MARS.Alerts.Application.TwitchRewards._8_EmojiRoulette;
using MARS.Alerts.Application.TwitchRewards.Routing;
using MARS.Alerts.Application.TwitchRewards.Services.Validation;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Twitch;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Contracts.Twitch.Control;
using MARS.Twitch.Models;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using ChatSendRequest = MARS.Shared.Contracts.Twitch.Control.TwitchChatSendRequest;

namespace MARS.Alerts.Tests.EmojiRoulette;

/// <summary>
/// Обработчик награды и команды Эмодзи-рулетки: повторная активация
/// игнорируется с сообщением в чат, команда проходит через очередь, а при
/// недоступном каталоге возвращается текст ошибки.
/// </summary>
public class EmojiRouletteHandlerTests
{
    private readonly Mock<ITwitchApi> _twitch = new();
    private readonly Mock<IMarsGrpcClient> _grpc = new();
    private readonly Mock<IEmojiCatalogCache> _catalogCache = new();
    private readonly ManualTimeProvider _time = new(
        new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero)
    );

    public EmojiRouletteHandlerTests()
    {
        _grpc.Setup(client => client.Twitch).Returns(_twitch.Object);
        _catalogCache
            .Setup(cache => cache.GetCatalogAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([Item("Kappa")]);
    }

    /// <summary>
    /// Метаданные награды: цвет как у мини-игр на 6-7 баллов, стоимость 8 и
    /// промпт с обоими правилами, влезающий в лимит Twitch.
    /// </summary>
    [Fact]
    public void RewardMetadataDescribesRules()
    {
        var handler = CreateHandler(CreateQueue(new RecordingTurnProcessor()));

        Assert.Equal(8, handler.Cost);
        Assert.Equal(System.Drawing.Color.FromArgb(247, 0, 255), handler.Color);

        var description = handler.AlertDescription;
        Assert.Equal(
            "Крути три эмодзи: 3 одинаковых — возврат активации (8 баллов), 3 каппы — возврат всех баллов, потраченных на награды канала!",
            description
        );
        Assert.Contains("3 одинаковых", description, StringComparison.Ordinal);
        Assert.Contains("возврат активации", description, StringComparison.Ordinal);
        Assert.Contains("8 баллов", description, StringComparison.Ordinal);
        Assert.Contains("3 каппы", description, StringComparison.Ordinal);
        Assert.Contains("возврат всех баллов", description, StringComparison.Ordinal);
        Assert.Contains("награды канала", description, StringComparison.Ordinal);
        Assert.True(
            description.Length <= 200,
            $"Промпт длиннее лимита Twitch: {description.Length}"
        );
    }

    [Fact]
    public async Task DuplicateRedemptionIsIgnoredWithChatNotice()
    {
        var ct = TestContext.Current.CancellationToken;
        var queue = CreateQueue(new RecordingTurnProcessor());
        var handler = CreateHandler(queue);
        var redemption = new RewardRedeemedEvent
        {
            Cost = 8,
            User = User(),
            UserName = "viewer",
            RewardId = "reward-1",
            MessageId = "message-1",
        };

        await handler.HandleAsync(redemption, ct);
        await handler.HandleAsync(redemption, ct);

        _twitch.Verify(
            twitch =>
                twitch.SendChatMessageAsync(
                    It.Is<ChatSendRequest>(request => request.Message.Contains("уже есть")),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
        // Повтор игнорируется без возврата баллов.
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
    }

    [Fact]
    public async Task CommandWithUnknownUserReturnsErrorText()
    {
        _twitch
            .Setup(twitch => twitch.EnsureUserByLoginAsync("ghost", It.IsAny<CancellationToken>()))
            .ReturnsAsync((TwitchUserDto?)null);
        var handler = CreateHandler(CreateQueue(new RecordingTurnProcessor()));

        var result = await handler.InvokeFromCommandAsync(
            new EmojiRouletteAlertCommandPayload(string.Empty, "ghost", null),
            TestContext.Current.CancellationToken
        );

        Assert.Contains("Не удалось определить Twitch ID", result);
    }

    [Fact]
    public async Task CommandReturnsErrorWhenCatalogIsEmpty()
    {
        _catalogCache
            .Setup(cache => cache.GetCatalogAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        var handler = CreateHandler(CreateQueue(new RecordingTurnProcessor()));

        var result = await handler.InvokeFromCommandAsync(
            new EmojiRouletteAlertCommandPayload("42", "viewer", null),
            TestContext.Current.CancellationToken
        );

        Assert.Contains("недоступен", result);
    }

    [Fact]
    public async Task CommandGoesThroughQueue()
    {
        var ct = TestContext.Current.CancellationToken;
        var processor = new RecordingTurnProcessor();
        var queue = CreateQueue(processor);
        var handler = CreateHandler(queue);

        await queue.StartAsync(ct);
        try
        {
            var result = await handler.InvokeFromCommandAsync(
                new EmojiRouletteAlertCommandPayload("42", "viewer", null),
                ct
            );

            Assert.Contains("очередь", result);

            var played = await processor.NextAsync(ct).WaitAsync(TimeSpan.FromSeconds(10), ct);
            Assert.True(played.IsCommand);
            Assert.Equal("42", played.User.TwitchId);
        }
        finally
        {
            await queue.StopAsync(CancellationToken.None);
        }
    }

    private EmojiRouletteQueue CreateQueue(RecordingTurnProcessor processor) =>
        new(
            processor,
            new EmojiRouletteCooldowns(_time),
            _time,
            NullLogger<EmojiRouletteQueue>.Instance
        );

    private EmojiRouletteHandler CreateHandler(EmojiRouletteQueue queue) =>
        new(
            NullLogger<EmojiRouletteHandler>.Instance,
            _grpc.Object,
            queue,
            _catalogCache.Object,
            new Mock<ITwitchEventValidationService>().Object,
            new TestApplicationLifetime(),
            new RewardEventManager()
        );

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
}
