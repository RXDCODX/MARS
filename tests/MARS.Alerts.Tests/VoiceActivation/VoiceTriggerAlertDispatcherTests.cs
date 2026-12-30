using MARS.Alerts.Application.Alerts;
using MARS.Alerts.Application.TwitchMessages.VoiceActivation;
using MARS.Alerts.Application.VoiceActivation;
using MARS.Alerts.Models.Overlay;
using MARS.Alerts.Tests.EmojiRoulette;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Kernel;
using MARS.Twitch.Models;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Alerts.Tests.VoiceActivation;

public class VoiceTriggerAlertDispatcherTests
{
    private readonly ManualTimeProvider _time = new(
        new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
    );
    private readonly Mock<IVoiceActivationSettingsService> _settings = new();
    private readonly Mock<IEnabledAlertSource> _source = new();
    private readonly Mock<IStreamerProfileSource> _streamer = new();
    private readonly TestOverlayHub _hub = new();
    private readonly List<AlertEvent> _sent = [];

    public VoiceTriggerAlertDispatcherTests()
    {
        _hub.ClientsMock.Setup(hub => hub.Alert(It.IsAny<AlertEvent>()))
            .Callback<AlertEvent>(alert => _sent.Add(alert))
            .Returns(Task.CompletedTask);
    }

    [Fact]
    public async Task ShowsAlertWithStreamerPlaceholders()
    {
        var alert = VoiceTriggerActivationServiceTests.Alert("аяка", "Аяка");
        alert.TextInfo.Text = "{user.name}: {user.text}";
        alert.TextInfo.TextColor = "{user.color}";
        alert.TextInfo.KeyWordsColor = "{user.color}";

        Setup(alert, paused: false);
        _streamer
            .Setup(source => source.GetStreamerAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new TwitchUserDto
                {
                    TwitchId = "785975641",
                    UserLogin = "rxdcodx",
                    DisplayName = "RX",
                    ChatColor = "#123456",
                }
            );

        var dispatcher = CreateDispatcher();
        await dispatcher.DispatchAsync(
            Event("  аяка мир  "),
            TestContext.Current.CancellationToken
        );

        var sent = Assert.Single(_sent);
        Assert.NotNull(sent.Media);
        var media = sent.Media!.Value.MediaInfo;
        Assert.Equal("RX: аяка мир", media.TextInfo.Text);
        Assert.Equal("#123456", media.TextInfo.TextColor);
        Assert.Equal("#123456", media.TextInfo.KeyWordsColor);
    }

    [Fact]
    public async Task FallsBackToDefaultStreamerProfile()
    {
        var alert = VoiceTriggerActivationServiceTests.Alert("аяка", "Аяка");
        alert.TextInfo.Text = "{user.name}: {user.text}";
        alert.TextInfo.TextColor = "{user.color}";

        Setup(alert, paused: false);
        _streamer
            .Setup(source => source.GetStreamerAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((TwitchUserDto?)null);

        var dispatcher = CreateDispatcher();
        await dispatcher.DispatchAsync(Event("аяка"), TestContext.Current.CancellationToken);

        var media = Assert.Single(_sent).Media!.Value.MediaInfo;
        Assert.Equal("rxdcodx: аяка", media.TextInfo.Text);
        Assert.Equal("#FFFFFF", media.TextInfo.TextColor);
    }

    [Fact]
    public async Task PausedSettingsIgnoreTranscript()
    {
        var alert = VoiceTriggerActivationServiceTests.Alert("аяка", "Аяка");
        Setup(alert, paused: true);

        var dispatcher = CreateDispatcher();
        await dispatcher.DispatchAsync(Event("аяка"), TestContext.Current.CancellationToken);

        Assert.Empty(_sent);
        _streamer.Verify(
            source => source.GetStreamerAsync(It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task ListenerHandlesCommittedSpeech()
    {
        var alert = VoiceTriggerActivationServiceTests.Alert("аяка", "Аяка");
        Setup(alert, paused: false);
        _streamer
            .Setup(source => source.GetStreamerAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new TwitchUserDto
                {
                    TwitchId = "785975641",
                    UserLogin = "rxdcodx",
                    DisplayName = "RX",
                    ChatColor = "#123456",
                }
            );

        var listener = new SpeechTranscriptCommittedListener(CreateDispatcher());
        await listener.Handle(Event("аяка"), TestContext.Current.CancellationToken);

        Assert.Single(_sent);
    }

    private VoiceTriggerAlertDispatcher CreateDispatcher() =>
        new(
            _source.Object,
            _settings.Object,
            new VoiceTriggerActivationService(_time),
            _streamer.Object,
            _hub,
            NullLogger<VoiceTriggerAlertDispatcher>.Instance
        );

    private void Setup(MARS.MediaStorage.Models.MediaInfo alert, bool paused)
    {
        _settings
            .Setup(service => service.GetAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                OperationResult<VoiceActivationSettingsDto>.Ok(
                    new VoiceActivationSettingsDto
                    {
                        GlobalCooldownSeconds = 0,
                        PerAlertCooldownSeconds = 0,
                        TranscriptWindowWords = 20,
                        IsPaused = paused,
                    }
                )
            );
        _source
            .Setup(source => source.GetEnabledAlertsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([alert]);
    }

    private static SpeechTranscriptCommittedEvent Event(string text) =>
        new()
        {
            SessionId = "session-1",
            Text = text,
            CommittedAtUtc = DateTime.UtcNow,
        };
}
