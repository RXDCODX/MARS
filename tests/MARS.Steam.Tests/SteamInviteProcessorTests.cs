using MARS.Shared.Kernel.Observability;
using MARS.Steam.Application.Models;
using MARS.Steam.Application.Ports;
using MARS.Steam.Application.Services;
using MARS.Steam.Domain.Entities;
using MARS.Steam.Tests.Fakes;

namespace MARS.Steam.Tests;

/// <summary>
/// Пересылка приглашений в лобби из ЛС Steam: настройка, фильтр цели,
/// контекст сообщения, оба канала, антифлуд и устойчивость к ошибкам.
/// </summary>
public sealed class SteamInviteProcessorTests
{
    private const string SteamId = "76561197960287930";
    private const string OtherSteamId = "76561197960287931";

    [Fact]
    public async Task DisabledSettingSkipsEverything()
    {
        var fixture = new Fixture();
        fixture.Settings.Settings.ForwardLobbyInvites = false;
        fixture.AddTarget();

        await fixture.ProcessAsync(new SteamIncomingInvite(SteamId, 730, "55", null));

        Assert.Empty(fixture.Sender.Messages);
        Assert.Equal(0, fixture.Lobby.Calls);
        Assert.Empty(fixture.Activity.Entries);
    }

    [Fact]
    public async Task IgnoresDisabledTargetOrDisabledStreamer()
    {
        var fixture = new Fixture();
        var disabledTarget = fixture.AddTarget();
        disabledTarget.IsEnabled = false;
        var disabledStreamerTarget = fixture.AddTarget(steamId: OtherSteamId);
        disabledStreamerTarget.Streamer.IsEnabled = false;

        await fixture.ProcessAsync(
            new SteamIncomingInvite(SteamId, 730, "55", null),
            new SteamIncomingInvite(OtherSteamId, 730, "56", null)
        );

        Assert.Empty(fixture.Sender.Messages);
        Assert.Equal(0, fixture.Lobby.Calls);
    }

    [Fact]
    public async Task IgnoresUnknownSenderOrUntrackedApp()
    {
        var fixture = new Fixture();
        fixture.AddTarget(appIds: [730]);

        await fixture.ProcessAsync(
            new SteamIncomingInvite(OtherSteamId, 730, "55", null),
            new SteamIncomingInvite(SteamId, 570, "56", null)
        );

        Assert.Empty(fixture.Sender.Messages);
        Assert.Equal(0, fixture.Lobby.Calls);
        Assert.Empty(fixture.Limiter.Calls);
    }

    [Fact]
    public async Task ForwardsToDiscordAndTwitchWithDefaultTemplate()
    {
        var fixture = new Fixture();
        fixture.AddTarget();

        await fixture.ProcessAsync(new SteamIncomingInvite(SteamId, 730, "55", null));

        Assert.Equal(2, fixture.Sender.Messages.Count);
        Assert.Contains(
            fixture.Sender.Messages,
            message => message.Destination == "discord:channel-1"
        );
        Assert.Contains(
            fixture.Sender.Messages,
            message => message.Destination == "twitch:streamer"
        );
        Assert.All(
            fixture.Sender.Messages,
            message =>
            {
                Assert.Contains("Counter-Strike 2", message.Text, StringComparison.Ordinal);
                Assert.Contains("лобби открыто", message.Text, StringComparison.Ordinal);
                Assert.Contains(
                    "steam://joinlobby/730/55/" + SteamId,
                    message.Text,
                    StringComparison.Ordinal
                );
            }
        );
        Assert.Equal(1, fixture.Lobby.Calls);
        Assert.Contains("invite:discord:channel-1", fixture.Limiter.Calls);
        Assert.Contains("invite:twitch:streamer", fixture.Limiter.Calls);
        Assert.Contains(
            fixture.Activity.Entries,
            entry =>
                entry.Category == "steam-invite"
                && entry.Action == "invite-forwarded"
                && entry.Outcome == BusinessActivityOutcome.Succeeded
        );
    }

    [Fact]
    public async Task BuildsContextFromDetailsAndPrefersItsOwner()
    {
        var fixture = new Fixture();
        fixture.AddTarget(
            template: "{game}|{appid}|{lobbyId}|{link}|{role}|{members}|{max}|{status}"
        );
        fixture.Lobby.Details = new SteamLobbyDetails(3, 10, OtherSteamId, true);

        await fixture.ProcessAsync(new SteamIncomingInvite(SteamId, 730, "55", SteamId));

        var expected =
            "Counter-Strike 2|730|55|steam://joinlobby/730/55/"
            + OtherSteamId
            + "|участник|3|10|открыто";
        Assert.All(fixture.Sender.Messages, message => Assert.Equal(expected, message.Text));
    }

    [Fact]
    public async Task OwnerMatchingTargetIsOwnerAndClosedLobbyIsInviteOnly()
    {
        var fixture = new Fixture();
        fixture.AddTarget(template: "{role}|{status}");
        fixture.Lobby.Details = new SteamLobbyDetails(1, 4, SteamId, false);

        await fixture.ProcessAsync(new SteamIncomingInvite(SteamId, 730, "55", null));

        Assert.All(
            fixture.Sender.Messages,
            message => Assert.Equal("владелец|только для приглашённых", message.Text)
        );
    }

    [Fact]
    public async Task MissingDetailsFallsBackToInviteOwnerAndEmptyFields()
    {
        var fixture = new Fixture();
        fixture.AddTarget(template: "{link}|{role}|{members}|{max}|{status}");
        fixture.Lobby.Details = null;

        await fixture.ProcessAsync(new SteamIncomingInvite(SteamId, 730, "55", OtherSteamId));

        var expected = "steam://joinlobby/730/55/" + OtherSteamId + "||||неизвестен";
        Assert.All(fixture.Sender.Messages, message => Assert.Equal(expected, message.Text));
    }

    [Fact]
    public async Task LobbyDetailsFailureStillSendsWithoutDetails()
    {
        var fixture = new Fixture();
        fixture.AddTarget();
        fixture.Lobby.Error = new InvalidOperationException("Steam не ответил");

        await fixture.ProcessAsync(new SteamIncomingInvite(SteamId, 730, "55", null));

        Assert.Equal(2, fixture.Sender.Messages.Count);
        Assert.All(
            fixture.Sender.Messages,
            message =>
                Assert.Contains(
                    "steam://joinlobby/730/55/" + SteamId,
                    message.Text,
                    StringComparison.Ordinal
                )
        );
    }

    [Fact]
    public async Task AppNameFallbackIsAppId()
    {
        var fixture = new Fixture();
        fixture.AddTarget(template: "{game}|{appid}");
        fixture.AppNames.Names.Clear();

        await fixture.ProcessAsync(new SteamIncomingInvite(SteamId, 730, "55", null));

        Assert.All(fixture.Sender.Messages, message => Assert.Equal("730|730", message.Text));
    }

    [Fact]
    public async Task SkipsEmptyChannels()
    {
        var fixture = new Fixture();
        fixture.AddTarget(discordChannel: null, twitchLogin: "streamer");

        await fixture.ProcessAsync(new SteamIncomingInvite(SteamId, 730, "55", null));

        var message = Assert.Single(fixture.Sender.Messages);

        Assert.Equal("twitch:streamer", message.Destination);
        Assert.DoesNotContain("invite:discord:", fixture.Limiter.Calls);
    }

    [Fact]
    public async Task DiscordFailureDoesNotCancelTwitch()
    {
        var fixture = new Fixture();
        fixture.AddTarget();
        fixture.Sender.DiscordHandler = (_, _, _) =>
            Task.FromException(new InvalidOperationException("Discord недоступен"));

        await fixture.ProcessAsync(new SteamIncomingInvite(SteamId, 730, "55", null));

        var message = Assert.Single(fixture.Sender.Messages);

        Assert.Equal("twitch:streamer", message.Destination);
        Assert.Contains(
            fixture.Activity.Entries,
            entry =>
                entry.Category == "steam-invite"
                && entry.Action == "invite-forward-failed"
                && entry.Outcome == BusinessActivityOutcome.Failed
        );
    }

    [Fact]
    public async Task TwitchFailureDoesNotCancelDiscord()
    {
        var fixture = new Fixture();
        fixture.AddTarget();
        fixture.Sender.TwitchHandler = (_, _, _) =>
            Task.FromException(new InvalidOperationException("Twitch недоступен"));

        await fixture.ProcessAsync(new SteamIncomingInvite(SteamId, 730, "55", null));

        var message = Assert.Single(fixture.Sender.Messages);

        Assert.Equal("discord:channel-1", message.Destination);
        Assert.Contains(
            fixture.Activity.Entries,
            entry =>
                entry.Category == "steam-invite"
                && entry.Action == "invite-forward-failed"
                && entry.Outcome == BusinessActivityOutcome.Failed
        );
    }

    [Fact]
    public async Task CancellationIsPropagated()
    {
        var fixture = new Fixture();
        fixture.AddTarget();
        fixture.Sender.DiscordHandler = (_, _, _) =>
            Task.FromException(new OperationCanceledException());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            fixture.Processor.ProcessAsync(
                [new SteamIncomingInvite(SteamId, 730, "55", null)],
                TestContext.Current.CancellationToken
            )
        );
    }

    [Fact]
    public async Task RateLimitSkipsOnlyBlockedChannel()
    {
        var fixture = new Fixture();
        fixture.AddTarget();
        fixture.Limiter.Denied.Add("invite:discord:channel-1");

        await fixture.ProcessAsync(new SteamIncomingInvite(SteamId, 730, "55", null));

        var message = Assert.Single(fixture.Sender.Messages);

        Assert.Equal("twitch:streamer", message.Destination);
    }

    [Fact]
    public async Task InviteRateLimitKeysDoNotCollideWithPresenceNotifications()
    {
        var limiter = new InMemoryOutboundRateLimiter();
        var now = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        var fixture = new Fixture(limiter: limiter);
        fixture.AddTarget();

        Assert.True(limiter.TryAcquire("discord:channel-1", now));
        Assert.True(limiter.TryAcquire("twitch:streamer", now));

        await fixture.ProcessAsync(new SteamIncomingInvite(SteamId, 730, "55", null));

        Assert.Equal(2, fixture.Sender.Messages.Count);
    }

    [Fact]
    public async Task FailureOfOneInviteDoesNotStopNext()
    {
        var fixture = new Fixture();
        fixture.AddTarget(appIds: [730, 570]);
        fixture.AppNames.ThrowOn.Add(730);

        await fixture.ProcessAsync(
            new SteamIncomingInvite(SteamId, 730, "55", null),
            new SteamIncomingInvite(SteamId, 570, "66", null)
        );

        Assert.Equal(2, fixture.Sender.Messages.Count);
        Assert.All(
            fixture.Sender.Messages,
            message => Assert.Contains("Dota 2", message.Text, StringComparison.Ordinal)
        );
        Assert.Contains(
            fixture.Activity.Entries,
            entry =>
                entry.Category == "steam-invite"
                && entry.Action == "invite-forward-failed"
                && entry.Outcome == BusinessActivityOutcome.Failed
        );
        Assert.Contains(
            fixture.Activity.Entries,
            entry =>
                entry.Category == "steam-invite"
                && entry.Action == "invite-forwarded"
                && entry.Outcome == BusinessActivityOutcome.Succeeded
        );
    }

    private sealed class Fixture
    {
        public Fixture(IOutboundRateLimiter? limiter = null)
        {
            Processor = new SteamInviteProcessor(
                Settings,
                Targets,
                Lobby,
                Sender,
                AppNames,
                limiter ?? Limiter,
                Activity,
                Time,
                Logger
            );
            AppNames.Names[730] = "Counter-Strike 2";
            AppNames.Names[570] = "Dota 2";
        }

        public InMemoryServiceSettingsRepository Settings { get; } = new();

        public InMemoryTargetRepository Targets { get; } = new();

        public FakeLobbyDetails Lobby { get; } = new();

        public FakeMessageSender Sender { get; } = new();

        public FakeAppNames AppNames { get; } = new();

        public RecordingRateLimiter Limiter { get; } = new();

        public RecordingActivityLogger Activity { get; } = new();

        public FixedTimeProvider Time { get; } =
            new(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));

        public RecordingLogger<SteamInviteProcessor> Logger { get; } = new();

        public SteamInviteProcessor Processor { get; }

        public SteamTarget AddTarget(
            string steamId = SteamId,
            string? discordChannel = "channel-1",
            string? twitchLogin = "streamer",
            int[]? appIds = null,
            string? template = null
        )
        {
            var target = new SteamTarget
            {
                Id = Targets.Items.Count + 1,
                StreamerId = 1,
                SteamId64 = steamId,
                AppIds = appIds ?? [730],
                IsEnabled = true,
                MessageTemplate = template,
                Streamer = new SteamStreamer
                {
                    Id = 1,
                    TwitchLogin = twitchLogin ?? string.Empty,
                    DiscordChannelId = discordChannel,
                    IsEnabled = true,
                },
            };

            Targets.Items.Add(target);

            return target;
        }

        public Task ProcessAsync(params SteamIncomingInvite[] invites) =>
            Processor.ProcessAsync(invites, CancellationToken.None);
    }

    private sealed record SentMessage(string Destination, string Text);

    private sealed class FakeMessageSender : ISteamMessageSender
    {
        public List<SentMessage> Messages { get; } = [];

        public Func<string, string, CancellationToken, Task>? DiscordHandler { get; set; }

        public Func<string, string, CancellationToken, Task>? TwitchHandler { get; set; }

        public Task<bool?> IsUserInVoiceAsync(
            string guildId,
            string discordUserId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<bool?>(false);

        public async Task SendDiscordAsync(
            string channelId,
            string message,
            CancellationToken cancellationToken = default
        )
        {
            if (DiscordHandler is not null)
            {
                await DiscordHandler(channelId, message, cancellationToken);

                return;
            }

            Messages.Add(new SentMessage($"discord:{channelId}", message));
        }

        public async Task SendTwitchAsync(
            string twitchLogin,
            string message,
            CancellationToken cancellationToken = default
        )
        {
            if (TwitchHandler is not null)
            {
                await TwitchHandler(twitchLogin, message, cancellationToken);

                return;
            }

            Messages.Add(new SentMessage($"twitch:{twitchLogin}", message));
        }
    }

    private sealed class FakeLobbyDetails : ISteamLobbyDetailsProvider
    {
        public SteamLobbyDetails? Details { get; set; } = new(2, 8, null, true);

        public Exception? Error { get; set; }

        public int Calls { get; private set; }

        public Task<SteamLobbyDetails?> GetAsync(
            int appId,
            string lobbyId,
            CancellationToken cancellationToken = default
        )
        {
            Calls++;

            if (Error is not null)
            {
                throw Error;
            }

            return Task.FromResult(Details);
        }
    }

    private sealed class FakeAppNames : ISteamAppNameResolver
    {
        public Dictionary<int, string?> Names { get; } = [];

        public HashSet<int> ThrowOn { get; } = [];

        public Task<string?> ResolveAsync(int appId, CancellationToken cancellationToken = default)
        {
            if (ThrowOn.Contains(appId))
            {
                throw new InvalidOperationException("Справочник недоступен");
            }

            return Task.FromResult(Names.GetValueOrDefault(appId));
        }
    }

    private sealed class RecordingRateLimiter : IOutboundRateLimiter
    {
        public List<string> Calls { get; } = [];

        public HashSet<string> Denied { get; } = new(StringComparer.Ordinal);

        public bool TryAcquire(string destination, DateTimeOffset now)
        {
            Calls.Add(destination);

            return !Denied.Contains(destination);
        }
    }
}
