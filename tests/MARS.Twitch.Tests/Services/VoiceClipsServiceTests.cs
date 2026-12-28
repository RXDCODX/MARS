using MARS.Shared.Constants.Twitch;
using MARS.Shared.Kernel.Observability;
using MARS.Twitch.Application.Models;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Services.VoiceClips;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Twitch.Tests.Services;

public class VoiceClipsServiceTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly TwitchTestDbContextFactory _factory = new();
    private readonly FakeTimeProvider _time = new(Start);
    private readonly FakeTwitchClipsApi _clips = new();
    private readonly Mock<IBusinessActivityLogger> _activity = new();
    private readonly VoiceClipsService _service;

    public VoiceClipsServiceTests()
    {
        _service = new VoiceClipsService(
            _factory,
            _clips,
            Mock.Of<IVoiceClipNotificationSender>(),
            _time,
            _activity.Object,
            NullLogger<VoiceClipsService>.Instance
        );
    }

    [Fact]
    public async Task MissingSettingsReturnDefaultsAndCreateSingleRow()
    {
        var settings = await _service.GetSettingsAsync(TestContext.Current.CancellationToken);

        Assert.Empty(settings.Phrases);
        Assert.Equal("ru", settings.Language);
        Assert.Equal(60, settings.CooldownSeconds);
        Assert.Equal(50, settings.Sensitivity);
        Assert.Null(settings.LastAutoTriggeredAtUtc);
        Assert.Equal(0, settings.CooldownRemainingSeconds);

        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        Assert.Equal(
            1,
            await db.VoiceClipSettings.CountAsync(TestContext.Current.CancellationToken)
        );
    }

    [Fact]
    public async Task SettingsUpdateNormalizesPhrasesAndPersists()
    {
        var result = await _service.UpdateSettingsAsync(
            new UpdateVoiceClipSettingsRequest
            {
                Phrases = ["  Привет  ", "", "   ", "привет", "Пока", "  Мир  "],
                Language = " EN ",
                CooldownSeconds = 0,
                Sensitivity = 100,
            },
            TestContext.Current.CancellationToken
        );

        Assert.Null(result.Error);
        Assert.NotNull(result.Settings);
        Assert.Equal(["Привет", "Пока", "Мир"], result.Settings.Phrases);
        Assert.Equal("en", result.Settings.Language);
        Assert.Equal(0, result.Settings.CooldownSeconds);
        Assert.Equal(100, result.Settings.Sensitivity);

        var reloaded = await _service.GetSettingsAsync(TestContext.Current.CancellationToken);
        Assert.Equal(["Привет", "Пока", "Мир"], reloaded.Phrases);
        Assert.Equal("en", reloaded.Language);
        Assert.Equal(0, reloaded.CooldownSeconds);
        Assert.Equal(100, reloaded.Sensitivity);
        Assert.Equal(0, reloaded.CooldownRemainingSeconds);
    }

    [Theory]
    [InlineData("de", 60, 50)]
    [InlineData("ru", -1, 50)]
    [InlineData("ru", 3601, 50)]
    [InlineData("ru", 60, -1)]
    [InlineData("ru", 60, 101)]
    public async Task SettingsUpdateRejectsInvalidScalarValues(
        string language,
        int cooldownSeconds,
        int sensitivity
    )
    {
        var result = await _service.UpdateSettingsAsync(
            new UpdateVoiceClipSettingsRequest
            {
                Phrases = ["фраза"],
                Language = language,
                CooldownSeconds = cooldownSeconds,
                Sensitivity = sensitivity,
            },
            TestContext.Current.CancellationToken
        );

        Assert.NotNull(result.Error);
        Assert.Null(result.Settings);
    }

    [Fact]
    public async Task SettingsUpdateRejectsMissingScalarsAndInvalidPhrases()
    {
        var missingScalars = await _service.UpdateSettingsAsync(
            new UpdateVoiceClipSettingsRequest { Phrases = ["фраза"], Language = "ru" },
            TestContext.Current.CancellationToken
        );
        Assert.NotNull(missingScalars.Error);
        Assert.Null(missingScalars.Settings);

        var tooLongPhrase = await _service.UpdateSettingsAsync(
            new UpdateVoiceClipSettingsRequest
            {
                Phrases = [new string('а', 201)],
                Language = "ru",
                CooldownSeconds = 60,
                Sensitivity = 50,
            },
            TestContext.Current.CancellationToken
        );
        Assert.NotNull(tooLongPhrase.Error);
        Assert.Null(tooLongPhrase.Settings);

        var tooManyPhrases = await _service.UpdateSettingsAsync(
            new UpdateVoiceClipSettingsRequest
            {
                Phrases = Enumerable.Range(0, 51).Select(index => $"фраза {index}").ToArray(),
                Language = "ru",
                CooldownSeconds = 60,
                Sensitivity = 50,
            },
            TestContext.Current.CancellationToken
        );
        Assert.NotNull(tooManyPhrases.Error);
        Assert.Null(tooManyPhrases.Settings);

        var phraseAtLimit = await _service.UpdateSettingsAsync(
            new UpdateVoiceClipSettingsRequest
            {
                Phrases =
                [
                    new string('б', 200),
                    .. Enumerable.Range(1, 49).Select(index => $"фраза {index}"),
                ],
                Language = "ru",
                CooldownSeconds = 3600,
                Sensitivity = 0,
            },
            TestContext.Current.CancellationToken
        );
        Assert.Null(phraseAtLimit.Error);
        Assert.Equal(50, phraseAtLimit.Settings!.Phrases.Length);
    }

    [Fact]
    public async Task AutoTriggerIsAllowedThenBlockedBySharedCooldownAndResetUnblocks()
    {
        await ConfigureAsync(
            phrases: ["клип"],
            cooldownSeconds: 60,
            cancellationToken: TestContext.Current.CancellationToken
        );

        var first = await _service.TriggerAsync(
            new TriggerVoiceClipRequest { Phrase = "  клип  ", Source = "auto" },
            TestContext.Current.CancellationToken
        );

        Assert.Null(first.Error);
        Assert.False(first.CooldownBlocked);
        Assert.NotNull(first.Entry);
        Assert.Equal("creating", first.Entry.Status);
        Assert.Equal("clip-1", first.Entry.TwitchClipId);
        Assert.Equal("https://clips.twitch.tv/edit/clip-1", first.Entry.EditUrl);
        Assert.Equal(60, first.CooldownRemainingSeconds);
        Assert.Equal(["клип"], _clips.CreatedTitles);

        var blocked = await _service.TriggerAsync(
            new TriggerVoiceClipRequest { Phrase = "КЛИП", Source = "auto" },
            TestContext.Current.CancellationToken
        );

        Assert.True(blocked.CooldownBlocked);
        Assert.Null(blocked.Entry);
        Assert.Equal(60, blocked.CooldownRemainingSeconds);
        Assert.Single(_clips.CreatedTitles);

        _time.Advance(TimeSpan.FromSeconds(59));
        var stillBlocked = await _service.TriggerAsync(
            new TriggerVoiceClipRequest { Phrase = "клип", Source = "auto" },
            TestContext.Current.CancellationToken
        );
        Assert.True(stillBlocked.CooldownBlocked);
        Assert.Equal(1, stillBlocked.CooldownRemainingSeconds);

        _time.Advance(TimeSpan.FromSeconds(1));
        var second = await _service.TriggerAsync(
            new TriggerVoiceClipRequest { Phrase = "клип", Source = "auto" },
            TestContext.Current.CancellationToken
        );
        Assert.Null(second.Error);
        Assert.NotNull(second.Entry);
        Assert.Equal(2, _clips.CreatedTitles.Count);

        var reset = await _service.ResetCooldownAsync(TestContext.Current.CancellationToken);
        Assert.Null(reset.LastAutoTriggeredAtUtc);
        Assert.Equal(0, reset.CooldownRemainingSeconds);

        var afterReset = await _service.TriggerAsync(
            new TriggerVoiceClipRequest { Phrase = "клип", Source = "auto" },
            TestContext.Current.CancellationToken
        );
        Assert.Null(afterReset.Error);
        Assert.False(afterReset.CooldownBlocked);
        Assert.Equal(3, _clips.CreatedTitles.Count);

        var history = await _service.GetHistoryAsync(50, TestContext.Current.CancellationToken);
        Assert.Equal(3, history.Count);
    }

    [Fact]
    public async Task ManualTriggerBypassesCooldownWithoutConsumingIt()
    {
        await ConfigureAsync(
            phrases: ["клип"],
            cooldownSeconds: 60,
            cancellationToken: TestContext.Current.CancellationToken
        );

        var auto = await _service.TriggerAsync(
            new TriggerVoiceClipRequest { Phrase = "клип", Source = "auto" },
            TestContext.Current.CancellationToken
        );
        Assert.Null(auto.Error);

        _time.Advance(TimeSpan.FromSeconds(10));
        var manual = await _service.TriggerAsync(
            new TriggerVoiceClipRequest { Phrase = "  ручная фраза  ", Source = "manual" },
            TestContext.Current.CancellationToken
        );

        Assert.Null(manual.Error);
        Assert.False(manual.CooldownBlocked);
        Assert.NotNull(manual.Entry);
        Assert.Equal("manual", manual.Entry.Source);
        Assert.Equal("ручная фраза", manual.Entry.Phrase);
        Assert.Equal(50, manual.CooldownRemainingSeconds);

        var settings = await _service.GetSettingsAsync(TestContext.Current.CancellationToken);
        Assert.Equal("2026-01-01T12:00:00.0000000Z", settings.LastAutoTriggeredAtUtc);
        Assert.Equal(50, settings.CooldownRemainingSeconds);

        _time.Advance(TimeSpan.FromSeconds(50));
        var autoAfterCooldown = await _service.TriggerAsync(
            new TriggerVoiceClipRequest { Phrase = "клип", Source = "auto" },
            TestContext.Current.CancellationToken
        );
        Assert.Null(autoAfterCooldown.Error);
        Assert.False(autoAfterCooldown.CooldownBlocked);
    }

    [Fact]
    public async Task AutoTriggerRejectsUnconfiguredPhraseWithoutConsumingCooldown()
    {
        await ConfigureAsync(
            phrases: ["настроенная"],
            cooldownSeconds: 60,
            cancellationToken: TestContext.Current.CancellationToken
        );

        var rejected = await _service.TriggerAsync(
            new TriggerVoiceClipRequest { Phrase = "другая", Source = "auto" },
            TestContext.Current.CancellationToken
        );

        Assert.NotNull(rejected.Error);
        Assert.Null(rejected.Entry);
        Assert.False(rejected.CooldownBlocked);
        Assert.Empty(_clips.CreatedTitles);

        var settings = await _service.GetSettingsAsync(TestContext.Current.CancellationToken);
        Assert.Null(settings.LastAutoTriggeredAtUtc);
        Assert.Empty(await _service.GetHistoryAsync(50, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ManualTriggerRejectsEmptyPhraseAndUnknownSource()
    {
        var empty = await _service.TriggerAsync(
            new TriggerVoiceClipRequest { Phrase = "   ", Source = "manual" },
            TestContext.Current.CancellationToken
        );
        Assert.NotNull(empty.Error);
        Assert.Null(empty.Entry);

        var unknown = await _service.TriggerAsync(
            new TriggerVoiceClipRequest { Phrase = "фраза", Source = "other" },
            TestContext.Current.CancellationToken
        );
        Assert.NotNull(unknown.Error);
        Assert.Null(unknown.Entry);
        Assert.Empty(_clips.CreatedTitles);
        Assert.Empty(await _service.GetHistoryAsync(50, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task CreateClipFailureRecordsFailedEntryAndConsumesAutoCooldown()
    {
        await ConfigureAsync(
            phrases: ["фраза"],
            cooldownSeconds: 30,
            cancellationToken: TestContext.Current.CancellationToken
        );
        _clips.CreateHandler = (_, _) =>
            throw new InvalidOperationException("Twitch Create Clip вернул HTTP 503.");

        var failed = await _service.TriggerAsync(
            new TriggerVoiceClipRequest { Phrase = "фраза", Source = "auto" },
            TestContext.Current.CancellationToken
        );

        Assert.Null(failed.Error);
        Assert.False(failed.CooldownBlocked);
        Assert.NotNull(failed.Entry);
        Assert.Equal("failed", failed.Entry.Status);
        Assert.Contains("503", failed.Entry.Error);
        Assert.Null(failed.Entry.TwitchClipId);
        Assert.Equal(30, failed.CooldownRemainingSeconds);

        var blocked = await _service.TriggerAsync(
            new TriggerVoiceClipRequest { Phrase = "фраза", Source = "auto" },
            TestContext.Current.CancellationToken
        );
        Assert.True(blocked.CooldownBlocked);
        Assert.Equal(30, blocked.CooldownRemainingSeconds);
        Assert.Single(_clips.CreatedTitles);

        var history = await _service.GetHistoryAsync(50, TestContext.Current.CancellationToken);
        var entry = Assert.Single(history);
        Assert.Equal("failed", entry.Status);
        Assert.Equal(
            30,
            (
                await _service.GetSettingsAsync(TestContext.Current.CancellationToken)
            ).CooldownRemainingSeconds
        );

        _activity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(activity =>
                        activity.Category == "voice-clips"
                        && activity.Action == "clip-create-failed"
                        && activity.Outcome == BusinessActivityOutcome.Failed
                    ),
                    It.IsAny<Exception>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task CreateClipFailureSanitizesTokens()
    {
        _clips.CreateHandler = (_, _) =>
            throw new InvalidOperationException(
                "failed Bearer super-secret-token access_token=refresh-secret"
            );

        var result = await _service.TriggerAsync(
            new TriggerVoiceClipRequest { Phrase = "фраза", Source = "manual" },
            TestContext.Current.CancellationToken
        );

        Assert.NotNull(result.Entry);
        Assert.Equal("failed", result.Entry.Status);
        Assert.DoesNotContain("super-secret-token", result.Entry.Error);
        Assert.DoesNotContain("refresh-secret", result.Entry.Error);
        Assert.Contains("[redacted]", result.Entry.Error);
    }

    [Fact]
    public async Task TriggerTrimsPhraseAndTruncatesClipTitleTo140Characters()
    {
        var phrase = new string('я', 200);

        var result = await _service.TriggerAsync(
            new TriggerVoiceClipRequest { Phrase = $"  {phrase}  ", Source = "manual" },
            TestContext.Current.CancellationToken
        );

        Assert.Null(result.Error);
        Assert.Equal(phrase, result.Entry!.Phrase);
        var title = Assert.Single(_clips.CreatedTitles);
        Assert.Equal(140, title.Length);
        Assert.Equal(phrase[..140], title);
    }

    [Fact]
    public async Task HistoryKeepsLast100AndGetHistoryClampsLimit()
    {
        var ct = TestContext.Current.CancellationToken;
        var oldestId = Guid.NewGuid();
        await using (var db = await _factory.CreateDbContextAsync(ct))
        {
            for (var index = 0; index < 100; index++)
            {
                db.VoiceClipHistoryEntries.Add(
                    new VoiceClipHistoryEntry
                    {
                        Id = index == 0 ? oldestId : Guid.NewGuid(),
                        CreatedAtUtc = Start.UtcDateTime.AddSeconds(index),
                        Phrase = $"старая {index}",
                        Source = VoiceClipConstants.SourceManual,
                        Status = VoiceClipConstants.StatusReady,
                        NotificationProcessedAtUtc = Start.UtcDateTime,
                    }
                );
            }

            await db.SaveChangesAsync(ct);
        }

        _time.Advance(TimeSpan.FromSeconds(500));
        var created = await _service.TriggerAsync(
            new TriggerVoiceClipRequest { Phrase = "новая", Source = "manual" },
            ct
        );
        Assert.NotNull(created.Entry);

        await using (var db = await _factory.CreateDbContextAsync(ct))
        {
            Assert.Equal(100, await db.VoiceClipHistoryEntries.CountAsync(ct));
            Assert.False(
                await db.VoiceClipHistoryEntries.AnyAsync(entry => entry.Id == oldestId, ct)
            );
        }

        var defaultHistory = await _service.GetHistoryAsync(null, ct);
        Assert.Equal(50, defaultHistory.Count);
        Assert.Equal("новая", defaultHistory[0].Phrase);
        Assert.Equal("старая 99", defaultHistory[1].Phrase);

        Assert.Single(await _service.GetHistoryAsync(0, ct));
        Assert.Single(await _service.GetHistoryAsync(-5, ct));
        Assert.Equal(50, (await _service.GetHistoryAsync(500, ct)).Count);
        Assert.Equal(7, (await _service.GetHistoryAsync(7, ct)).Count);
    }

    [Fact]
    public async Task PruneKeepsPendingEntriesOlderThanLast100AndDeletesProcessed()
    {
        var ct = TestContext.Current.CancellationToken;
        var pendingOldId = Guid.NewGuid();
        var processedOldId = Guid.NewGuid();
        var processedBoundaryId = Guid.NewGuid();
        await using (var db = await _factory.CreateDbContextAsync(ct))
        {
            db.VoiceClipHistoryEntries.AddRange(
                new VoiceClipHistoryEntry
                {
                    Id = pendingOldId,
                    CreatedAtUtc = Start.UtcDateTime.AddSeconds(-200),
                    Phrase = "pending старая",
                    Source = VoiceClipConstants.SourceManual,
                    Status = VoiceClipConstants.StatusFailed,
                },
                new VoiceClipHistoryEntry
                {
                    Id = processedOldId,
                    CreatedAtUtc = Start.UtcDateTime.AddSeconds(-199),
                    Phrase = "обработанная старая",
                    Source = VoiceClipConstants.SourceManual,
                    Status = VoiceClipConstants.StatusFailed,
                    NotificationProcessedAtUtc = Start.UtcDateTime,
                }
            );
            for (var index = 0; index < VoiceClipConstants.MaxStoredHistoryEntries; index++)
            {
                db.VoiceClipHistoryEntries.Add(
                    new VoiceClipHistoryEntry
                    {
                        Id = index == 0 ? processedBoundaryId : Guid.NewGuid(),
                        CreatedAtUtc = Start.UtcDateTime.AddSeconds(-100 + index),
                        Phrase = $"обработанная {index}",
                        Source = VoiceClipConstants.SourceManual,
                        Status = VoiceClipConstants.StatusReady,
                        NotificationProcessedAtUtc = Start.UtcDateTime,
                    }
                );
            }

            await db.SaveChangesAsync(ct);
        }

        var created = await _service.TriggerAsync(
            new TriggerVoiceClipRequest { Phrase = "новая", Source = "manual" },
            ct
        );

        Assert.NotNull(created.Entry);
        await using var verifyDb = await _factory.CreateDbContextAsync(ct);
        Assert.True(
            await verifyDb.VoiceClipHistoryEntries.AnyAsync(entry => entry.Id == pendingOldId, ct)
        );
        Assert.False(
            await verifyDb.VoiceClipHistoryEntries.AnyAsync(entry => entry.Id == processedOldId, ct)
        );
        Assert.False(
            await verifyDb.VoiceClipHistoryEntries.AnyAsync(
                entry => entry.Id == processedBoundaryId,
                ct
            )
        );
        Assert.Equal(
            VoiceClipConstants.MaxStoredHistoryEntries + 1,
            await verifyDb.VoiceClipHistoryEntries.CountAsync(ct)
        );
    }

    [Fact]
    public async Task PollingCreatingEntryFetchesClipUrlAndMarksReady()
    {
        var ct = TestContext.Current.CancellationToken;
        _clips.GetUrlHandler = (_, _) => Task.FromResult<string?>(null);
        var created = await _service.TriggerAsync(
            new TriggerVoiceClipRequest { Phrase = "фраза", Source = "manual" },
            ct
        );
        var id = created.Entry!.Id;

        var stillCreating = await _service.GetHistoryEntryAsync(id, ct);
        Assert.NotNull(stillCreating);
        Assert.Equal("creating", stillCreating.Status);
        Assert.Null(stillCreating.ClipUrl);
        Assert.Equal(["clip-1"], _clips.RequestedClipIds);

        _clips.GetUrlHandler = (_, _) =>
            Task.FromResult<string?>("https://clips.twitch.tv/ReadyClip");
        var ready = await _service.GetHistoryEntryAsync(id, ct);

        Assert.NotNull(ready);
        Assert.Equal("ready", ready.Status);
        Assert.Equal("https://clips.twitch.tv/ReadyClip", ready.ClipUrl);
        Assert.Equal("clip-1", ready.TwitchClipId);
        Assert.Equal("https://clips.twitch.tv/edit/clip-1", ready.EditUrl);

        var secondRead = await _service.GetHistoryEntryAsync(id, ct);
        Assert.Equal("ready", secondRead!.Status);
        Assert.Equal(2, _clips.RequestedClipIds.Count);
    }

    [Fact]
    public async Task PollingErrorLeavesEntryCreatingAndRetriesLater()
    {
        var ct = TestContext.Current.CancellationToken;
        var created = await _service.TriggerAsync(
            new TriggerVoiceClipRequest { Phrase = "фраза", Source = "manual" },
            ct
        );
        var id = created.Entry!.Id;

        _clips.GetUrlHandler = (_, _) => throw new InvalidOperationException("Twitch недоступен");
        var afterError = await _service.GetHistoryEntryAsync(id, ct);

        Assert.NotNull(afterError);
        Assert.Equal("creating", afterError.Status);
        Assert.Null(afterError.ClipUrl);
        Assert.Null(afterError.Error);

        _clips.GetUrlHandler = (_, _) =>
            Task.FromResult<string?>("https://clips.twitch.tv/Recovered");
        var recovered = await _service.GetHistoryEntryAsync(id, ct);

        Assert.Equal("ready", recovered!.Status);
        Assert.Equal("https://clips.twitch.tv/Recovered", recovered.ClipUrl);
        Assert.Equal(["clip-1", "clip-1"], _clips.RequestedClipIds);
    }

    [Fact]
    public async Task CancellationDuringCreateClipMarksEntryFailedAndRethrows()
    {
        var ct = TestContext.Current.CancellationToken;
        await ConfigureAsync(phrases: ["фраза"], cooldownSeconds: 30, cancellationToken: ct);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _clips.CreateHandler = (_, token) =>
        {
            cts.Cancel();
            return Task.FromCanceled<TwitchCreatedClip>(token);
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _service.TriggerAsync(
                new TriggerVoiceClipRequest { Phrase = "фраза", Source = "auto" },
                cts.Token
            )
        );

        var history = await _service.GetHistoryAsync(50, ct);
        var entry = Assert.Single(history);
        Assert.Equal("failed", entry.Status);
        Assert.Null(entry.TwitchClipId);
        Assert.Equal("Создание клипа отменено.", entry.Error);

        var settings = await _service.GetSettingsAsync(ct);
        Assert.Equal("2026-01-01T12:00:00.0000000Z", settings.LastAutoTriggeredAtUtc);
        Assert.Equal(30, settings.CooldownRemainingSeconds);

        _activity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(activity =>
                        activity.Action == "clip-create-failed"
                        && activity.Outcome == BusinessActivityOutcome.Failed
                    ),
                    It.IsAny<Exception>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task CancellationAfterCreateClipResponseKeepsClipIdAndRethrows()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _clips.CreateHandler = (_, _) =>
        {
            cts.Cancel();
            return Task.FromResult(
                new TwitchCreatedClip
                {
                    Id = "clip-late",
                    EditUrl = "https://clips.twitch.tv/edit/clip-late",
                }
            );
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _service.TriggerAsync(
                new TriggerVoiceClipRequest { Phrase = "фраза", Source = "manual" },
                cts.Token
            )
        );

        var history = await _service.GetHistoryAsync(50, ct);
        var entry = Assert.Single(history);
        Assert.Equal("creating", entry.Status);
        Assert.Equal("clip-late", entry.TwitchClipId);
        Assert.Equal("https://clips.twitch.tv/edit/clip-late", entry.EditUrl);
        Assert.Null(entry.Error);

        var ready = await _service.GetHistoryEntryAsync(entry.Id, ct);
        Assert.NotNull(ready);
        Assert.Equal("ready", ready.Status);
        Assert.Equal("clip-late", ready.TwitchClipId);
        Assert.Equal("https://clips.twitch.tv/ReadyClip", ready.ClipUrl);
    }

    [Fact]
    public async Task PruneFailureDoesNotBlockClipCreation()
    {
        var ct = TestContext.Current.CancellationToken;
        await using (var db = await _factory.CreateDbContextAsync(ct))
        {
            await db.Database.ExecuteSqlAsync(
                $"""
                CREATE FUNCTION twitch.test_fail_prune() RETURNS trigger AS $$
                BEGIN
                    RAISE EXCEPTION 'prune failed';
                END;
                $$ LANGUAGE plpgsql
                """,
                ct
            );
            await db.Database.ExecuteSqlAsync(
                $"""
                CREATE TRIGGER test_fail_prune
                BEFORE DELETE ON twitch."VoiceClipHistoryEntries"
                FOR EACH STATEMENT EXECUTE FUNCTION twitch.test_fail_prune()
                """,
                ct
            );
        }

        var result = await _service.TriggerAsync(
            new TriggerVoiceClipRequest { Phrase = "фраза", Source = "manual" },
            ct
        );

        Assert.Null(result.Error);
        Assert.NotNull(result.Entry);
        Assert.Equal("creating", result.Entry.Status);
        Assert.Equal("clip-1", result.Entry.TwitchClipId);
        Assert.Equal("https://clips.twitch.tv/edit/clip-1", result.Entry.EditUrl);
        Assert.Null(result.Entry.Error);
    }

    [Fact]
    public async Task ExpiredCreatingEntryWithoutClipIdBecomesFailed()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = Guid.NewGuid();
        await using (var db = await _factory.CreateDbContextAsync(ct))
        {
            db.VoiceClipHistoryEntries.Add(
                new VoiceClipHistoryEntry
                {
                    Id = id,
                    CreatedAtUtc = Start.UtcDateTime,
                    Phrase = "фраза",
                    Source = VoiceClipConstants.SourceManual,
                    Status = VoiceClipConstants.StatusCreating,
                }
            );
            await db.SaveChangesAsync(ct);
        }

        _time.Advance(TimeSpan.FromSeconds(VoiceClipConstants.ClipCreationTimeoutSeconds - 1));
        var stillCreating = await _service.GetHistoryEntryAsync(id, ct);
        Assert.NotNull(stillCreating);
        Assert.Equal("creating", stillCreating.Status);
        Assert.Null(stillCreating.Error);
        Assert.Empty(_clips.RequestedClipIds);

        _time.Advance(TimeSpan.FromSeconds(1));
        var failed = await _service.GetHistoryEntryAsync(id, ct);
        Assert.NotNull(failed);
        Assert.Equal("failed", failed.Status);
        Assert.Null(failed.TwitchClipId);
        Assert.Equal("Twitch не вернул идентификатор клипа.", failed.Error);
        Assert.Empty(_clips.RequestedClipIds);

        await using var verifyDb = await _factory.CreateDbContextAsync(ct);
        var stored = await verifyDb.VoiceClipHistoryEntries.SingleAsync(
            entry => entry.Id == id,
            ct
        );
        Assert.Equal("failed", stored.Status);
        Assert.Equal("Twitch не вернул идентификатор клипа.", stored.Error);
    }

    [Fact]
    public async Task CreatingEntryWithClipIdExpiresAfterTimeout()
    {
        var ct = TestContext.Current.CancellationToken;
        _clips.GetUrlHandler = (_, _) => Task.FromResult<string?>(null);
        var created = await _service.TriggerAsync(
            new TriggerVoiceClipRequest { Phrase = "фраза", Source = "manual" },
            ct
        );
        var id = created.Entry!.Id;

        _time.Advance(TimeSpan.FromSeconds(VoiceClipConstants.ClipCreationTimeoutSeconds - 1));
        var stillCreating = await _service.GetHistoryEntryAsync(id, ct);
        Assert.NotNull(stillCreating);
        Assert.Equal("creating", stillCreating.Status);
        Assert.Null(stillCreating.Error);

        _time.Advance(TimeSpan.FromSeconds(1));
        var failed = await _service.GetHistoryEntryAsync(id, ct);
        Assert.NotNull(failed);
        Assert.Equal("failed", failed.Status);
        Assert.Equal("clip-1", failed.TwitchClipId);
        Assert.Null(failed.ClipUrl);
        Assert.Equal("Twitch не вернул клип за отведённое время.", failed.Error);

        await using var verifyDb = await _factory.CreateDbContextAsync(ct);
        var stored = await verifyDb.VoiceClipHistoryEntries.SingleAsync(
            entry => entry.Id == id,
            ct
        );
        Assert.Equal("failed", stored.Status);
        Assert.Equal("Twitch не вернул клип за отведённое время.", stored.Error);
    }

    [Fact]
    public async Task GetHistoryExpiresStaleCreatingEntriesWithoutCallingTwitch()
    {
        var ct = TestContext.Current.CancellationToken;
        var staleWithId = Guid.NewGuid();
        var staleWithoutId = Guid.NewGuid();
        var fresh = Guid.NewGuid();
        await using (var db = await _factory.CreateDbContextAsync(ct))
        {
            db.VoiceClipHistoryEntries.AddRange(
                new VoiceClipHistoryEntry
                {
                    Id = staleWithId,
                    CreatedAtUtc = Start.UtcDateTime,
                    Phrase = "старая с id",
                    Source = VoiceClipConstants.SourceManual,
                    Status = VoiceClipConstants.StatusCreating,
                    TwitchClipId = "clip-old",
                    EditUrl = "https://clips.twitch.tv/edit/clip-old",
                },
                new VoiceClipHistoryEntry
                {
                    Id = staleWithoutId,
                    CreatedAtUtc = Start.UtcDateTime,
                    Phrase = "старая без id",
                    Source = VoiceClipConstants.SourceManual,
                    Status = VoiceClipConstants.StatusCreating,
                },
                new VoiceClipHistoryEntry
                {
                    Id = fresh,
                    CreatedAtUtc = Start.UtcDateTime.AddSeconds(90),
                    Phrase = "свежая",
                    Source = VoiceClipConstants.SourceManual,
                    Status = VoiceClipConstants.StatusCreating,
                    TwitchClipId = "clip-new",
                }
            );
            await db.SaveChangesAsync(ct);
        }

        _time.Advance(TimeSpan.FromSeconds(VoiceClipConstants.ClipCreationTimeoutSeconds));

        var history = await _service.GetHistoryAsync(50, ct);

        Assert.Equal(3, history.Count);
        Assert.Contains(
            history,
            entry =>
                entry.Id == staleWithId
                && entry.Status == "failed"
                && entry.Error == "Twitch не вернул клип за отведённое время."
        );
        Assert.Contains(
            history,
            entry =>
                entry.Id == staleWithoutId
                && entry.Status == "failed"
                && entry.Error == "Twitch не вернул идентификатор клипа."
        );
        Assert.Contains(
            history,
            entry =>
                entry.Id == fresh
                && entry.Status == "creating"
                && entry.Error is null
                && entry.TwitchClipId == "clip-new"
        );
        Assert.Empty(_clips.RequestedClipIds);

        await using var verifyDb = await _factory.CreateDbContextAsync(ct);
        var stored = await verifyDb.VoiceClipHistoryEntries.AsNoTracking().ToListAsync(ct);
        Assert.Equal("failed", stored.Single(entry => entry.Id == staleWithId).Status);
        Assert.Equal("failed", stored.Single(entry => entry.Id == staleWithoutId).Status);
        Assert.Equal("creating", stored.Single(entry => entry.Id == fresh).Status);
    }

    [Fact]
    public async Task MissingHistoryEntryReturnsNull()
    {
        Assert.Null(
            await _service.GetHistoryEntryAsync(
                Guid.NewGuid(),
                TestContext.Current.CancellationToken
            )
        );
    }

    private async Task ConfigureAsync(
        string[] phrases,
        int cooldownSeconds,
        CancellationToken cancellationToken
    )
    {
        var result = await _service.UpdateSettingsAsync(
            new UpdateVoiceClipSettingsRequest
            {
                Phrases = phrases,
                Language = "ru",
                CooldownSeconds = cooldownSeconds,
                Sensitivity = 50,
            },
            cancellationToken
        );
        Assert.Null(result.Error);
    }

    public void Dispose() => _factory.Dispose();

    private sealed class FakeTimeProvider(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan delta) => _now = _now.Add(delta);
    }

    private sealed class FakeTwitchClipsApi : ITwitchClipsApi
    {
        private int _createdCounter;

        public List<string> CreatedTitles { get; } = [];
        public List<string> RequestedClipIds { get; } = [];

        public Func<string, CancellationToken, Task<TwitchCreatedClip>>? CreateHandler { get; set; }

        public Func<string, CancellationToken, Task<string?>>? GetUrlHandler { get; set; }

        public Task<TwitchCreatedClip> CreateClipAsync(
            string title,
            CancellationToken cancellationToken
        )
        {
            CreatedTitles.Add(title);
            if (CreateHandler is not null)
            {
                return CreateHandler(title, cancellationToken);
            }

            _createdCounter++;
            return Task.FromResult(
                new TwitchCreatedClip
                {
                    Id = $"clip-{_createdCounter}",
                    EditUrl = $"https://clips.twitch.tv/edit/clip-{_createdCounter}",
                }
            );
        }

        public Task<string?> GetClipUrlAsync(string clipId, CancellationToken cancellationToken)
        {
            RequestedClipIds.Add(clipId);
            return GetUrlHandler is not null
                ? GetUrlHandler(clipId, cancellationToken)
                : Task.FromResult<string?>("https://clips.twitch.tv/ReadyClip");
        }
    }
}
