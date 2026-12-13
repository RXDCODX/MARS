using MARS.Shared.Kernel.Text;
using MARS.Telegram.Application.Services;
using MARS.Telegram.Infrastructure.MTProto.Messaging;
using MARS.Telegram.Infrastructure.MTProto.Models;
using MARS.Telegram.Infrastructure.MTProto.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TL;

namespace MARS.Telegram.Tests.Services;

/// <summary>
/// Публикация исправленных ссылок по правилам из MARS.Settings.
/// </summary>
/// <remarks>
/// База настоящая (PostgreSQL из Testcontainers): из неё берётся заголовок чата.
/// Сеть и правила заменены заглушками, поэтому тест проверяет решения обработчика,
/// а не Telegram и не gRPC.
/// </remarks>
public sealed class TelegramLinkRuleReplacerTests : IDisposable
{
    private const long ChatId = -1001234567890;
    private const int MessageId = 10;
    private const string Pattern = @"https?://(?:www\.)?x\.com(/[^\s]*)?";
    private const string Replacement = "https://fixupx.com$1";
    private const string OriginalText = "смотри https://x.com/user/status/1";

    private readonly ChatTestDbContextFactory _factory = new();
    private readonly TestClock _time = new(
        new DateTimeOffset(2026, 12, 14, 12, 34, 0, TimeSpan.Zero)
    );
    private readonly Mock<ITelegramBotConnection> _client = new(MockBehavior.Loose);
    private readonly Mock<ILinkRuleProvider> _provider = new();

    public void Dispose()
    {
        _factory.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task Reply_Отвечает_На_Исходное_Сообщение()
    {
        SetupRules(Rule(Replacement, LinkRuleAction.Reply));
        var handler = CreateHandler();

        await handler.HandleAsync(_client.Object, Message(OriginalText), Token);

        _client.Verify(
            client =>
                client.SendReplyTextAsync(
                    It.IsAny<InputPeer>(),
                    "https://fixupx.com/user/status/1",
                    MessageId,
                    It.IsAny<MessageEntity[]?>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
        _client.Verify(
            client =>
                client.DeleteMessagesAsync(
                    It.IsAny<InputPeer>(),
                    It.IsAny<IReadOnlyList<int>>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
        _client.Verify(
            client =>
                client.SendTextAsync(
                    It.IsAny<InputPeer>(),
                    It.IsAny<string>(),
                    It.IsAny<MessageEntity[]?>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task DeleteAndPost_Удаляет_Исходное_И_Публикует_Замену()
    {
        SetupRules(Rule(Replacement, LinkRuleAction.DeleteAndPost));
        var handler = CreateHandler();

        await handler.HandleAsync(_client.Object, Message(OriginalText), Token);

        _client.Verify(
            client =>
                client.DeleteMessagesAsync(
                    It.IsAny<InputPeer>(),
                    It.Is<IReadOnlyList<int>>(ids => ids.SequenceEqual(new[] { MessageId })),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
        _client.Verify(
            client =>
                client.SendTextAsync(
                    It.IsAny<InputPeer>(),
                    "https://fixupx.com/user/status/1",
                    It.IsAny<MessageEntity[]?>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
        _client.Verify(
            client =>
                client.SendReplyTextAsync(
                    It.IsAny<InputPeer>(),
                    It.IsAny<string>(),
                    It.IsAny<int>(),
                    It.IsAny<MessageEntity[]?>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task DeleteElseReply_При_Отказе_Удаления_Отвечает()
    {
        SetupRules(Rule(Replacement, LinkRuleAction.DeleteElseReply));
        _client
            .Setup(client =>
                client.DeleteMessagesAsync(
                    It.IsAny<InputPeer>(),
                    It.IsAny<IReadOnlyList<int>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new RpcException(400, "MESSAGE_DELETE_FORBIDDEN"));
        var handler = CreateHandler();

        await handler.HandleAsync(_client.Object, Message(OriginalText), Token);

        _client.Verify(
            client =>
                client.SendReplyTextAsync(
                    It.IsAny<InputPeer>(),
                    "https://fixupx.com/user/status/1",
                    MessageId,
                    It.IsAny<MessageEntity[]?>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
        _client.Verify(
            client =>
                client.SendTextAsync(
                    It.IsAny<InputPeer>(),
                    It.IsAny<string>(),
                    It.IsAny<MessageEntity[]?>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task Сообщение_С_Медиа_Не_Удаляется_И_Получает_Ответ()
    {
        SetupRules(Rule(Replacement, LinkRuleAction.DeleteAndPost));
        var handler = CreateHandler();

        await handler.HandleAsync(_client.Object, Message(OriginalText, WithPhoto()), Token);

        _client.Verify(
            client =>
                client.DeleteMessagesAsync(
                    It.IsAny<InputPeer>(),
                    It.IsAny<IReadOnlyList<int>>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
        _client.Verify(
            client =>
                client.SendReplyTextAsync(
                    It.IsAny<InputPeer>(),
                    It.IsAny<string>(),
                    MessageId,
                    It.IsAny<MessageEntity[]?>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task Повторная_Доставка_Того_Же_Сообщения_Не_Обрабатывается()
    {
        SetupRules(Rule(Replacement, LinkRuleAction.Reply));
        var handler = CreateHandler();
        var message = Message(OriginalText);

        await handler.HandleAsync(_client.Object, message, Token);
        await handler.HandleAsync(_client.Object, message, Token);

        _client.Verify(
            client =>
                client.SendReplyTextAsync(
                    It.IsAny<InputPeer>(),
                    It.IsAny<string>(),
                    It.IsAny<int>(),
                    It.IsAny<MessageEntity[]?>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task Выключенный_Общий_Рубильник_Ничего_Не_Публикует()
    {
        _provider
            .Setup(provider => provider.GetAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LinkRulesView(false, [Rule(Replacement, LinkRuleAction.Reply)]));
        var handler = CreateHandler();

        await handler.HandleAsync(_client.Object, Message(OriginalText), Token);

        VerifyNoSend();
    }

    [Fact]
    public async Task Правило_Другой_Платформы_Пропускается()
    {
        SetupRules(Rule(Replacement, LinkRuleAction.Reply, platforms: LinkRulePlatform.Discord));
        var handler = CreateHandler();

        await handler.HandleAsync(_client.Object, Message(OriginalText), Token);

        VerifyNoSend();
    }

    [Fact]
    public async Task Отсутствующая_Переменная_Пропускает_Правило()
    {
        SetupRules(Rule("https://fixupx.com/{firstName}", LinkRuleAction.Reply));
        _client
            .Setup(client => client.GetUserAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TelegramUserProfile(42, "Author", "author", false));
        var handler = CreateHandler();

        await handler.HandleAsync(_client.Object, Message(OriginalText), Token);

        VerifyNoSend();
    }

    [Theory]
    [InlineData(ChatId, true)]
    [InlineData(-1009999999999, false)]
    public async Task Whitelist_Ограничивает_Чаты(long chatId, bool expected)
    {
        SetupRules(
            Rule(
                Replacement,
                LinkRuleAction.Reply,
                scope: LinkRuleChatScope.Whitelist,
                chats: [new LinkRuleChatRef(LinkRulePlatform.Telegram, ChatId.ToString(), "MARS")]
            )
        );
        var handler = CreateHandler();

        await handler.HandleAsync(_client.Object, Message(OriginalText, chatId: chatId), Token);

        _client.Verify(
            client =>
                client.SendReplyTextAsync(
                    It.IsAny<InputPeer>(),
                    It.IsAny<string>(),
                    It.IsAny<int>(),
                    It.IsAny<MessageEntity[]?>(),
                    It.IsAny<CancellationToken>()
                ),
            expected ? Times.Once() : Times.Never()
        );
    }

    [Theory]
    [InlineData(ChatId, false)]
    [InlineData(-1009999999999, true)]
    public async Task Blacklist_Исключает_Чаты(long chatId, bool expected)
    {
        SetupRules(
            Rule(
                Replacement,
                LinkRuleAction.Reply,
                scope: LinkRuleChatScope.Blacklist,
                chats: [new LinkRuleChatRef(LinkRulePlatform.Telegram, ChatId.ToString(), "MARS")]
            )
        );
        var handler = CreateHandler();

        await handler.HandleAsync(_client.Object, Message(OriginalText, chatId: chatId), Token);

        _client.Verify(
            client =>
                client.SendReplyTextAsync(
                    It.IsAny<InputPeer>(),
                    It.IsAny<string>(),
                    It.IsAny<int>(),
                    It.IsAny<MessageEntity[]?>(),
                    It.IsAny<CancellationToken>()
                ),
            expected ? Times.Once() : Times.Never()
        );
    }

    [Fact]
    public async Task Автор_Бот_Пропускается_При_IgnoreBots()
    {
        SetupRules(Rule(Replacement, LinkRuleAction.Reply, ignoreBots: true));
        _client
            .Setup(client => client.GetUserAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TelegramUserProfile(42, "Bot", "bot", true));
        var handler = CreateHandler();

        await handler.HandleAsync(_client.Object, Message(OriginalText), Token);

        VerifyNoSend();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Сообщение_Без_Текста_Пропускается(string text)
    {
        SetupRules(Rule(Replacement, LinkRuleAction.Reply));
        var handler = CreateHandler();

        await handler.HandleAsync(_client.Object, Message(text), Token);

        VerifyNoSend();
        _provider.Verify(provider => provider.GetAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private TelegramLinkRuleReplacer CreateHandler() =>
        new(_provider.Object, _factory, _time, NullLogger<TelegramLinkRuleReplacer>.Instance);

    private void SetupRules(params LinkRuleDefinition[] rules) =>
        _provider
            .Setup(provider => provider.GetAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LinkRulesView(true, rules));

    private void VerifyNoSend()
    {
        _client.Verify(
            client =>
                client.SendReplyTextAsync(
                    It.IsAny<InputPeer>(),
                    It.IsAny<string>(),
                    It.IsAny<int>(),
                    It.IsAny<MessageEntity[]?>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
        _client.Verify(
            client =>
                client.SendTextAsync(
                    It.IsAny<InputPeer>(),
                    It.IsAny<string>(),
                    It.IsAny<MessageEntity[]?>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
        _client.Verify(
            client =>
                client.DeleteMessagesAsync(
                    It.IsAny<InputPeer>(),
                    It.IsAny<IReadOnlyList<int>>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    private static LinkRuleDefinition Rule(
        string replacement,
        LinkRuleAction action,
        bool ignoreBots = false,
        LinkRuleChatScope scope = LinkRuleChatScope.All,
        IReadOnlyList<LinkRuleChatRef>? chats = null,
        LinkRulePlatform platforms = LinkRulePlatform.Telegram
    ) =>
        new(
            Guid.NewGuid(),
            1,
            true,
            Pattern,
            replacement,
            action,
            platforms,
            scope,
            ignoreBots,
            chats ?? []
        );

    private static TelegramIncomingMessage Message(
        string text,
        Photo? photo = null,
        long chatId = ChatId
    ) =>
        new(
            chatId,
            new InputPeerChannel(123, 456),
            MessageId,
            text,
            IsChannelPost: true,
            MediaGroupId: null,
            Photo: photo,
            Document: null
        )
        {
            SenderUserId = 42,
        };

    private static Photo WithPhoto() =>
        new()
        {
            id = 1,
            sizes =
            [
                new PhotoSize
                {
                    type = "x",
                    w = 1,
                    h = 1,
                    size = 10,
                },
            ],
        };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private sealed class TestClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
