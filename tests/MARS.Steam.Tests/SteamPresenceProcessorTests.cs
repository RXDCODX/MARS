using MARS.Shared.Kernel.Observability;
using MARS.Steam.Application.Models;
using MARS.Steam.Application.Ports;
using MARS.Steam.Application.Services;
using MARS.Steam.Domain.Entities;
using MARS.Steam.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.Steam.Tests;

/// <summary>
/// Правила уведомления: фильтр приложения, дедупликация, маршрут, антифлуд и
/// закрытие лобби.
/// </summary>
/// <remarks>
/// Все внешние зависимости — заглушки, поэтому проверяется именно поведение
/// сервиса, а не Steam, gRPC или база.
/// </remarks>
public sealed class SteamPresenceProcessorTests
{
    private const string SteamId = "76561197960287930";

    [Fact]
    public async Task IgnoresLobbyOfAnUntrackedApp()
    {
        var fixture = new Fixture(appIds: [730]);

        await fixture.ProcessAsync(new SteamPresence(SteamId, 570, "1"));

        Assert.Empty(fixture.Sender.Messages);
        Assert.Null(fixture.Target.LastLobbyId);
    }

    [Fact]
    public async Task DoesNotRepeatTheSameLobby()
    {
        var fixture = new Fixture(appIds: [730]);
        fixture.Target.LastAppId = 730;
        fixture.Target.LastLobbyId = "55";
        fixture.Target.LastDestination = "twitch:streamer";

        await fixture.ProcessAsync(new SteamPresence(SteamId, 730, "55"));

        Assert.Empty(fixture.Sender.Messages);
    }

    [Fact]
    public async Task SendsToDiscordWhenTargetIsInVoiceChannel()
    {
        var fixture = new Fixture(appIds: [730]);
        fixture.Sender.InVoice = true;

        await fixture.ProcessAsync(new SteamPresence(SteamId, 730, "55"));

        var message = Assert.Single(fixture.Sender.Messages);

        Assert.Equal("discord:channel-1", message.Destination);
        Assert.Contains("steam://joinlobby/730/55/", message.Text, StringComparison.Ordinal);
        Assert.Equal("discord:channel-1", fixture.Target.LastDestination);
        Assert.Equal("55", fixture.Target.LastLobbyId);
        Assert.Equal(730, fixture.Target.LastAppId);
    }

    [Fact]
    public async Task SendsToTwitchWhenTargetIsNotInVoiceChannel()
    {
        var fixture = new Fixture(appIds: [730]);
        fixture.Sender.InVoice = false;

        await fixture.ProcessAsync(new SteamPresence(SteamId, 730, "55"));

        var message = Assert.Single(fixture.Sender.Messages);

        Assert.Equal("twitch:streamer", message.Destination);
    }

    [Fact]
    public async Task SendsNothingWhenVoiceCheckIsUnavailable()
    {
        var fixture = new Fixture(appIds: [730]);
        fixture.Sender.InVoice = null;

        await fixture.ProcessAsync(new SteamPresence(SteamId, 730, "55"));

        Assert.Empty(fixture.Sender.Messages);
        Assert.Null(fixture.Target.LastLobbyId);
        Assert.Contains(
            fixture.Activity.Entries,
            entry =>
                entry.Action == "voice-check-failed"
                && entry.Outcome == BusinessActivityOutcome.Failed
        );
    }

    [Fact]
    public async Task SendsClosedMessageToThePreviousChannel()
    {
        var fixture = new Fixture(appIds: [730], requireVoice: false);
        fixture.Target.LastAppId = 730;
        fixture.Target.LastLobbyId = "55";
        fixture.Target.LastDestination = "discord:channel-1";

        await fixture.ProcessAsync(new SteamPresence(SteamId, 0, null));

        var message = Assert.Single(fixture.Sender.Messages);

        Assert.Equal("discord:channel-1", message.Destination);
        Assert.Contains("закрыто", message.Text, StringComparison.Ordinal);
        Assert.Null(fixture.Target.LastLobbyId);
        Assert.Null(fixture.Target.LastDestination);
        Assert.Null(fixture.Target.LastAppId);
    }

    [Fact]
    public async Task TreatsAnotherLobbyAsANewLobbyNotAClosure()
    {
        var fixture = new Fixture(appIds: [730], requireVoice: false);
        fixture.Target.LastAppId = 730;
        fixture.Target.LastLobbyId = "55";
        fixture.Target.LastDestination = "twitch:streamer";

        await fixture.ProcessAsync(new SteamPresence(SteamId, 730, "56"));

        var message = Assert.Single(fixture.Sender.Messages);

        Assert.DoesNotContain("закрыто", message.Text, StringComparison.Ordinal);
        Assert.Equal("56", fixture.Target.LastLobbyId);
    }

    [Fact]
    public async Task UnknownPresenceIsNotTreatedAsClosedLobby()
    {
        var fixture = new Fixture(appIds: [730], requireVoice: false);
        fixture.Target.LastLobbyId = "55";
        fixture.Target.LastDestination = "twitch:streamer";

        await fixture.ProcessAsync();

        Assert.Empty(fixture.Sender.Messages);
        Assert.Equal("55", fixture.Target.LastLobbyId);
    }

    [Fact]
    public async Task SuppressesSecondMessageInsideAntiFloodWindow()
    {
        var fixture = new Fixture(appIds: [730], requireVoice: false);
        var second = new SteamTarget
        {
            Id = 2,
            StreamerId = 1,
            SteamId64 = "76561197960287931",
            AppIds = [730],
            Streamer = fixture.Target.Streamer,
        };
        fixture.Targets.Items.Add(second);

        await fixture.ProcessAsync(
            new SteamPresence(SteamId, 730, "55"),
            new SteamPresence("76561197960287931", 730, "56")
        );

        Assert.Single(fixture.Sender.Messages);
    }

    [Fact]
    public async Task SkipsNonJoinableLobbyWhenTargetOptedOut()
    {
        var fixture = new Fixture(appIds: [730], requireVoice: false);
        fixture.Target.SendNonJoinableLobbies = false;
        fixture.Lobby.Details = new SteamLobbyDetails(2, 8, null, false);

        await fixture.ProcessAsync(new SteamPresence(SteamId, 730, "55"));

        Assert.Empty(fixture.Sender.Messages);
    }

    [Fact]
    public async Task DoesNotAskSteamAgainForTheSameSkippedLobby()
    {
        var fixture = new Fixture(appIds: [730], requireVoice: false);
        fixture.Target.SendNonJoinableLobbies = false;
        fixture.Lobby.Details = new SteamLobbyDetails(2, 8, null, false);

        await fixture.ProcessAsync(new SteamPresence(SteamId, 730, "55"));
        await fixture.ProcessAsync(new SteamPresence(SteamId, 730, "55"));

        Assert.Equal(1, fixture.Lobby.Calls);

        // Смена lobby_id — новое лобби, о нём Steam спрашивается заново.
        await fixture.ProcessAsync(new SteamPresence(SteamId, 730, "56"));

        Assert.Equal(2, fixture.Lobby.Calls);
    }

    [Fact]
    public async Task ClosedLobbyIgnoresCustomOpenTemplate()
    {
        var fixture = new Fixture(appIds: [730], requireVoice: false);
        fixture.Target.MessageTemplate = "{game}: лобби открыто — {link}";
        fixture.Target.LastAppId = 730;
        fixture.Target.LastLobbyId = "55";
        fixture.Target.LastDestination = "twitch:streamer";

        await fixture.ProcessAsync(new SteamPresence(SteamId, 0, null));

        var message = Assert.Single(fixture.Sender.Messages);

        Assert.Contains("закрыто", message.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("лобби открыто", message.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("steam://", message.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task VoiceCheckFailureIsLoggedOncePerOutage()
    {
        var fixture = new Fixture(appIds: [730]);
        fixture.Sender.InVoice = null;

        await fixture.ProcessAsync(new SteamPresence(SteamId, 730, "55"));
        await fixture.ProcessAsync(new SteamPresence(SteamId, 730, "55"));

        Assert.Equal(
            1,
            fixture.Activity.Entries.Count(entry => entry.Action == "voice-check-failed")
        );
        Assert.Single(
            fixture.Logger.Messages,
            message => message.Contains("недоступна", StringComparison.Ordinal)
        );
    }

    private sealed class Fixture
    {
        public Fixture(int[] appIds, bool requireVoice = true)
        {
            var streamer = new SteamStreamer
            {
                Id = 1,
                TwitchLogin = "streamer",
                DiscordGuildId = requireVoice ? "guild-1" : null,
                DiscordChannelId = requireVoice ? "channel-1" : null,
                IsEnabled = true,
            };

            Target = new SteamTarget
            {
                Id = 1,
                StreamerId = 1,
                SteamId64 = SteamId,
                DiscordUserId = requireVoice ? "user-1" : null,
                AppIds = appIds,
                IsEnabled = true,
                Streamer = streamer,
            };

            Targets.Items.Add(Target);

            Processor = new SteamPresenceProcessor(
                Targets,
                Sender,
                AppNames,
                Lobby,
                new InMemoryOutboundRateLimiter(),
                Notifier,
                new SteamTargetStateFactory(Session),
                Activity,
                Time,
                Logger
            );
        }

        public RecordingLogger<SteamPresenceProcessor> Logger { get; } = new();

        public FakeSteamSession Session { get; } = CreateSession();

        private static FakeSteamSession CreateSession()
        {
            var session = new FakeSteamSession();
            session.AddFriend(SteamId);
            session.AddFriend("76561197960287931");

            return session;
        }

        public SteamTarget Target { get; }

        public FakeTargetRepository Targets { get; } = new();

        public FakeMessageSender Sender { get; } = new();

        public FakeAppNames AppNames { get; } = new();

        public FakeLobbyDetails Lobby { get; } = new();

        public FakeNotifier Notifier { get; } = new();

        public RecordingActivityLogger Activity { get; } = new();

        public StubTimeProvider Time { get; } = new();

        public SteamPresenceProcessor Processor { get; }

        public Task ProcessAsync(params SteamPresence[] presences) =>
            Processor.ProcessAsync(Targets.Items.ToList(), presences, CancellationToken.None);
    }

    private sealed record SentMessage(string Destination, string Text);

    private sealed class FakeMessageSender : ISteamMessageSender
    {
        public List<SentMessage> Messages { get; } = [];

        public bool? InVoice { get; set; }

        public Task<bool?> IsUserInVoiceAsync(
            string guildId,
            string discordUserId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(InVoice);

        public Task SendDiscordAsync(
            string channelId,
            string message,
            CancellationToken cancellationToken = default
        )
        {
            Messages.Add(new SentMessage($"discord:{channelId}", message));

            return Task.CompletedTask;
        }

        public Task SendTwitchAsync(
            string twitchLogin,
            string message,
            CancellationToken cancellationToken = default
        )
        {
            Messages.Add(new SentMessage($"twitch:{twitchLogin}", message));

            return Task.CompletedTask;
        }
    }

    private sealed class FakeTargetRepository : ISteamTargetRepository
    {
        public List<SteamTarget> Items { get; } = [];

        public Task<IReadOnlyList<SteamTarget>> ListEnabledAsync(
            CancellationToken cancellationToken = default
        ) => Task.FromResult<IReadOnlyList<SteamTarget>>(Items);

        public Task<SteamTarget?> GetAsync(
            long id,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(Items.FirstOrDefault(item => item.Id == id));

        public Task<SteamTarget> AddAsync(
            SteamTarget target,
            CancellationToken cancellationToken = default
        )
        {
            Items.Add(target);

            return Task.FromResult(target);
        }

        public Task<bool> UpdateAsync(
            SteamTarget target,
            CancellationToken cancellationToken = default
        )
        {
            var index = Items.FindIndex(item => item.Id == target.Id);

            if (index < 0)
            {
                return Task.FromResult(false);
            }

            Items[index] = target;

            return Task.FromResult(true);
        }

        public Task<bool> DeleteAsync(long id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.RemoveAll(item => item.Id == id) > 0);
    }

    private sealed class FakeAppNames : ISteamAppNameResolver
    {
        public Task<string?> ResolveAsync(
            int appId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<string?>(appId == 730 ? "Counter-Strike 2" : null);
    }

    private sealed class FakeLobbyDetails : ISteamLobbyDetailsProvider
    {
        public SteamLobbyDetails? Details { get; set; } = new(3, 10, null, true);

        /// <summary>Сколько раз сервис спрашивал Steam о лобби.</summary>
        public int Calls { get; private set; }

        public Task<SteamLobbyDetails?> GetAsync(
            int appId,
            string lobbyId,
            CancellationToken cancellationToken = default
        )
        {
            Calls++;

            return Task.FromResult(Details);
        }
    }

    private sealed class FakeNotifier : ISteamStateNotifier
    {
        public List<SteamTargetStateDto> States { get; } = [];

        public Task TargetStateChangedAsync(
            SteamTargetStateDto state,
            CancellationToken cancellationToken = default
        )
        {
            States.Add(state);

            return Task.CompletedTask;
        }

        public Task AccountStatusChangedAsync(
            SteamAccountDto account,
            CancellationToken cancellationToken = default
        ) => Task.CompletedTask;
    }

    private sealed class RecordingActivityLogger : IBusinessActivityLogger
    {
        private readonly object _lock = new();
        private readonly List<BusinessActivity> _entries = [];

        public IReadOnlyList<BusinessActivity> Entries
        {
            get
            {
                lock (_lock)
                {
                    return [.. _entries];
                }
            }
        }

        public void Log(BusinessActivity activity)
        {
            lock (_lock)
            {
                _entries.Add(activity);
            }
        }

        public void Log(BusinessActivity activity, Exception exception) => Log(activity);
    }

    private sealed class StubTimeProvider : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;
    }
}
