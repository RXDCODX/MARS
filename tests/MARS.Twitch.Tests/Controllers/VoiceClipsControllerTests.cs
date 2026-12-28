using System.Text.Json;
using MARS.Twitch.Api.Controllers;
using MARS.Twitch.Application.Models;
using MARS.Twitch.Infrastructure.Services.VoiceClips;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Twitch.Tests.Controllers;

public class VoiceClipsControllerTests
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);
    private readonly Mock<IVoiceClipsService> _service = new();

    [Fact]
    public async Task GetSettingsReturnsOkDto()
    {
        var settings = new VoiceClipSettingsDto
        {
            Phrases = ["фраза"],
            Language = "ru",
            CooldownSeconds = 60,
            Sensitivity = 50,
        };
        _service
            .Setup(service => service.GetSettingsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(settings);

        var result = await CreateController().GetSettings(TestContext.Current.CancellationToken);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(200, ok.StatusCode);
        Assert.Same(settings, ok.Value);
    }

    [Fact]
    public async Task UpdateSettingsValidationErrorReturnsBadRequestWithErrorField()
    {
        _service
            .Setup(service =>
                service.UpdateSettingsAsync(
                    It.IsAny<UpdateVoiceClipSettingsRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                new VoiceClipSettingsUpdateResult { Error = "Язык должен быть ru или en." }
            );

        var result = await CreateController()
            .UpdateSettings(
                new UpdateVoiceClipSettingsRequest
                {
                    Phrases = [],
                    Language = "de",
                    CooldownSeconds = 60,
                    Sensitivity = 50,
                },
                TestContext.Current.CancellationToken
            );

        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.Equal(400, badRequest.StatusCode);
        Assert.Equal("Язык должен быть ru или en.", JsonProperty(badRequest.Value, "error"));
    }

    [Fact]
    public async Task UpdateSettingsSuccessReturnsSavedDto()
    {
        var settings = new VoiceClipSettingsDto
        {
            Phrases = ["фраза"],
            Language = "en",
            CooldownSeconds = 0,
            Sensitivity = 100,
        };
        _service
            .Setup(service =>
                service.UpdateSettingsAsync(
                    It.IsAny<UpdateVoiceClipSettingsRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new VoiceClipSettingsUpdateResult { Settings = settings });

        var result = await CreateController()
            .UpdateSettings(
                new UpdateVoiceClipSettingsRequest
                {
                    Phrases = ["фраза"],
                    Language = "en",
                    CooldownSeconds = 0,
                    Sensitivity = 100,
                },
                TestContext.Current.CancellationToken
            );

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(settings, ok.Value);
    }

    [Fact]
    public async Task TriggerCooldownBlockedReturnsConflictWithContractFields()
    {
        _service
            .Setup(service =>
                service.TriggerAsync(
                    It.IsAny<TriggerVoiceClipRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                new VoiceClipTriggerOutcome
                {
                    CooldownBlocked = true,
                    Error = "Кулдаун ещё не истёк.",
                    CooldownRemainingSeconds = 42,
                }
            );

        var result = await CreateController()
            .Trigger(
                new TriggerVoiceClipRequest { Phrase = "фраза", Source = "auto" },
                TestContext.Current.CancellationToken
            );

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        Assert.Equal(409, conflict.StatusCode);
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(conflict.Value, WebJson));
        Assert.Equal("cooldown", document.RootElement.GetProperty("error").GetString());
        Assert.Equal(42, document.RootElement.GetProperty("cooldownRemainingSeconds").GetInt32());
        Assert.Equal(
            "Кулдаун ещё не истёк.",
            document.RootElement.GetProperty("message").GetString()
        );
    }

    [Fact]
    public async Task TriggerSuccessReturnsEntryAndRemainingCooldown()
    {
        var entry = new VoiceClipHistoryEntryDto
        {
            Id = Guid.NewGuid(),
            Phrase = "фраза",
            Source = "auto",
            Status = "creating",
            TwitchClipId = "clip-1",
        };
        _service
            .Setup(service =>
                service.TriggerAsync(
                    It.IsAny<TriggerVoiceClipRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                new VoiceClipTriggerOutcome { Entry = entry, CooldownRemainingSeconds = 60 }
            );

        var result = await CreateController()
            .Trigger(
                new TriggerVoiceClipRequest { Phrase = "фраза", Source = "auto" },
                TestContext.Current.CancellationToken
            );

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<VoiceClipTriggerResponse>(ok.Value);
        Assert.Same(entry, response.Entry);
        Assert.Equal(60, response.CooldownRemainingSeconds);
    }

    [Fact]
    public async Task TriggerValidationErrorReturnsBadRequestWithErrorField()
    {
        _service
            .Setup(service =>
                service.TriggerAsync(
                    It.IsAny<TriggerVoiceClipRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new VoiceClipTriggerOutcome { Error = "Фраза не может быть пустой." });

        var result = await CreateController()
            .Trigger(
                new TriggerVoiceClipRequest { Phrase = "", Source = "manual" },
                TestContext.Current.CancellationToken
            );

        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.Equal(400, badRequest.StatusCode);
        Assert.Equal("Фраза не может быть пустой.", JsonProperty(badRequest.Value, "error"));
    }

    [Fact]
    public async Task GetHistoryEntryMissingReturnsNotFoundWithErrorField()
    {
        _service
            .Setup(service =>
                service.GetHistoryEntryAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync((VoiceClipHistoryEntryDto?)null);

        var result = await CreateController()
            .GetHistoryEntry(Guid.NewGuid(), TestContext.Current.CancellationToken);

        var notFound = Assert.IsType<NotFoundObjectResult>(result.Result);
        Assert.Equal(404, notFound.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(JsonProperty(notFound.Value, "error")));
    }

    [Fact]
    public async Task GetHistoryEntryReturnsOkEntry()
    {
        var entry = new VoiceClipHistoryEntryDto
        {
            Id = Guid.NewGuid(),
            Phrase = "фраза",
            Source = "manual",
            Status = "ready",
            ClipUrl = "https://clips.twitch.tv/ReadyClip",
        };
        _service
            .Setup(service => service.GetHistoryEntryAsync(entry.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);

        var result = await CreateController()
            .GetHistoryEntry(entry.Id, TestContext.Current.CancellationToken);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(entry, ok.Value);
    }

    [Fact]
    public async Task ResetCooldownReturnsSettingsDto()
    {
        var settings = new VoiceClipSettingsDto { CooldownSeconds = 60 };
        _service
            .Setup(service => service.ResetCooldownAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(settings);

        var result = await CreateController().ResetCooldown(TestContext.Current.CancellationToken);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(settings, ok.Value);
    }

    [Fact]
    public async Task GetHistoryReturnsOkArray()
    {
        var entries = new[]
        {
            new VoiceClipHistoryEntryDto
            {
                Id = Guid.NewGuid(),
                Phrase = "фраза",
                Source = "auto",
                Status = "creating",
            },
        };
        _service
            .Setup(service => service.GetHistoryAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entries);

        var result = await CreateController().GetHistory(10, TestContext.Current.CancellationToken);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(entries, ok.Value);
    }

    [Fact]
    public void DtosSerializeWithCamelCaseContractNames()
    {
        var settings = new VoiceClipSettingsDto
        {
            Phrases = ["фраза"],
            Language = "ru",
            CooldownSeconds = 60,
            Sensitivity = 50,
            LastAutoTriggeredAtUtc = "2026-01-01T12:00:00.0000000Z",
            CooldownRemainingSeconds = 30,
            NotifyTwitchChat = true,
            NotifyTelegram = false,
            TwitchNotificationTemplate = "Twitch {phrase}",
            TelegramNotificationTemplate = "Telegram {phrase}",
        };
        using var settingsDocument = JsonDocument.Parse(
            JsonSerializer.Serialize(settings, WebJson)
        );
        var settingsRoot = settingsDocument.RootElement;
        Assert.Equal("фраза", settingsRoot.GetProperty("phrases")[0].GetString());
        Assert.Equal("ru", settingsRoot.GetProperty("language").GetString());
        Assert.Equal(60, settingsRoot.GetProperty("cooldownSeconds").GetInt32());
        Assert.Equal(50, settingsRoot.GetProperty("sensitivity").GetInt32());
        Assert.Equal(
            "2026-01-01T12:00:00.0000000Z",
            settingsRoot.GetProperty("lastAutoTriggeredAtUtc").GetString()
        );
        Assert.Equal(30, settingsRoot.GetProperty("cooldownRemainingSeconds").GetInt32());
        Assert.True(settingsRoot.GetProperty("notifyTwitchChat").GetBoolean());
        Assert.False(settingsRoot.GetProperty("notifyTelegram").GetBoolean());
        Assert.Equal(
            "Twitch {phrase}",
            settingsRoot.GetProperty("twitchNotificationTemplate").GetString()
        );
        Assert.Equal(
            "Telegram {phrase}",
            settingsRoot.GetProperty("telegramNotificationTemplate").GetString()
        );

        var entry = new VoiceClipHistoryEntryDto
        {
            Id = Guid.NewGuid(),
            CreatedAtUtc = "2026-01-01T12:00:00.0000000Z",
            Phrase = "фраза",
            Source = "auto",
            Status = "creating",
            TwitchClipId = "clip-1",
            EditUrl = "https://clips.twitch.tv/edit/clip-1",
            ClipUrl = null,
            Error = null,
        };
        using var entryDocument = JsonDocument.Parse(JsonSerializer.Serialize(entry, WebJson));
        var entryRoot = entryDocument.RootElement;
        Assert.Equal("фраза", entryRoot.GetProperty("phrase").GetString());
        Assert.Equal("auto", entryRoot.GetProperty("source").GetString());
        Assert.Equal("creating", entryRoot.GetProperty("status").GetString());
        Assert.Equal("clip-1", entryRoot.GetProperty("twitchClipId").GetString());
        Assert.Equal(
            "https://clips.twitch.tv/edit/clip-1",
            entryRoot.GetProperty("editUrl").GetString()
        );
        Assert.Equal(JsonValueKind.Null, entryRoot.GetProperty("clipUrl").ValueKind);
        Assert.Equal(JsonValueKind.Null, entryRoot.GetProperty("error").ValueKind);
    }

    [Fact]
    public async Task TestNotificationReturnsOkResponseWithPerChannelResults()
    {
        var response = new VoiceClipNotificationTestResponse
        {
            Results =
            [
                new VoiceClipNotificationTestResult
                {
                    Channel = "twitch",
                    Success = false,
                    Message = "Twitch чат не подключён.",
                },
                new VoiceClipNotificationTestResult
                {
                    Channel = "telegram",
                    Success = true,
                    Message = "Отправлено администраторам: 2",
                },
            ],
        };
        var request = new TestVoiceClipNotificationRequest
        {
            NotifyTwitchChat = true,
            NotifyTelegram = true,
            TwitchNotificationTemplate = "{phrase}",
            TelegramNotificationTemplate = "<b>{phrase}</b>",
        };
        _service
            .Setup(service =>
                service.SendTestNotificationAsync(request, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(new VoiceClipNotificationTestOutcome { Response = response });

        var result = await CreateController()
            .TestNotification(request, TestContext.Current.CancellationToken);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(200, ok.StatusCode);
        Assert.Same(response, ok.Value);
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(ok.Value, WebJson));
        var results = document.RootElement.GetProperty("results");
        Assert.Equal(2, results.GetArrayLength());
        Assert.Equal("twitch", results[0].GetProperty("channel").GetString());
        Assert.False(results[0].GetProperty("success").GetBoolean());
        Assert.Equal("Twitch чат не подключён.", results[0].GetProperty("message").GetString());
        Assert.Equal("telegram", results[1].GetProperty("channel").GetString());
        Assert.True(results[1].GetProperty("success").GetBoolean());
        Assert.Equal(
            "Отправлено администраторам: 2",
            results[1].GetProperty("message").GetString()
        );
    }

    [Fact]
    public async Task TestNotificationValidationErrorReturnsBadRequestWithErrorField()
    {
        _service
            .Setup(service =>
                service.SendTestNotificationAsync(
                    It.IsAny<TestVoiceClipNotificationRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                new VoiceClipNotificationTestOutcome
                {
                    Error = "Включите хотя бы один канал уведомлений.",
                }
            );

        var result = await CreateController()
            .TestNotification(
                new TestVoiceClipNotificationRequest(),
                TestContext.Current.CancellationToken
            );

        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.Equal(400, badRequest.StatusCode);
        Assert.Equal(
            "Включите хотя бы один канал уведомлений.",
            JsonProperty(badRequest.Value, "error")
        );
    }

    [Fact]
    public async Task TestNotificationNullOutcomeReturnsInternalServerError()
    {
        _service
            .Setup(service =>
                service.SendTestNotificationAsync(
                    It.IsAny<TestVoiceClipNotificationRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((VoiceClipNotificationTestOutcome)null!);

        var result = await CreateController()
            .TestNotification(
                new TestVoiceClipNotificationRequest(),
                TestContext.Current.CancellationToken
            );

        var error = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, error.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(JsonProperty(error.Value, "error")));
    }

    [Fact]
    public async Task TestNotificationUnexpectedExceptionReturnsInternalServerError()
    {
        _service
            .Setup(service =>
                service.SendTestNotificationAsync(
                    It.IsAny<TestVoiceClipNotificationRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new InvalidOperationException("boom"));

        var result = await CreateController()
            .TestNotification(
                new TestVoiceClipNotificationRequest(),
                TestContext.Current.CancellationToken
            );

        var error = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, error.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(JsonProperty(error.Value, "error")));
    }

    [Fact]
    public async Task UpdateSettingsPassesNotificationFieldsToService()
    {
        UpdateVoiceClipSettingsRequest? captured = null;
        _service
            .Setup(service =>
                service.UpdateSettingsAsync(
                    It.IsAny<UpdateVoiceClipSettingsRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Callback<UpdateVoiceClipSettingsRequest, CancellationToken>(
                (request, _) => captured = request
            )
            .ReturnsAsync(
                new VoiceClipSettingsUpdateResult
                {
                    Settings = new VoiceClipSettingsDto
                    {
                        Phrases = [],
                        Language = "ru",
                        CooldownSeconds = 60,
                        Sensitivity = 50,
                    },
                }
            );
        var request = new UpdateVoiceClipSettingsRequest
        {
            Phrases = [],
            Language = "ru",
            CooldownSeconds = 60,
            Sensitivity = 50,
            NotifyTwitchChat = true,
            NotifyTelegram = true,
            TwitchNotificationTemplate = "Twitch {phrase}",
            TelegramNotificationTemplate = "Telegram {phrase}",
        };

        var result = await CreateController()
            .UpdateSettings(request, TestContext.Current.CancellationToken);

        Assert.IsType<OkObjectResult>(result.Result);
        Assert.NotNull(captured);
        Assert.True(captured.NotifyTwitchChat);
        Assert.True(captured.NotifyTelegram);
        Assert.Equal("Twitch {phrase}", captured.TwitchNotificationTemplate);
        Assert.Equal("Telegram {phrase}", captured.TelegramNotificationTemplate);
    }

    private VoiceClipsController CreateController() =>
        new(_service.Object, NullLogger<VoiceClipsController>.Instance);

    private static string? JsonProperty(object? value, string propertyName)
    {
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(value, WebJson));
        return document.RootElement.GetProperty(propertyName).GetString();
    }
}
