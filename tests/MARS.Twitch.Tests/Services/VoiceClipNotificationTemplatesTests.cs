using System.Net;
using MARS.Shared.Constants.Twitch;
using MARS.Twitch.Infrastructure.Services.VoiceClips;

namespace MARS.Twitch.Tests.Services;

public class VoiceClipNotificationTemplatesTests
{
    [Fact]
    public void ValidateAcceptsTemplateWithAllKnownPlaceholders()
    {
        var error = VoiceClipNotificationTemplates.Validate(
            "{phrase} {clipUrl} {editUrl} {clipId} {source} {createdAt}",
            channelEnabled: true,
            "Telegram"
        );

        Assert.Null(error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateRejectsEmptyTemplateWhenChannelEnabled(string? template)
    {
        var error = VoiceClipNotificationTemplates.Validate(
            template,
            channelEnabled: true,
            "Twitch"
        );

        Assert.NotNull(error);
        Assert.Contains("не может быть пустым", error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateAllowsEmptyTemplateWhenChannelDisabled(string? template)
    {
        var error = VoiceClipNotificationTemplates.Validate(
            template,
            channelEnabled: false,
            "Twitch"
        );

        Assert.Null(error);
    }

    [Fact]
    public void ValidateRejectsTemplateLongerThanLimitEvenWhenChannelDisabled()
    {
        var atLimit = new string('а', VoiceClipConstants.MaxNotificationTemplateLength);
        var overLimit = new string('а', VoiceClipConstants.MaxNotificationTemplateLength + 1);

        Assert.Null(
            VoiceClipNotificationTemplates.Validate(atLimit, channelEnabled: false, "Telegram")
        );
        var error = VoiceClipNotificationTemplates.Validate(
            overLimit,
            channelEnabled: false,
            "Telegram"
        );
        Assert.NotNull(error);
        Assert.Contains("1000", error);
    }

    [Theory]
    [InlineData("Привет {unknown}")]
    [InlineData("Привет {Phrase}")]
    [InlineData("{}")]
    public void ValidateRejectsUnknownPlaceholder(string template)
    {
        var error = VoiceClipNotificationTemplates.Validate(
            template,
            channelEnabled: false,
            "Twitch"
        );

        Assert.NotNull(error);
        Assert.Contains("Неизвестный плейсхолдер", error);
        Assert.Contains("Доступны", error);
    }

    [Fact]
    public void RenderSubstitutesAllVariablesWithoutHtmlEncodingForTwitch()
    {
        var data = new VoiceClipNotificationData
        {
            Phrase = "Привет <мир> & \"друзья\"",
            ClipUrl = "https://clips.twitch.tv/abc?x=1&y=2",
            EditUrl = "https://clips.twitch.tv/edit?clip=abc",
            ClipId = "abc",
            Source = VoiceClipConstants.SourceAuto,
            CreatedAtUtc = new DateTime(2026, 12, 28, 18, 30, 0, DateTimeKind.Utc),
        };

        var rendered = VoiceClipNotificationTemplates.Render(
            "{phrase}|{clipUrl}|{editUrl}|{clipId}|{source}|{createdAt}",
            data,
            htmlEncode: false
        );

        Assert.Equal(
            "Привет <мир> & \"друзья\"|https://clips.twitch.tv/abc?x=1&y=2|"
                + "https://clips.twitch.tv/edit?clip=abc|abc|голос|28.12.2026 18:30 UTC",
            rendered
        );
    }

    [Fact]
    public void RenderHtmlEncodesSubstitutedValuesOnlyForTelegram()
    {
        var data = new VoiceClipNotificationData
        {
            Phrase = "<b>Привет</b> & \"друзья\"",
            ClipUrl = "https://clips.twitch.tv/abc?x=1&y=2",
            EditUrl = null,
            ClipId = null,
            Source = VoiceClipConstants.SourceManual,
            CreatedAtUtc = new DateTime(2026, 12, 28, 18, 30, 0, DateTimeKind.Unspecified),
        };

        var rendered = VoiceClipNotificationTemplates.Render(
            "<b>{phrase}</b>\n<a href=\"{clipUrl}\">клип</a> {editUrl}{clipId} {source} {createdAt}",
            data,
            htmlEncode: true
        );

        Assert.Equal(
            $"<b>{WebUtility.HtmlEncode(data.Phrase)}</b>\n"
                + $"<a href=\"{WebUtility.HtmlEncode(data.ClipUrl)}\">клип</a>  вручную 28.12.2026 18:30 UTC",
            rendered
        );
        Assert.Contains("&lt;b&gt;Привет&lt;/b&gt; &amp;", rendered);
        Assert.DoesNotContain("<b>Привет</b>", rendered);
    }

    [Fact]
    public void RenderDoesNotExpandPlaceholdersInsideSubstitutedValues()
    {
        var data = new VoiceClipNotificationData
        {
            Phrase = "{clipId}",
            ClipUrl = null,
            EditUrl = null,
            ClipId = "abc",
            Source = VoiceClipConstants.SourceAuto,
            CreatedAtUtc = new DateTime(2026, 12, 28, 18, 30, 0, DateTimeKind.Utc),
        };

        var rendered = VoiceClipNotificationTemplates.Render(
            "{phrase} {clipUrl}{editUrl}",
            data,
            htmlEncode: false
        );

        Assert.Equal("{clipId} ", rendered);
    }

    [Fact]
    public void RenderUsesDefaultTemplatesFromConstants()
    {
        var data = new VoiceClipNotificationData
        {
            Phrase = "фраза",
            ClipUrl = "https://clips.twitch.tv/Clip",
            EditUrl = "https://clips.twitch.tv/edit/clip",
            ClipId = "Clip",
            Source = VoiceClipConstants.SourceManual,
            CreatedAtUtc = new DateTime(2026, 12, 28, 18, 30, 0, DateTimeKind.Utc),
        };

        var twitch = VoiceClipNotificationTemplates.Render(
            VoiceClipConstants.DefaultTwitchNotificationTemplate,
            data,
            htmlEncode: false
        );
        var telegram = VoiceClipNotificationTemplates.Render(
            VoiceClipConstants.DefaultTelegramNotificationTemplate,
            data,
            htmlEncode: true
        );

        Assert.Equal("🔔 Создан клип по фразе «фраза»: https://clips.twitch.tv/Clip", twitch);
        Assert.Contains("<b>Клип Twitch готов</b>", telegram);
        Assert.Contains("<a href=\"https://clips.twitch.tv/Clip\">Открыть клип</a>", telegram);
    }
}
