using MARS.Shared.Constants.Twitch;
using MARS.Shared.Kernel.Observability;
using MARS.Twitch.Application.Models;
using MARS.Twitch.Infrastructure.Services.VoiceClips;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Twitch.Tests.Services;

public class VoiceClipsNotificationSettingsTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly TwitchTestDbContextFactory _factory = new();
    private readonly FakeTimeProvider _time = new(Start);
    private readonly FakeClipsApi _clips = new();
    private readonly FakeVoiceClipNotificationSender _sender = new();
    private readonly Mock<IBusinessActivityLogger> _activity = new();
    private readonly VoiceClipsService _service;

    public VoiceClipsNotificationSettingsTests()
    {
        _service = new VoiceClipsService(
            _factory,
            _clips,
            _sender,
            _time,
            _activity.Object,
            NullLogger<VoiceClipsService>.Instance
        );
    }

    [Fact]
    public async Task MissingSettingsReturnNotificationDefaults()
    {
        var settings = await _service.GetSettingsAsync(TestContext.Current.CancellationToken);

        Assert.False(settings.NotifyTwitchChat);
        Assert.False(settings.NotifyTelegram);
        Assert.Equal(
            VoiceClipConstants.DefaultTwitchNotificationTemplate,
            settings.TwitchNotificationTemplate
        );
        Assert.Equal(
            VoiceClipConstants.DefaultTelegramNotificationTemplate,
            settings.TelegramNotificationTemplate
        );
    }

    [Fact]
    public async Task SettingsUpdatePersistsNotificationFields()
    {
        var ct = TestContext.Current.CancellationToken;
        var result = await _service.UpdateSettingsAsync(
            new UpdateVoiceClipSettingsRequest
            {
                Phrases = [],
                Language = "ru",
                CooldownSeconds = 60,
                Sensitivity = 50,
                NotifyTwitchChat = true,
                NotifyTelegram = true,
                TwitchNotificationTemplate = "Клип: {phrase} {clipUrl}",
                TelegramNotificationTemplate = "<b>{phrase}</b>",
            },
            ct
        );

        Assert.Null(result.Error);
        Assert.NotNull(result.Settings);
        Assert.True(result.Settings.NotifyTwitchChat);
        Assert.True(result.Settings.NotifyTelegram);
        Assert.Equal("Клип: {phrase} {clipUrl}", result.Settings.TwitchNotificationTemplate);
        Assert.Equal("<b>{phrase}</b>", result.Settings.TelegramNotificationTemplate);

        var reloaded = await _service.GetSettingsAsync(ct);
        Assert.True(reloaded.NotifyTwitchChat);
        Assert.True(reloaded.NotifyTelegram);
        Assert.Equal("Клип: {phrase} {clipUrl}", reloaded.TwitchNotificationTemplate);
        Assert.Equal("<b>{phrase}</b>", reloaded.TelegramNotificationTemplate);
    }

    [Fact]
    public async Task DatabaseDefaultsApplyToVoiceClipSettingsRow()
    {
        var ct = TestContext.Current.CancellationToken;
        await using (var db = await _factory.CreateDbContextAsync(ct))
        {
            await db.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO twitch."VoiceClipSettings"
                    ("Id", "Phrases", "Language", "CooldownSeconds", "Sensitivity")
                VALUES (1, ARRAY[]::text[], 'ru', 60, 50)
                """,
                ct
            );
        }

        var settings = await _service.GetSettingsAsync(ct);

        Assert.False(settings.NotifyTwitchChat);
        Assert.False(settings.NotifyTelegram);
        Assert.Equal(
            VoiceClipConstants.DefaultTwitchNotificationTemplate,
            settings.TwitchNotificationTemplate
        );
        Assert.Equal(
            VoiceClipConstants.DefaultTelegramNotificationTemplate,
            settings.TelegramNotificationTemplate
        );
    }

    [Fact]
    public async Task SettingsUpdateCanDisableChannelAndClearItsTemplate()
    {
        var ct = TestContext.Current.CancellationToken;
        var enabled = await _service.UpdateSettingsAsync(
            new UpdateVoiceClipSettingsRequest
            {
                Phrases = [],
                Language = "ru",
                CooldownSeconds = 60,
                Sensitivity = 50,
                NotifyTwitchChat = true,
                TwitchNotificationTemplate = "Клип {clipUrl}",
            },
            ct
        );
        Assert.Null(enabled.Error);
        Assert.True(enabled.Settings!.NotifyTwitchChat);

        var disabled = await _service.UpdateSettingsAsync(
            new UpdateVoiceClipSettingsRequest
            {
                Phrases = [],
                Language = "ru",
                CooldownSeconds = 60,
                Sensitivity = 50,
                NotifyTwitchChat = false,
                TwitchNotificationTemplate = "",
            },
            ct
        );

        Assert.Null(disabled.Error);
        Assert.False(disabled.Settings!.NotifyTwitchChat);
        Assert.Equal("", disabled.Settings.TwitchNotificationTemplate);
        var reloaded = await _service.GetSettingsAsync(ct);
        Assert.False(reloaded.NotifyTwitchChat);
        Assert.Equal("", reloaded.TwitchNotificationTemplate);
    }

    [Fact]
    public async Task SettingsUpdateWithoutNewFieldsPreservesCurrentNotificationSettings()
    {
        var ct = TestContext.Current.CancellationToken;
        var initial = await _service.UpdateSettingsAsync(
            new UpdateVoiceClipSettingsRequest
            {
                Phrases = ["фраза"],
                Language = "ru",
                CooldownSeconds = 60,
                Sensitivity = 50,
                NotifyTwitchChat = true,
                NotifyTelegram = true,
                TwitchNotificationTemplate = "Twitch {clipUrl}",
                TelegramNotificationTemplate = "Telegram {clipUrl}",
            },
            ct
        );
        Assert.Null(initial.Error);

        var legacyUpdate = await _service.UpdateSettingsAsync(
            new UpdateVoiceClipSettingsRequest
            {
                Phrases = ["новая"],
                Language = "en",
                CooldownSeconds = 10,
                Sensitivity = 20,
            },
            ct
        );

        Assert.Null(legacyUpdate.Error);
        Assert.NotNull(legacyUpdate.Settings);
        Assert.True(legacyUpdate.Settings.NotifyTwitchChat);
        Assert.True(legacyUpdate.Settings.NotifyTelegram);
        Assert.Equal("Twitch {clipUrl}", legacyUpdate.Settings.TwitchNotificationTemplate);
        Assert.Equal("Telegram {clipUrl}", legacyUpdate.Settings.TelegramNotificationTemplate);
        Assert.Equal(["новая"], legacyUpdate.Settings.Phrases);
        Assert.Equal("en", legacyUpdate.Settings.Language);
        Assert.Equal(10, legacyUpdate.Settings.CooldownSeconds);
        Assert.Equal(20, legacyUpdate.Settings.Sensitivity);
    }

    [Fact]
    public async Task DisabledChannelAllowsEmptyTemplateButEnablingItRejectsEmptyTemplate()
    {
        var ct = TestContext.Current.CancellationToken;
        var disabled = await _service.UpdateSettingsAsync(
            new UpdateVoiceClipSettingsRequest
            {
                Phrases = [],
                Language = "ru",
                CooldownSeconds = 60,
                Sensitivity = 50,
                NotifyTwitchChat = false,
                NotifyTelegram = false,
                TwitchNotificationTemplate = "",
                TelegramNotificationTemplate = "   ",
            },
            ct
        );

        Assert.Null(disabled.Error);
        Assert.Equal("", disabled.Settings!.TwitchNotificationTemplate);
        Assert.Equal("   ", disabled.Settings.TelegramNotificationTemplate);

        var enableTwitch = await _service.UpdateSettingsAsync(
            new UpdateVoiceClipSettingsRequest
            {
                Phrases = [],
                Language = "ru",
                CooldownSeconds = 60,
                Sensitivity = 50,
                NotifyTwitchChat = true,
            },
            ct
        );

        Assert.NotNull(enableTwitch.Error);
        Assert.Contains("не может быть пустым", enableTwitch.Error);
        Assert.Null(enableTwitch.Settings);
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("   ", true)]
    [InlineData("{unknown}", true)]
    [InlineData("{unknown}", false)]
    public async Task SettingsUpdateRejectsInvalidNotificationTemplates(
        string template,
        bool enabled
    )
    {
        var ct = TestContext.Current.CancellationToken;
        var result = await _service.UpdateSettingsAsync(
            new UpdateVoiceClipSettingsRequest
            {
                Phrases = [],
                Language = "ru",
                CooldownSeconds = 60,
                Sensitivity = 50,
                NotifyTwitchChat = enabled,
                TwitchNotificationTemplate = template,
            },
            ct
        );

        Assert.NotNull(result.Error);
        Assert.Null(result.Settings);
        Assert.False((await _service.GetSettingsAsync(ct)).NotifyTwitchChat);
    }

    [Fact]
    public async Task SettingsUpdateRejectsTooLongNotificationTemplate()
    {
        var result = await _service.UpdateSettingsAsync(
            new UpdateVoiceClipSettingsRequest
            {
                Phrases = [],
                Language = "ru",
                CooldownSeconds = 60,
                Sensitivity = 50,
                NotifyTelegram = true,
                TelegramNotificationTemplate = new string(
                    'а',
                    VoiceClipConstants.MaxNotificationTemplateLength + 1
                ),
            },
            TestContext.Current.CancellationToken
        );

        Assert.NotNull(result.Error);
        Assert.Contains("1000", result.Error);
    }

    [Fact]
    public async Task SendTestNotificationSendsRenderedSampleToEnabledChannels()
    {
        var ct = TestContext.Current.CancellationToken;
        _sender.TelegramHandler = (_, _) =>
            Task.FromResult(
                new VoiceClipNotificationSendResult(true, "Отправлено администраторам: 3")
            );

        var outcome = await _service.SendTestNotificationAsync(
            new TestVoiceClipNotificationRequest
            {
                NotifyTwitchChat = true,
                NotifyTelegram = true,
                TwitchNotificationTemplate =
                    "{phrase}|{clipUrl}|{editUrl}|{clipId}|{source}|{createdAt}",
                TelegramNotificationTemplate = "<b>{phrase}</b> <a href=\"{clipUrl}\">клип</a>",
            },
            ct
        );

        Assert.Null(outcome.Error);
        Assert.NotNull(outcome.Response);
        Assert.Equal(2, outcome.Response.Results.Count);
        Assert.Equal("twitch", outcome.Response.Results[0].Channel);
        Assert.True(outcome.Response.Results[0].Success);
        Assert.Equal("Сообщение отправлено в чат канала.", outcome.Response.Results[0].Message);
        Assert.Equal("telegram", outcome.Response.Results[1].Channel);
        Assert.True(outcome.Response.Results[1].Success);
        Assert.Equal("Отправлено администраторам: 3", outcome.Response.Results[1].Message);

        var expectedText =
            "Пример фразы|https://clips.twitch.tv/ExampleClip|"
            + "https://clips.twitch.tv/edit?clip=ExampleClip|ExampleClip|голос|01.01.2026 12:00 UTC";
        Assert.Equal([expectedText], _sender.TwitchMessages);
        Assert.Equal(
            ["<b>Пример фразы</b> <a href=\"https://clips.twitch.tv/ExampleClip\">клип</a>"],
            _sender.TelegramMessages
        );
    }

    [Fact]
    public async Task SendTestNotificationSendsOnlyToEnabledChannel()
    {
        var outcome = await _service.SendTestNotificationAsync(
            new TestVoiceClipNotificationRequest
            {
                NotifyTwitchChat = false,
                NotifyTelegram = true,
                TwitchNotificationTemplate = "",
                TelegramNotificationTemplate =
                    VoiceClipConstants.DefaultTelegramNotificationTemplate,
            },
            TestContext.Current.CancellationToken
        );

        Assert.Null(outcome.Error);
        var result = Assert.Single(outcome.Response!.Results);
        Assert.Equal("telegram", result.Channel);
        Assert.Empty(_sender.TwitchMessages);
        Assert.Single(_sender.TelegramMessages);
    }

    [Fact]
    public async Task SendTestNotificationReturnsPerChannelFailureWithoutStoppingOtherChannel()
    {
        _sender.TwitchHandler = (_, _) =>
            Task.FromResult(new VoiceClipNotificationSendResult(false, "Twitch чат не подключён."));

        var outcome = await _service.SendTestNotificationAsync(
            new TestVoiceClipNotificationRequest
            {
                NotifyTwitchChat = true,
                NotifyTelegram = true,
                TwitchNotificationTemplate = "{phrase}",
                TelegramNotificationTemplate = "{phrase}",
            },
            TestContext.Current.CancellationToken
        );

        Assert.Null(outcome.Error);
        Assert.NotNull(outcome.Response);
        Assert.Equal(2, outcome.Response.Results.Count);
        Assert.False(outcome.Response.Results[0].Success);
        Assert.Equal("Twitch чат не подключён.", outcome.Response.Results[0].Message);
        Assert.True(outcome.Response.Results[1].Success);
    }

    [Fact]
    public async Task SendTestNotificationRejectsBothDisabled()
    {
        var outcome = await _service.SendTestNotificationAsync(
            new TestVoiceClipNotificationRequest
            {
                NotifyTwitchChat = false,
                NotifyTelegram = false,
            },
            TestContext.Current.CancellationToken
        );

        Assert.NotNull(outcome.Error);
        Assert.Null(outcome.Response);
        Assert.Empty(_sender.TwitchMessages);
        Assert.Empty(_sender.TelegramMessages);
    }

    [Theory]
    [InlineData("", "{phrase}", true, true)]
    [InlineData("   ", "{phrase}", true, true)]
    [InlineData("{unknown}", "{phrase}", true, true)]
    [InlineData("{phrase}", "{unknown}", true, false)]
    [InlineData("{phrase}", "", true, true)]
    public async Task SendTestNotificationValidatesTemplates(
        string twitchTemplate,
        string telegramTemplate,
        bool twitchEnabled,
        bool telegramEnabled
    )
    {
        var outcome = await _service.SendTestNotificationAsync(
            new TestVoiceClipNotificationRequest
            {
                NotifyTwitchChat = twitchEnabled,
                NotifyTelegram = telegramEnabled,
                TwitchNotificationTemplate = twitchTemplate,
                TelegramNotificationTemplate = telegramTemplate,
            },
            TestContext.Current.CancellationToken
        );

        Assert.NotNull(outcome.Error);
        Assert.Null(outcome.Response);
        Assert.Empty(_sender.TwitchMessages);
        Assert.Empty(_sender.TelegramMessages);
    }

    [Fact]
    public async Task SendTestNotificationRejectsTooLongTemplate()
    {
        var outcome = await _service.SendTestNotificationAsync(
            new TestVoiceClipNotificationRequest
            {
                NotifyTwitchChat = true,
                TwitchNotificationTemplate = new string(
                    'а',
                    VoiceClipConstants.MaxNotificationTemplateLength + 1
                ),
            },
            TestContext.Current.CancellationToken
        );

        Assert.NotNull(outcome.Error);
        Assert.Contains("1000", outcome.Error);
        Assert.Empty(_sender.TwitchMessages);
    }

    [Fact]
    public async Task SendTestNotificationIsolatesChannelExceptions()
    {
        _sender.TwitchHandler = (_, _) => throw new InvalidOperationException("secret-boom");

        var outcome = await _service.SendTestNotificationAsync(
            new TestVoiceClipNotificationRequest
            {
                NotifyTwitchChat = true,
                NotifyTelegram = true,
                TwitchNotificationTemplate = "{phrase}",
                TelegramNotificationTemplate = "{phrase}",
            },
            TestContext.Current.CancellationToken
        );

        Assert.Null(outcome.Error);
        Assert.NotNull(outcome.Response);
        Assert.Equal(2, outcome.Response.Results.Count);
        Assert.Equal("twitch", outcome.Response.Results[0].Channel);
        Assert.False(outcome.Response.Results[0].Success);
        Assert.Equal("Не удалось отправить уведомление.", outcome.Response.Results[0].Message);
        Assert.Equal("telegram", outcome.Response.Results[1].Channel);
        Assert.True(outcome.Response.Results[1].Success);
        Assert.Single(_sender.TwitchMessages);
        Assert.Single(_sender.TelegramMessages);
    }

    public void Dispose() => _factory.Dispose();

    private sealed class FakeTimeProvider(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;

        public override DateTimeOffset GetUtcNow() => _now;
    }

    private sealed class FakeClipsApi : ITwitchClipsApi
    {
        public Task<TwitchCreatedClip> CreateClipAsync(
            string title,
            CancellationToken cancellationToken
        ) => Task.FromResult(new TwitchCreatedClip { Id = "clip-1" });

        public Task<string?> GetClipUrlAsync(string clipId, CancellationToken cancellationToken) =>
            Task.FromResult<string?>("https://clips.twitch.tv/ReadyClip");
    }
}
