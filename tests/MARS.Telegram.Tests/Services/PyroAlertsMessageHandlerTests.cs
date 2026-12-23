using MARS.Platform.Infrastructure.Grpc.Admin;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;
using MARS.Shared.Constants.Telegram;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Kernel.Observability;
using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Application.Services;
using MARS.Telegram.Infrastructure.MTProto.Messaging;
using MARS.Telegram.Infrastructure.MTProto.Models;
using MARS.Telegram.Infrastructure.MTProto.PyroAlerts;
using MARS.TestKit;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using TL;

namespace MARS.Telegram.Tests.Services;

/// <summary>
/// Приём медиа из донатного чата и лички участников.
/// </summary>
/// <remarks>
/// База настоящая (PostgreSQL из Testcontainers): от неё зависят и доступ в
/// личку, и пауза ленты, и отметка членства. Сеть заменена заглушкой
/// <see cref="ITelegramBotConnection"/>.
/// </remarks>
public sealed class PyroAlertsMessageHandlerTests : IDisposable
{
    private const long ConfiguredChatId = -1001234567890;
    private const long NativeChatId = 1234567890;
    private const long MemberId = 42;
    private const long StrangerId = 43;

    private readonly ChatTestDbContextFactory _factory = new();
    private readonly TestClock _time = new(DateTimeOffset.UnixEpoch);
    private readonly RecordingPublisher _publisher = new();
    private readonly RecordingUploader _uploader = new();
    private readonly Mock<ITelegramBotConnection> _client = new(MockBehavior.Loose);
    private readonly Mock<IBusinessActivityLogger> _activity = new();
    private readonly Mock<IAdminConstantOverrideApi> _admin = new();
    private readonly Mock<IConstantsOverrideApplier> _applier = new();
    private readonly FakeConstantsProvider _constants = new();
    private readonly PyroAlertsChatState _chatState;
    private readonly TelegramConfiguration _configuration = new()
    {
        PyroAlertsChatId = ConfiguredChatId,
    };

    public PyroAlertsMessageHandlerTests()
    {
        _applier
            .Setup(target =>
                target.Apply(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>())
            )
            .Callback(
                (string key, string value, string _) =>
                {
                    _constants.Set(key, value);
                }
            );
        _chatState = new PyroAlertsChatState(
            _constants,
            _activity.Object,
            _admin.Object,
            _applier.Object,
            NullLogger<PyroAlertsChatState>.Instance
        );

        _client
            .Setup(client => client.GetUserAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (long userId, CancellationToken _) =>
                    new TelegramUserProfile(userId, "Donor", "donor", false)
            );

        _client
            .Setup(client =>
                client.DownloadFileAsync(
                    It.IsAny<Photo>(),
                    It.IsAny<Stream>(),
                    It.IsAny<PhotoSize>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(Storage_FileType.jpeg);
    }

    [Fact]
    public async Task ChatMessageFromMemberIsPublishedAndAcknowledged()
    {
        var handler = CreateHandler();

        await handler.HandleAsync(_client.Object, ChatMessage(MemberId, "привет"), Token);

        var alert = Assert.Single(_publisher.Alerts);
        Assert.Equal(PyroAlertSource.Chat, alert.Source);
        Assert.Equal(MemberId, alert.SenderUserId);
        Assert.Equal("Donor", alert.Media.MetaInfo.DisplayName);
        Assert.Equal("Donor: привет", alert.Media.TextInfo.Text);
        Assert.Equal("memory/pyroalerts/1-10.jpg", alert.Media.FileInfo.FilePath);
        Assert.StartsWith("/pyroalerts/", _uploader.Uploads.Single().Name);

        _client.Verify(
            client =>
                client.SendReactionAsync(
                    It.IsAny<InputPeer>(),
                    It.IsAny<int>(),
                    "✅",
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );

        Assert.True(await IsChatMemberAsync(MemberId));
    }

    [Fact]
    public async Task DirectMessageFromStrangerIsRefused()
    {
        var handler = CreateHandler();

        await handler.HandleAsync(_client.Object, DirectMessage(StrangerId), Token);

        Assert.Empty(_publisher.Alerts);
        _client.Verify(
            client =>
                client.SendTextAsync(
                    It.IsAny<InputPeer>(),
                    It.Is<string>(text => text.Contains("донатного чата")),
                    null,
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task DirectMessageFromChatMemberIsPublished()
    {
        await SeedUserAsync(MemberId, "Donor", chatMember: true);
        var handler = CreateHandler();

        await handler.HandleAsync(_client.Object, DirectMessage(MemberId), Token);

        var alert = Assert.Single(_publisher.Alerts);
        Assert.Equal(PyroAlertSource.DirectMessage, alert.Source);
        _client.Verify(
            client =>
                client.SendReactionAsync(
                    It.IsAny<InputPeer>(),
                    It.IsAny<int>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task RateLimitStopsFourthAlert()
    {
        var handler = CreateHandler();

        for (var index = 0; index < 4; index++)
        {
            await handler.HandleAsync(
                _client.Object,
                ChatMessage(MemberId, $"alert-{index}"),
                Token
            );
        }

        Assert.Equal(3, _publisher.Alerts.Count);
    }

    [Fact]
    public async Task OversizedFileIsRejectedBeforeDownload()
    {
        _configuration.PyroAlertsMaxFileMb = 1;
        var handler = CreateHandler();
        var message = ChatMessage(MemberId, "big", fileSize: 2 * 1024 * 1024);

        await handler.HandleAsync(_client.Object, message, Token);

        Assert.Empty(_publisher.Alerts);
        _client.Verify(
            client =>
                client.DownloadFileAsync(
                    It.IsAny<Photo>(),
                    It.IsAny<Stream>(),
                    It.IsAny<PhotoSize>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task PausedFeedIgnoresMessages()
    {
        await _chatState.SetStoppedAsync(true, Token);
        var handler = CreateHandler();

        await handler.HandleAsync(_client.Object, ChatMessage(MemberId, "пауза"), Token);

        Assert.Empty(_publisher.Alerts);
        _admin.Verify(
            api =>
                api.SetOverrideAsync(
                    TelegramSettingsKeys.PyroAlertsChatIsStopped,
                    "true",
                    null,
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
        _activity.Verify(
            activity =>
                activity.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Category == "pyro-alerts"
                        && entry.Action == "feed-paused"
                        && entry.Outcome == BusinessActivityOutcome.Succeeded
                    )
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task StoppedConstantPausesFeed()
    {
        _constants.Set(TelegramSettingsKeys.PyroAlertsChatIsStopped, "true");
        var handler = CreateHandler();

        await handler.HandleAsync(_client.Object, ChatMessage(MemberId, "константа"), Token);

        Assert.Empty(_publisher.Alerts);
    }

    [Fact]
    public async Task BotSenderIsIgnored()
    {
        _client
            .Setup(client => client.GetUserAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TelegramUserProfile(MemberId, "Bot", null, IsBot: true));
        var handler = CreateHandler();

        await handler.HandleAsync(_client.Object, ChatMessage(MemberId, "бот"), Token);

        Assert.Empty(_publisher.Alerts);
    }

    public void Dispose()
    {
        _factory.Dispose();
        GC.SuppressFinalize(this);
    }

    private PyroAlertsMessageHandler CreateHandler() =>
        new(
            new MutableOptionsMonitor<TelegramConfiguration>(_configuration),
            new PyroAlertsMediaFactory(_uploader, NullLogger<PyroAlertsMediaFactory>.Instance),
            new PyroAlertsAccessService(_factory, _activity.Object),
            new PyroAlertsRateLimiter(
                new MutableOptionsMonitor<TelegramConfiguration>(_configuration),
                _time
            ),
            _chatState,
            _publisher,
            _activity.Object,
            NullLogger<PyroAlertsMessageHandler>.Instance
        );

    private static TelegramIncomingMessage ChatMessage(
        long senderId,
        string text,
        int fileSize = 4
    ) =>
        new(
            NativeChatId,
            new InputPeerChannel(NativeChatId, 0),
            10,
            text,
            IsChannelPost: true,
            MediaGroupId: null,
            Photo: Photo(fileSize),
            Document: null
        )
        {
            SenderUserId = senderId,
        };

    private static TelegramIncomingMessage DirectMessage(long userId, int fileSize = 4) =>
        new(
            userId,
            new InputPeerUser(userId, 0),
            11,
            "в личку",
            IsChannelPost: false,
            MediaGroupId: null,
            Photo: Photo(fileSize),
            Document: null
        )
        {
            SenderUserId = userId,
        };

    private static Photo Photo(int size) =>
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
                    size = size,
                },
            ],
        };

    private async Task SeedUserAsync(long userId, string name, bool chatMember)
    {
        await using var db = await _factory.CreateDbContextAsync(Token);
        db.TelegramUsers.Add(
            new MARS.Telegram.Domain.Entities.TelegramUser
            {
                UserId = userId,
                Name = name,
                PyroAlertsChatMember = chatMember,
            }
        );
        await db.SaveChangesAsync(Token);
    }

    private async Task<bool> IsChatMemberAsync(long userId)
    {
        await using var db = await _factory.CreateDbContextAsync(Token);
        return db.TelegramUsers.Any(user => user.UserId == userId && user.PyroAlertsChatMember);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private sealed class TestClock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan delta) => _now = _now.Add(delta);
    }

    private sealed class RecordingPublisher : IPyroAlertPublisher
    {
        public List<PyroAlertRequested> Alerts { get; } = [];

        public Task PublishAsync(
            PyroAlertRequested alert,
            CancellationToken cancellationToken = default
        )
        {
            Alerts.Add(alert);
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingUploader : IMemoryMediaUploader
    {
        public List<(string Name, byte[] Content)> Uploads { get; } = [];

        public Task<string?> UploadAsync(
            string fileName,
            byte[] content,
            CancellationToken cancellationToken = default
        )
        {
            Uploads.Add((fileName, content));
            return Task.FromResult<string?>("/memory" + fileName);
        }
    }
}
