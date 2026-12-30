using MARS.Alerts.Application.TwitchMessages.VoiceActivation;
using MARS.Alerts.Application.VoiceActivation;
using MARS.Alerts.Tests.EmojiRoulette;
using MARS.MediaStorage.Models;

namespace MARS.Alerts.Tests.VoiceActivation;

public class VoiceTriggerActivationServiceTests
{
    private readonly ManualTimeProvider _time = new(
        new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
    );

    [Fact]
    public void ShowsAlertWhenTriggerAppearsThenSuppressesWhileStillInWindow()
    {
        var service = new VoiceTriggerActivationService(_time);
        var alert = Alert("аяка", "Аяка");
        var settings = Settings(window: 10);

        var first = service.SelectAlert("s1", "аяка привет", [alert], settings);
        var second = service.SelectAlert("s1", "как дела", [alert], settings);
        var third = service.SelectAlert("s1", "еще новости", [alert], settings);

        Assert.NotNull(first);
        Assert.Equal(alert.Id, first!.Id);
        Assert.Null(second);
        Assert.Null(third);
    }

    [Fact]
    public void TriggersAgainAfterTriggerLeavesWindowAndReappears()
    {
        var service = new VoiceTriggerActivationService(_time);
        var alert = Alert("аяка", "Аяка");
        var settings = Settings(perAlert: 0, window: 2);

        var first = service.SelectAlert("s1", "аяка", [alert], settings);
        var stillInWindow = service.SelectAlert("s1", "привет", [alert], settings);
        var leftWindow = service.SelectAlert("s1", "дела", [alert], settings);
        var reappeared = service.SelectAlert("s1", "аяка", [alert], settings);

        Assert.NotNull(first);
        Assert.Null(stillInWindow);
        Assert.Null(leftWindow);
        Assert.NotNull(reappeared);
        Assert.Equal(alert.Id, reappeared!.Id);
    }

    [Fact]
    public void PerAlertCooldownBlocksRepeatUntilElapsed()
    {
        var service = new VoiceTriggerActivationService(_time);
        var alert = Alert("аяка", "Аяка");
        var settings = Settings(perAlert: 30, window: 2);

        Assert.NotNull(service.SelectAlert("s1", "аяка", [alert], settings));
        Assert.Null(service.SelectAlert("s1", "привет", [alert], settings));
        Assert.Null(service.SelectAlert("s1", "дела", [alert], settings));

        _time.Advance(TimeSpan.FromSeconds(10));

        Assert.Null(service.SelectAlert("s1", "аяка", [alert], settings));
        Assert.Null(service.SelectAlert("s1", "еще", [alert], settings));
        Assert.Null(service.SelectAlert("s1", "еще2", [alert], settings));

        _time.Advance(TimeSpan.FromSeconds(20));

        Assert.NotNull(service.SelectAlert("s1", "аяка", [alert], settings));
    }

    [Fact]
    public void PerAlertCooldownZeroAllowsImmediateRepeatAfterTriggerLeavesWindow()
    {
        var service = new VoiceTriggerActivationService(_time);
        var alert = Alert("аяка", "Аяка");
        var settings = Settings(perAlert: 0, window: 2);

        Assert.NotNull(service.SelectAlert("s1", "аяка", [alert], settings));
        Assert.Null(service.SelectAlert("s1", "привет", [alert], settings));
        Assert.Null(service.SelectAlert("s1", "дела", [alert], settings));
        Assert.NotNull(service.SelectAlert("s1", "аяка", [alert], settings));
    }

    [Fact]
    public void GlobalCooldownSuppressesOtherAlertAndDropsMatch()
    {
        var service = new VoiceTriggerActivationService(_time);
        var firstAlert = Alert("аяка", "Аяка");
        var secondAlert = Alert("сава", "Сава");
        var settings = Settings(global: 5, perAlert: 0, window: 2);

        Assert.NotNull(service.SelectAlert("s1", "аяка", [firstAlert, secondAlert], settings));
        Assert.Null(service.SelectAlert("s1", "1 2", [firstAlert, secondAlert], settings));
        Assert.Null(service.SelectAlert("s1", "сава", [firstAlert, secondAlert], settings));
        Assert.Null(service.SelectAlert("s1", "3", [firstAlert, secondAlert], settings));
        Assert.Null(service.SelectAlert("s1", "4", [firstAlert, secondAlert], settings));

        _time.Advance(TimeSpan.FromSeconds(5));

        var shown = service.SelectAlert("s1", "сава", [firstAlert, secondAlert], settings);
        Assert.NotNull(shown);
        Assert.Equal(secondAlert.Id, shown!.Id);
    }

    [Fact]
    public void GlobalCooldownZeroDoesNotSuppressSecondAlert()
    {
        var service = new VoiceTriggerActivationService(_time);
        var firstAlert = Alert("аяка", "Аяка");
        var secondAlert = Alert("сава", "Сава");
        var settings = Settings(global: 0, perAlert: 0, window: 2);

        Assert.Equal(
            firstAlert.Id,
            service.SelectAlert("s1", "аяка", [firstAlert, secondAlert], settings)!.Id
        );
        Assert.Equal(
            secondAlert.Id,
            service.SelectAlert("s1", "сава", [firstAlert, secondAlert], settings)!.Id
        );
    }

    [Fact]
    public void RandomChoiceReturnsOneOfMatchingAlerts()
    {
        var service = new VoiceTriggerActivationService(_time);
        var firstAlert = Alert("аяка", "Аяка");
        var secondAlert = Alert("сава", "Сава");
        var settings = Settings(window: 5);

        for (var index = 0; index < 20; index++)
        {
            var shown = service.SelectAlert(
                $"session-{index}",
                "аяка сава",
                [firstAlert, secondAlert],
                settings
            );

            Assert.NotNull(shown);
            Assert.Contains(shown!.Id, new[] { firstAlert.Id, secondAlert.Id });
        }
    }

    [Fact]
    public void SkipsVoiceActivationDisabledAlert()
    {
        var service = new VoiceTriggerActivationService(_time);
        var alert = Alert("аяка", "Аяка", isVoiceActivationEnabled: false);

        Assert.Null(service.SelectAlert("s1", "аяка", [alert], Settings()));
    }

    [Fact]
    public void SkipsDisabledAlertsAndAlertsWithoutTrigger()
    {
        var service = new VoiceTriggerActivationService(_time);
        var disabled = Alert("аяка", "Аяка", isEnabled: false);
        var noTrigger = Alert("  ", "Пустой");

        Assert.Null(service.SelectAlert("s1", "аяка", [disabled, noTrigger], Settings()));
    }

    [Fact]
    public void PurgesStaleSessionsAfterTimeout()
    {
        var service = new VoiceTriggerActivationService(_time);
        var alert = Alert("аяка", "Аяка");
        var settings = Settings(window: 5);

        Assert.NotNull(service.SelectAlert("s1", "аяка", [alert], settings));

        _time.Advance(TimeSpan.FromMinutes(31));

        Assert.NotNull(service.SelectAlert("s1", "аяка", [alert], settings));
    }

    private static VoiceActivationSettingsDto Settings(
        int global = 0,
        int perAlert = 0,
        int window = 5
    ) =>
        new()
        {
            GlobalCooldownSeconds = global,
            PerAlertCooldownSeconds = perAlert,
            TranscriptWindowWords = window,
        };

    internal static MediaInfo Alert(
        string trigger,
        string name,
        bool isEnabled = true,
        bool isVoiceActivationEnabled = true
    ) =>
        new()
        {
            TextInfo = new MediaTextInfo { TriggerWord = trigger, Text = "{user.text}" },
            FileInfo = new MediaFileInfo
            {
                Type = MediaType.Audio,
                FilePath = "memory/a.mp3",
                FileName = "a",
                Extension = ".mp3",
            },
            PositionInfo = new MediaPositionInfo(),
            MetaInfo = new MediaMetaInfo
            {
                DisplayName = name,
                IsEnabled = isEnabled,
                IsVoiceActivationEnabled = isVoiceActivationEnabled,
            },
            StylesInfo = new MediaStylesInfo(),
        };
}
