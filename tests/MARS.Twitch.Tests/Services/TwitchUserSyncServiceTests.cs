using MARS.Shared.Constants.Twitch;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Data;
using MARS.Twitch.Infrastructure.Services;
using MARS.Twitch.Infrastructure.Services.UserSync;
using MARS.Twitch.Infrastructure.Services.Validation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TwitchLib.Api.Interfaces;
using TwitchLib.Client.Enums;
using TwitchLib.Client.Events;
using TwitchLib.Client.Interfaces;
using TwitchLib.Client.Models;
using ApiUser = TwitchLib.Api.Helix.Models.Users.GetUsers.User;
using ChatMessage = TwitchLib.Client.Models.ChatMessage;

namespace MARS.Twitch.Tests.Services;

/// <summary>
/// Синхронизация пользователей по сообщениям в чате.
///
/// Сервис самый частый по числу вызовов: он срабатывает на каждое сообщение.
/// Проверяются три вещи, из-за которых он и написан: новый пользователь попадает в
/// базу, изменившиеся имя и права обновляются, а повторные сообщения того же
/// пользователя не дёргают базу чаще раза в пять минут.
/// </summary>
public class TwitchUserSyncServiceTests
{
    private readonly TwitchTestDbContextFactory _factory = new();
    private readonly TestableTwitchUserSyncService _service;

    /// <summary>
    /// Фабрика одна на тестовый класс: у каждого экземпляра своя база в памяти,
    /// и сервис с чужой фабрикой писал бы в базу, которой не видно в проверках.
    /// </summary>
    public TwitchUserSyncServiceTests() => _service = Create(_factory);

    [Fact]
    public async Task NewChatUserIsStored()
    {
        await ReceivedAsync(Message());

        var user = await UserAsync("123456789");
        Assert.NotNull(user);
        Assert.Equal("login", user!.UserLogin);
        Assert.Equal("Pyro", user.DisplayName);
        Assert.Equal("#FFFFFF", user.ChatColor);
    }

    [Fact]
    public async Task ModeratorFlagIsTakenFromMessage()
    {
        await ReceivedAsync(Message(userDetail: new UserDetail(UserDetails.Moderator)));

        var user = await UserAsync("123456789");
        Assert.True(user!.IsModerator);
    }

    /// <summary>
    /// Смена отображаемого имени и логина в Twitch попадает в базу: иначе в
    /// панели и в командах остался бы прежний ник пользователя.
    /// </summary>
    [Fact]
    public async Task RenamedUserIsUpdated()
    {
        await SeedAsync("123456789", "старый логин", "Старое имя");

        await ReceivedAsync(Message());

        var user = await UserAsync("123456789");
        Assert.Equal("login", user!.UserLogin);
        Assert.Equal("Pyro", user.DisplayName);
    }

    /// <summary>
    /// Повторное сообщение в течение пяти минут игнорируется: иначе каждый зритель
    /// генерировал бы запись в базу на каждой реплике. Отсчёт идёт от первого
    /// обработанного сообщения — о времени последней записи в базе сервис не знает
    /// и после перезапуска обязан обновить данные заново.
    /// </summary>
    [Fact]
    public async Task RepeatedMessageWithinCooldownIsIgnored()
    {
        await SeedAsync("123456789", "login", "Старое имя");
        await ReceivedAsync(Message(displayName: "Первое имя"));
        var firstUpdated = (await UserAsync("123456789"))!.LastUpdated;

        await ReceivedAsync(Message(displayName: "Второе имя"));
        var user = await UserAsync("123456789");

        Assert.Equal("Первое имя", user!.DisplayName);
        Assert.Equal(firstUpdated, user.LastUpdated);
    }

    /// <summary>
    /// Сообщение отклонённого валидатором пользователя в базу не попадает: в том
    /// числе и чёрного списка — иначе синхронизация воскресила бы его данные.
    /// </summary>
    [Fact]
    public async Task RejectedMessageIsNotStored()
    {
        var service = new TwitchUserSyncService(
            Mock.Of<ITwitchClient>(),
            _factory,
            UserInfo(),
            TwitchTokenServiceStub.WithoutToken(),
            NullLogger<TwitchUserSyncService>.Instance,
            new TestLifetime(),
            PassingValidationService.Rejecting("пользователь в чёрном списке")
        );

        await ReceivedAsync(service, Message());

        Assert.Null(await UserAsync("123456789"));
    }

    [Fact]
    public async Task StartAndStopAreSafe()
    {
        await _service.StartAsync(TestContext.Current.CancellationToken);
        await _service.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Владелец канала синхронизируется без сообщений чата: строка создаётся с
    /// данными API, включая цвет чата и аватар.
    /// </summary>
    [Fact]
    public async Task OwnerIsCreatedFromApiData()
    {
        await _service.ApplyOwnerAsync(
            TwitchConstants.ChannelId,
            TwitchConstants.Channel,
            "RX",
            "https://example.org/owner.png",
            "#FF0000",
            TestContext.Current.CancellationToken
        );

        var owner = await UserAsync(TwitchConstants.ChannelId);

        Assert.NotNull(owner);
        Assert.Equal(TwitchConstants.Channel, owner!.UserLogin);
        Assert.Equal("RX", owner.DisplayName);
        Assert.Equal("#FF0000", owner.ChatColor);
        Assert.Equal("https://example.org/owner.png", owner.ProfileImageUrl);
    }

    [Fact]
    public async Task OwnerIsUpdatedWhenApiDataChanges()
    {
        await _service.ApplyOwnerAsync(
            TwitchConstants.ChannelId,
            TwitchConstants.Channel,
            "Старое имя",
            "https://example.org/old.png",
            "#111111",
            TestContext.Current.CancellationToken
        );

        await _service.ApplyOwnerAsync(
            TwitchConstants.ChannelId,
            TwitchConstants.Channel,
            "Новое имя",
            "https://example.org/new.png",
            "#222222",
            TestContext.Current.CancellationToken
        );

        var owner = await UserAsync(TwitchConstants.ChannelId);

        Assert.NotNull(owner);
        Assert.Equal("Новое имя", owner!.DisplayName);
        Assert.Equal("#222222", owner.ChatColor);
        Assert.Equal("https://example.org/new.png", owner.ProfileImageUrl);
    }

    [Fact]
    public async Task SyncOwnerAsyncCreatesOwnerFromApiData()
    {
        var ct = TestContext.Current.CancellationToken;
        await using (var cleanup = await _factory.CreateDbContextAsync(ct))
        {
            await cleanup.Database.ExecuteSqlRawAsync(
                "TRUNCATE twitch.\"TwitchUsers\" CASCADE;",
                ct
            );
        }
        var info = OwnerInfo(displayName: "RX", color: "#FF0000");

        var service = Create(_factory, info.Object);

        await service.SyncOwnerAsync(ct);

        var owner = await UserAsync(TwitchConstants.ChannelId);
        Assert.NotNull(owner);
        Assert.Equal(TwitchConstants.Channel, owner!.UserLogin);
        Assert.Equal("RX", owner.DisplayName);
        Assert.Equal("#FF0000", owner.ChatColor);
        Assert.Equal("https://example.org/owner.png", owner.ProfileImageUrl);
    }

    [Fact]
    public async Task SyncOwnerAsyncSkipsWhenApiUserMissing()
    {
        var ct = TestContext.Current.CancellationToken;
        var before = await UserAsync(TwitchConstants.ChannelId);
        var info = new Mock<TwitchUserInfoService>(
            Mock.Of<ITwitchAPI>(),
            TwitchTokenServiceStub.WithoutToken(),
            NullLogger<TwitchUserInfoService>.Instance
        );
        info.Setup(service =>
                service.GetUserInfoAsync(TwitchConstants.ChannelId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync((ApiUser?)null);
        info.Setup(service =>
                service.GetUserChatColorAsync(
                    TwitchConstants.ChannelId,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((string?)null);

        var service = Create(_factory, info.Object);

        await service.SyncOwnerAsync(ct);

        var after = await UserAsync(TwitchConstants.ChannelId);
        Assert.NotNull(after);
        Assert.Equal(before?.UserLogin, after!.UserLogin);
        Assert.Equal(before?.DisplayName, after.DisplayName);
        Assert.Equal(before?.ChatColor, after.ChatColor);
        Assert.Equal(before?.ProfileImageUrl, after.ProfileImageUrl);
    }

    [Fact]
    public async Task PeriodicSyncRefreshesOwnerEveryInterval()
    {
        var ct = TestContext.Current.CancellationToken;
        var calls = 0;
        var info = new Mock<TwitchUserInfoService>(
            Mock.Of<ITwitchAPI>(),
            TwitchTokenServiceStub.WithoutToken(),
            NullLogger<TwitchUserInfoService>.Instance
        );
        info.Setup(service =>
                service.GetUserInfoAsync(TwitchConstants.ChannelId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(() =>
                ApiUser(displayName: Interlocked.Increment(ref calls) >= 2 ? "RX2" : "RX")
            );
        info.Setup(service =>
                service.GetUserChatColorAsync(
                    TwitchConstants.ChannelId,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync("#FF0000");
        var clock = new AdvanceableTimeProvider(
            new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
        );
        var service = Create(_factory, info.Object, clock);

        await service.StartAsync(ct);
        await clock.TimerCreated.WaitAsync(TimeSpan.FromSeconds(5), ct);
        clock.Advance(TimeSpan.FromHours(1));
        // Второй таймер создаётся только после того, как вторая синхронизация записала владельца.
        await clock.SecondTimerCreated.WaitAsync(TimeSpan.FromSeconds(5), ct);
        await service.StopAsync(ct);

        Assert.True(Volatile.Read(ref calls) >= 2);
        var owner = await UserAsync(TwitchConstants.ChannelId);
        Assert.NotNull(owner);
        Assert.Equal("RX2", owner!.DisplayName);
    }

    [Fact]
    public void DisposeReleasesSynchronizationSemaphore()
    {
        _service.DisposeResources(disposing: true);

        var semaphore = Semaphore(_service);

        Assert.Throws<ObjectDisposedException>(() =>
            semaphore.Wait(TestContext.Current.CancellationToken)
        );
    }

    [Fact]
    public void DisposeWithoutDisposingResourcesKeepsSemaphoreUsable()
    {
        _service.DisposeResources(disposing: false);

        var semaphore = Semaphore(_service);

        Assert.True(semaphore.Wait(0, TestContext.Current.CancellationToken));
        semaphore.Release();
    }

    private static TestableTwitchUserSyncService Create(
        TwitchTestDbContextFactory factory,
        TwitchUserInfoService? userInfoService = null,
        TimeProvider? timeProvider = null
    ) =>
        new(
            Mock.Of<ITwitchClient>(),
            factory,
            userInfoService ?? UserInfo(),
            TwitchTokenServiceStub.WithoutToken(),
            NullLogger<TwitchUserSyncService>.Instance,
            new TestLifetime(),
            PassingValidationService.Instance,
            timeProvider
        );

    private static Mock<TwitchUserInfoService> OwnerInfo(
        string displayName,
        string color,
        string profileImageUrl = "https://example.org/owner.png"
    )
    {
        var info = new Mock<TwitchUserInfoService>(
            Mock.Of<ITwitchAPI>(),
            TwitchTokenServiceStub.WithoutToken(),
            NullLogger<TwitchUserInfoService>.Instance
        );
        info.Setup(service =>
                service.GetUserInfoAsync(TwitchConstants.ChannelId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(ApiUser(displayName: displayName, profileImageUrl: profileImageUrl));
        info.Setup(service =>
                service.GetUserChatColorAsync(
                    TwitchConstants.ChannelId,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(color);
        return info;
    }

    private static ApiUser ApiUser(
        string displayName = "RX",
        string profileImageUrl = "https://example.org/owner.png"
    ) =>
        TwitchLibModels.Create<ApiUser>(
            ("Id", TwitchConstants.ChannelId),
            ("Login", TwitchConstants.Channel),
            ("DisplayName", displayName),
            ("ProfileImageUrl", profileImageUrl)
        );

    /// <summary>
    /// Обработчик сообщения приватный и подписан на клиент Twitch, поэтому
    /// вызывается напрямую — так же, как его зовёт IRC-клиент.
    /// </summary>
    private Task ReceivedAsync(OnMessageReceivedArgs args) => ReceivedAsync(_service, args);

    private static async Task ReceivedAsync(
        TwitchUserSyncService service,
        OnMessageReceivedArgs args
    )
    {
        var method = typeof(TwitchUserSyncService).GetMethod(
            "OnMessageReceived",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
        )!;

        await (Task)method.Invoke(service, [null, args])!;
    }

    /// <summary>
    /// Сведения о пользователях — конкретный класс без конструктора без
    /// параметров, поэтому подменяется не мок, а настоящий экземпляр: без токена
    /// он всё равно не ходит в Twitch.
    /// </summary>
    private static TwitchUserInfoService UserInfo() =>
        new(
            Mock.Of<ITwitchAPI>(),
            TwitchTokenServiceStub.WithoutToken(),
            NullLogger<TwitchUserInfoService>.Instance
        );

    private static OnMessageReceivedArgs Message(
        string userId = "123456789",
        string displayName = "Pyro",
        UserDetail? userDetail = null
    ) =>
        new(
            new ChatMessage(
                botUsername: "mars-bot",
                userId: userId,
                userName: "login",
                displayName: displayName,
                hexColor: "#FFFFFF",
                emoteSet: null!,
                message: "текст",
                userType: UserType.Viewer,
                channel: MARS.Shared.Constants.Twitch.TwitchConstants.Channel,
                id: "message-1",
                subscribedMonthCount: 0,
                roomId: "room",
                isMe: false,
                isBroadcaster: false,
                noisy: default,
                rawIrcMessage: string.Empty,
                emoteReplacedMessage: string.Empty,
                badges: [],
                cheerBadge: null!,
                bits: 0,
                bitsInDollars: 0,
                userDetail: userDetail ?? new UserDetail(UserDetails.None)
            )
        );

    private static SemaphoreSlim Semaphore(TwitchUserSyncService service) =>
        (SemaphoreSlim)
            typeof(TwitchUserSyncService)
                .GetField(
                    "_semaphore",
                    System.Reflection.BindingFlags.Instance
                        | System.Reflection.BindingFlags.NonPublic
                )!
                .GetValue(service)!;

    private sealed class TestableTwitchUserSyncService(
        ITwitchClient twitchClient,
        IDbContextFactory<TwitchDbContext> dbFactory,
        TwitchUserInfoService userInfoService,
        TokenService tokenService,
        ILogger<TwitchUserSyncService> logger,
        IHostApplicationLifetime lifetime,
        ITwitchEventValidationService validator,
        TimeProvider? timeProvider = null
    )
        : TwitchUserSyncService(
            twitchClient,
            dbFactory,
            userInfoService,
            tokenService,
            logger,
            lifetime,
            validator,
            timeProvider
        )
    {
        public void DisposeResources(bool disposing) => Dispose(disposing);
    }

    private sealed class AdvanceableTimeProvider(DateTimeOffset start) : TimeProvider
    {
        private readonly object _lock = new();
        private readonly List<ManualTimer> _timers = [];
        private readonly TaskCompletionSource _timerCreated = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        private readonly TaskCompletionSource _secondTimerCreated = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        private DateTimeOffset _now = start;
        private int _timerCount;

        public Task TimerCreated => _timerCreated.Task;

        public Task SecondTimerCreated => _secondTimerCreated.Task;

        public override DateTimeOffset GetUtcNow()
        {
            lock (_lock)
            {
                return _now;
            }
        }

        public override ITimer CreateTimer(
            TimerCallback callback,
            object? state,
            TimeSpan dueTime,
            TimeSpan period
        )
        {
            ManualTimer timer;
            lock (_lock)
            {
                timer = new ManualTimer(this, callback, state, _now + dueTime);
                _timers.Add(timer);
                _timerCount++;
                if (_timerCount == 1)
                {
                    _timerCreated.TrySetResult();
                }
                else if (_timerCount == 2)
                {
                    _secondTimerCreated.TrySetResult();
                }
            }

            return timer;
        }

        public void Advance(TimeSpan delta)
        {
            List<ManualTimer> due;
            lock (_lock)
            {
                _now += delta;
                due = _timers.Where(timer => timer.IsDue(_now)).ToList();
                foreach (var timer in due)
                {
                    _timers.Remove(timer);
                }
            }

            foreach (var timer in due)
            {
                timer.Fire();
            }
        }

        private void Remove(ManualTimer timer)
        {
            lock (_lock)
            {
                _timers.Remove(timer);
            }
        }

        private sealed class ManualTimer(
            AdvanceableTimeProvider owner,
            TimerCallback callback,
            object? state,
            DateTimeOffset dueAt
        ) : ITimer
        {
            private DateTimeOffset _dueAt = dueAt;
            private bool _disposed;

            public bool IsDue(DateTimeOffset now) => !_disposed && now >= _dueAt;

            public void Fire()
            {
                if (!_disposed)
                {
                    callback(state);
                }
            }

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                lock (owner._lock)
                {
                    _dueAt = owner._now + dueTime;
                }

                return true;
            }

            public void Dispose()
            {
                _disposed = true;
                owner.Remove(this);
            }

            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }

    private async Task<TwitchUserEntity?> UserAsync(string twitchId)
    {
        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );

        return await db.TwitchUsers.FirstOrDefaultAsync(
            user => user.TwitchId == twitchId,
            TestContext.Current.CancellationToken
        );
    }

    private async Task SeedAsync(string twitchId, string login, string displayName)
    {
        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        db.TwitchUsers.Add(
            new TwitchUserEntity
            {
                TwitchId = twitchId,
                UserLogin = login,
                DisplayName = displayName,
                LastUpdated = DateTime.Now,
            }
        );

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }
}
