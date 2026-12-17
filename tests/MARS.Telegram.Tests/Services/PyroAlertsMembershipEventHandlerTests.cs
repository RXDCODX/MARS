using MARS.Shared.Kernel.Observability;
using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Infrastructure.MTProto.PyroAlerts;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using TL;

namespace MARS.Telegram.Tests.Services;

/// <summary>
/// Событие состава донатного чата: вход выдаёт доступ к чату, выход и кик
/// снимают его. События чужих каналов игнорируются, а сбой записи не роняет
/// приём обновлений.
/// </summary>
public sealed class PyroAlertsMembershipEventHandlerTests : IDisposable
{
    private const long ConfiguredChatId = -1001234567890;
    private const long NativeChatId = 1234567890;

    private readonly ChatTestDbContextFactory _factory = new();
    private readonly Mock<IBusinessActivityLogger> _activities = new();

    [Fact]
    public async Task JoinedAndLeftParticipantsAreAppliedToChatMembership()
    {
        await SeedMemberAsync(2);
        await SeedMemberAsync(3);
        var handler = CreateHandler();

        await handler.HandleAsync(
            Event(1, new ChannelParticipant()),
            TestContext.Current.CancellationToken
        );
        await handler.HandleAsync(
            Event(2, new ChannelParticipantLeft()),
            TestContext.Current.CancellationToken
        );
        await handler.HandleAsync(Event(3, null), TestContext.Current.CancellationToken);

        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        var joined = await db.TelegramUsers.FindAsync([1L], TestContext.Current.CancellationToken);
        var left = await db.TelegramUsers.FindAsync([2L], TestContext.Current.CancellationToken);
        var kicked = await db.TelegramUsers.FindAsync([3L], TestContext.Current.CancellationToken);

        Assert.True(joined?.PyroAlertsChatMember);
        Assert.False(left?.PyroAlertsChatMember);
        Assert.False(kicked?.PyroAlertsChatMember);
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
        _activities.Verify(
            activity =>
                activity.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Action == "member-left" && entry.ActorId == "3"
                    )
                ),
            Times.Once
        );
        _activities.VerifyNoOtherCalls();
    }

    /// <summary>
    /// Кик — это не выход: участник остаётся в чате технически, но доступ
    /// снимается, поэтому флаг «left» обязан читаться.
    /// </summary>
    [Fact]
    public async Task BannedParticipantWithLeftFlagLosesChatAccess()
    {
        await SeedMemberAsync(7);
        var handler = CreateHandler();
        var banned = new ChannelParticipantBanned
        {
            flags = ChannelParticipantBanned.Flags.left,
            peer = new PeerUser { user_id = 7 },
        };

        await handler.HandleAsync(Event(7, banned), TestContext.Current.CancellationToken);

        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        var user = await db.TelegramUsers.FindAsync([7L], TestContext.Current.CancellationToken);

        Assert.False(user?.PyroAlertsChatMember);
    }

    [Fact]
    public async Task EventFromAnotherChatIsIgnored()
    {
        var handler = CreateHandler();
        var update = Event(1, new ChannelParticipant());
        update.channel_id = NativeChatId + 1;

        await handler.HandleAsync(update, TestContext.Current.CancellationToken);

        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        Assert.Null(await db.TelegramUsers.FindAsync([1L], TestContext.Current.CancellationToken));
        _activities.VerifyNoOtherCalls();
    }

    public void Dispose()
    {
        _factory.Dispose();
        GC.SuppressFinalize(this);
    }

    private async Task SeedMemberAsync(long userId)
    {
        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        db.TelegramUsers.Add(
            new Domain.Entities.TelegramUser
            {
                UserId = userId,
                Name = $"member-{userId}",
                PyroAlertsChatMember = true,
            }
        );
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private PyroAlertsMembershipEventHandler CreateHandler() =>
        new(
            Options.Create(new TelegramConfiguration { PyroAlertsChatId = ConfiguredChatId }),
            new PyroAlertsAccessService(_factory, _activities.Object),
            NullLogger<PyroAlertsMembershipEventHandler>.Instance
        );

    private static UpdateChannelParticipant Event(
        long userId,
        ChannelParticipantBase? participant
    ) =>
        new()
        {
            channel_id = NativeChatId,
            user_id = userId,
            new_participant = participant,
        };
}
