using MARS.Shared.Kernel.Observability;
using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Domain.Entities;
using MARS.Telegram.Infrastructure.MTProto.BotService;
using MARS.Telegram.Infrastructure.MTProto.Messaging;
using MARS.Telegram.Infrastructure.MTProto.Models;
using MARS.Telegram.Infrastructure.MTProto.PyroAlerts;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using TL;

namespace MARS.Telegram.Tests.Services;

/// <summary>
/// Периодическая сверка состава донатного чата: вход добавляет доступ, выход и
/// кик снимают только доступ из чата, ручная выдача остаётся.
/// </summary>
public sealed class PyroAlertsMembershipSyncServiceTests : IDisposable
{
    private const long ConfiguredChatId = -1001234567890;
    private const long NativeChatId = 1234567890;

    private readonly ChatTestDbContextFactory _factory = new();
    private readonly Mock<ITelegramBotSession> _session = new();
    private readonly Mock<ITelegramBotConnection> _connection = new();
    private readonly Mock<IBusinessActivityLogger> _activities = new();

    public PyroAlertsMembershipSyncServiceTests()
    {
        _session
            .Setup(bot => bot.GetAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(_connection.Object);
        _connection
            .Setup(client =>
                client.ResolveChannelAsync(NativeChatId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(new InputPeerChannel(NativeChatId, 0));
    }

    [Fact]
    public async Task SyncAddsMembersAndRevokesMissingButKeepsManualAccess()
    {
        await SeedAsync(
            new TelegramUser
            {
                UserId = 2,
                Name = "leaver",
                PyroAlertsChatMember = true,
            },
            new TelegramUser
            {
                UserId = 3,
                Name = "manual",
                PyroAlertsAccess = true,
                PyroAlertsChatMember = true,
            }
        );

        _connection
            .Setup(client =>
                client.GetChannelParticipantsAsync(
                    It.IsAny<InputPeerChannel>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync([new TelegramUserProfile(1, "newcomer", "newcomer", false)]);

        await CreateService().SyncAsync(Token);

        await using var db = await _factory.CreateDbContextAsync(Token);
        var newcomer = await db.TelegramUsers.FindAsync([1L], Token);
        var leaver = await db.TelegramUsers.FindAsync([2L], Token);
        var manual = await db.TelegramUsers.FindAsync([3L], Token);

        Assert.True(newcomer?.PyroAlertsChatMember);
        Assert.Equal("newcomer", newcomer?.Name);
        Assert.False(leaver?.PyroAlertsChatMember);
        Assert.False(manual?.PyroAlertsChatMember);
        Assert.True(manual?.PyroAlertsAccess);

        _activities.Verify(
            activity =>
                activity.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Action == "member-joined" && entry.ActorId == "1"
                    )
                ),
            Times.Once
        );
        _activities.Verify(
            activity =>
                activity.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Action == "member-left" && entry.ActorId == "2"
                    )
                ),
            Times.Once
        );
    }

    /// <summary>
    /// Без настроенного чата сверка выключена: фоновый цикл завершается сразу,
    /// не трогая сессию бота.
    /// </summary>
    [Fact]
    public async Task ExecuteIsInertWithoutConfiguredChat()
    {
        var service = new PyroAlertsMembershipSyncService(
            _session.Object,
            Options.Create(new TelegramConfiguration()),
            new PyroAlertsAccessService(_factory, _activities.Object),
            TimeProvider.System,
            NullLogger<PyroAlertsMembershipSyncService>.Instance
        );

        await service.StartAsync(Token);
        await service.StopAsync(Token);

        _session.Verify(bot => bot.GetAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task StoredNameIsReturnedAndUnknownUserYieldsNull()
    {
        await SeedAsync(new TelegramUser { UserId = 5, Name = "зритель" });
        var access = new PyroAlertsAccessService(_factory, _activities.Object);

        Assert.Equal("зритель", await access.GetNameAsync(5, Token));
        Assert.Null(await access.GetNameAsync(5 + 1, Token));
    }

    public void Dispose()
    {
        _factory.Dispose();
        GC.SuppressFinalize(this);
    }

    private PyroAlertsMembershipSyncService CreateService() =>
        new(
            _session.Object,
            Options.Create(new TelegramConfiguration { PyroAlertsChatId = ConfiguredChatId }),
            new PyroAlertsAccessService(_factory, _activities.Object),
            TimeProvider.System,
            NullLogger<PyroAlertsMembershipSyncService>.Instance
        );

    private async Task SeedAsync(params TelegramUser[] users)
    {
        await using var db = await _factory.CreateDbContextAsync(Token);
        db.TelegramUsers.AddRange(users);
        await db.SaveChangesAsync(Token);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;
}
