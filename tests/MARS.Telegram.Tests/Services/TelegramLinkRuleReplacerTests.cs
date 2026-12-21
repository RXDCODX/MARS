using MARS.Shared.Constants.Telegram;
using MARS.Shared.Kernel.Text;
using MARS.Telegram.Application.LinkRules;
using MARS.Telegram.Application.Services;
using MARS.Telegram.Domain.Entities;
using MARS.Telegram.Infrastructure.MTProto.Messaging;
using MARS.Telegram.Infrastructure.MTProto.Models;
using MARS.Telegram.Infrastructure.MTProto.Services;
using MARS.Telegram.Infrastructure.Postgres.Services;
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
    /// <summary>Native id канала: в таком виде чат приходит из MTProto.</summary>
    private const long NativeChannelId = 1234567890;

    /// <summary>Форма Bot API: её отдаёт панели <c>/api/TelegramLinkRules/chats</c>.</summary>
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
    [InlineData(NativeChannelId, true)]
    [InlineData(9999999999L, false)]
    public async Task Whitelist_Ограничивает_Чаты(long nativeChatId, bool expected)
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

        await handler.HandleAsync(
            _client.Object,
            Message(OriginalText, nativeChatId: nativeChatId),
            Token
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
            expected ? Times.Once() : Times.Never()
        );
    }

    [Theory]
    [InlineData(NativeChannelId, false)]
    [InlineData(9999999999L, true)]
    public async Task Blacklist_Исключает_Чаты(long nativeChatId, bool expected)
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

        await handler.HandleAsync(
            _client.Object,
            Message(OriginalText, nativeChatId: nativeChatId),
            Token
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
            expected ? Times.Once() : Times.Never()
        );
    }

    /// <summary>
    /// Путь целиком: значение из <c>/api/TelegramLinkRules/chats</c> попадает в
    /// правило, а сообщение приходит с native id канала. Обе формы обязаны
    /// сойтись, иначе Whitelist молчит в канале, а Blacklist его не исключает.
    /// </summary>
    [Fact]
    public async Task ChatFromCatalogMatchesMessageWithNativePeer()
    {
        await SeedPeerAsync(ChatId, "MARS");
        var listed = Assert.Single(await new TelegramChatCatalog(_factory).GetChatsAsync(Token));

        SetupRules(
            Rule(
                Replacement,
                LinkRuleAction.Reply,
                scope: LinkRuleChatScope.Whitelist,
                chats: [new LinkRuleChatRef(LinkRulePlatform.Telegram, listed.Id, listed.Title)]
            )
        );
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
    }

    [Fact]
    public async Task Переменные_Чата_Заполняются_В_Форме_Bot_Api()
    {
        await SeedPeerAsync(ChatId, "MARS");
        SetupRules(
            Rule("https://fixupx.com$1?chat={chatId}&title={chatTitle}", LinkRuleAction.Reply)
        );
        var handler = CreateHandler();

        await handler.HandleAsync(_client.Object, Message(OriginalText), Token);

        _client.Verify(
            client =>
                client.SendReplyTextAsync(
                    It.IsAny<InputPeer>(),
                    "https://fixupx.com/user/status/1?chat=-1001234567890&title=MARS",
                    MessageId,
                    It.IsAny<MessageEntity[]?>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task Собственное_Сообщение_Бота_Не_Обрабатывается()
    {
        SetupRules(Rule(Replacement, LinkRuleAction.Reply));
        var handler = CreateHandler();
        var message = Message(OriginalText) with { IsOutgoing = true };

        await handler.HandleAsync(_client.Object, message, Token);

        VerifyNoSend();
        _provider.Verify(provider => provider.GetAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteAndPost_При_Отказе_Удаления_Ничего_Не_Публикует()
    {
        SetupRules(Rule(Replacement, LinkRuleAction.DeleteAndPost));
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

        // Удаление пытались — не вышло; публикации быть не должно.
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
    public async Task Выключенная_Фича_Не_Съедает_Дедуп()
    {
        _provider
            .Setup(provider => provider.GetAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LinkRulesView(false, []));
        var handler = CreateHandler();
        var message = Message(OriginalText);

        await handler.HandleAsync(_client.Object, message, Token);
        SetupRules(Rule(Replacement, LinkRuleAction.Reply));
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

    /// <summary>
    /// В личке и обычной (legacy) группе адреса <c>t.me/c</c> не существует:
    /// правило с {messageLink} пропускается целиком, как в Discord без гильдии.
    /// </summary>
    [Fact]
    public async Task Правило_С_MessageLink_В_Личке_Пропускается()
    {
        SetupRules(Rule("https://fixupx.com$1?m={messageLink}", LinkRuleAction.Reply));
        var handler = CreateHandler();

        await handler.HandleAsync(
            _client.Object,
            Message(
                OriginalText,
                nativeChatId: 42,
                isChannelPost: false,
                peer: new InputPeerUser(42, 1)
            ),
            Token
        );

        VerifyNoSend();
    }

    [Fact]
    public async Task Правило_С_MessageLink_В_Обычной_Группе_Пропускается()
    {
        SetupRules(Rule("https://fixupx.com$1?m={messageLink}", LinkRuleAction.Reply));
        var handler = CreateHandler();

        await handler.HandleAsync(
            _client.Object,
            Message(
                OriginalText,
                nativeChatId: 123,
                isChannelPost: false,
                peer: new InputPeerChat(123)
            ),
            Token
        );

        VerifyNoSend();
    }

    /// <summary>
    /// Супергруппа приходит обычным сообщением с <c>InputPeerChannel</c>, поэтому
    /// ссылка t.me/c для неё строится и без <c>IsChannelPost</c>.
    /// </summary>
    [Fact]
    public async Task MessageLink_Супергруппы_Строится_Без_Признака_Поста()
    {
        SetupRules(Rule("https://fixupx.com$1?m={messageLink}", LinkRuleAction.Reply));
        var handler = CreateHandler();

        await handler.HandleAsync(
            _client.Object,
            Message(OriginalText, isChannelPost: false),
            Token
        );

        _client.Verify(
            client =>
                client.SendReplyTextAsync(
                    It.IsAny<InputPeer>(),
                    "https://fixupx.com/user/status/1?m=https://t.me/c/1234567890/10",
                    MessageId,
                    It.IsAny<MessageEntity[]?>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public void VariablesMatchCatalog()
    {
        var variables = TelegramLinkRuleReplacer.BuildVariables(
            Message(OriginalText),
            new TelegramUserProfile(42, "Иван Петров", "mars_user", false),
            "MARS",
            _time
        );

        Assert.True(
            LinkRuleVariables
                .All.Select(variable => variable.Name)
                .ToHashSet(StringComparer.Ordinal)
                .SetEquals(variables.Keys)
        );
        Assert.Equal(
            "https://t.me/c/1234567890/10",
            variables[LinkRuleVariablesConstants.MessageLink]
        );
        Assert.Equal("channel", variables[LinkRuleVariablesConstants.ChatType]);
    }

    [Fact]
    public void ReplyTextPutsLinksOnSeparateLinesWithoutDuplicates()
    {
        var text = TelegramLinkRuleReplacer.BuildReplyText([
            new LinkRuleMatch(
                Guid.Empty,
                0,
                LinkRuleAction.Reply,
                ["https://fixupx.com/a", "https://fixupx.com/a"]
            ),
            new LinkRuleMatch(
                Guid.NewGuid(),
                1,
                LinkRuleAction.Reply,
                ["https://fixupx.com/a", "https://fixupx.com/b"]
            ),
        ]);

        Assert.Equal("https://fixupx.com/a\nhttps://fixupx.com/b", text);
    }

    [Fact]
    public void ReplyTextIsTrimmedByWholeLines()
    {
        var links = Enumerable
            .Range(0, 300)
            .Select(index => $"https://fixupx.com/user/status/{index}")
            .ToArray();

        var text = TelegramLinkRuleReplacer.BuildReplyText([
            new LinkRuleMatch(Guid.Empty, 0, LinkRuleAction.Reply, links),
        ]);

        Assert.True(text.Length <= 4096, $"Длина {text.Length} больше лимита Telegram");
        var lines = text.Split('\n');
        Assert.NotEmpty(lines);
        // Обрезка идёт по строкам: каждая строка — целый URL из входа.
        Assert.All(lines, line => Assert.Contains(line, links));
        Assert.DoesNotContain(links[^1], lines);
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

    private async Task SeedPeerAsync(long botApiChatId, string title)
    {
        await using var db = await _factory.CreateDbContextAsync(Token);
        db.TelegramPeers.Add(
            new TelegramPeer
            {
                Id = botApiChatId,
                PeerKind = (int)TelegramPeerKind.Channel,
                AccessHash = 1,
                Title = title,
                UpdatedAt = DateTimeOffset.UnixEpoch,
            }
        );
        await db.SaveChangesAsync(Token);
    }

    private static TelegramIncomingMessage Message(
        string text,
        Photo? photo = null,
        long nativeChatId = NativeChannelId,
        bool isChannelPost = true,
        InputPeer? peer = null
    ) =>
        new(
            nativeChatId,
            peer ?? new InputPeerChannel(nativeChatId, 456),
            MessageId,
            text,
            IsChannelPost: isChannelPost,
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
