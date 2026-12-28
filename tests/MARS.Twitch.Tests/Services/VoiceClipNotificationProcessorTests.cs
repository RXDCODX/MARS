using System.Net;
using MARS.Shared.Constants.Twitch;
using MARS.Shared.Kernel.Observability;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Services.VoiceClips;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Twitch.Tests.Services;

public class VoiceClipNotificationProcessorTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly TwitchTestDbContextFactory _factory = new();
    private readonly FakeTimeProvider _time = new(Start);
    private readonly FakeVoiceClipNotificationSender _sender = new();
    private readonly FakeClipsApi _clips = new();
    private readonly Mock<IBusinessActivityLogger> _activity = new();
    private readonly VoiceClipNotificationProcessor _processor;

    public VoiceClipNotificationProcessorTests()
    {
        _processor = new VoiceClipNotificationProcessor(
            _factory,
            _clips,
            _sender,
            _time,
            _activity.Object,
            NullLogger<VoiceClipNotificationProcessor>.Instance
        );
    }

    [Fact]
    public async Task ReadyEntryWithNotificationsSendsRenderedMessagesAndMarksProcessed()
    {
        var ct = TestContext.Current.CancellationToken;
        var createdAt = Start.UtcDateTime.AddMinutes(-5);
        var id = await SeedEntryAsync(
            new VoiceClipHistoryEntry
            {
                CreatedAtUtc = createdAt,
                Phrase = "Привет <мир>",
                Source = VoiceClipConstants.SourceManual,
                Status = VoiceClipConstants.StatusReady,
                TwitchClipId = "abc",
                EditUrl = "https://clips.twitch.tv/edit?clip=abc",
                ClipUrl = "https://clips.twitch.tv/abc?x=1&y=2",
            },
            ct
        );
        await SeedSettingsAsync(
            new VoiceClipSettings
            {
                NotifyTwitchChat = true,
                NotifyTelegram = true,
                TwitchNotificationTemplate =
                    "{phrase}|{clipUrl}|{editUrl}|{clipId}|{source}|{createdAt}",
                TelegramNotificationTemplate =
                    "<b>{phrase}</b>|<a href=\"{clipUrl}\">{clipId}</a>|{editUrl}|{source}|{createdAt}",
            },
            ct
        );

        var processed = await _processor.ProcessPendingAsync(ct);

        Assert.Equal(1, processed);
        Assert.Equal(
            [
                "Привет <мир>|https://clips.twitch.tv/abc?x=1&y=2|"
                    + "https://clips.twitch.tv/edit?clip=abc|abc|вручную|01.01.2026 11:55 UTC",
            ],
            _sender.TwitchMessages
        );
        Assert.Equal(
            [
                $"<b>{WebUtility.HtmlEncode("Привет <мир>")}</b>|"
                    + $"<a href=\"{WebUtility.HtmlEncode("https://clips.twitch.tv/abc?x=1&y=2")}\">abc</a>|"
                    + "https://clips.twitch.tv/edit?clip=abc|вручную|01.01.2026 11:55 UTC",
            ],
            _sender.TelegramMessages
        );
        var stored = await LoadEntryAsync(id, ct);
        Assert.Equal(Start.UtcDateTime, stored.NotificationProcessedAtUtc);
        _activity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(activity =>
                        activity.Category == "voice-clips"
                        && activity.Action == "notification-sent"
                        && activity.Outcome == BusinessActivityOutcome.Succeeded
                    )
                ),
            Times.Exactly(2)
        );
    }

    [Fact]
    public async Task RepeatedPassDoesNotSendNotificationsAgain()
    {
        var ct = TestContext.Current.CancellationToken;
        await SeedEntryAsync(CreateReadyEntry(), ct);
        await SeedSettingsAsync(
            new VoiceClipSettings { NotifyTwitchChat = true, NotifyTelegram = true },
            ct
        );

        Assert.Equal(1, await _processor.ProcessPendingAsync(ct));
        Assert.Equal(0, await _processor.ProcessPendingAsync(ct));

        Assert.Single(_sender.TwitchMessages);
        Assert.Single(_sender.TelegramMessages);
        _activity.Verify(logger => logger.Log(It.IsAny<BusinessActivity>()), Times.Exactly(2));
    }

    [Fact]
    public async Task ReadyEntryWithBothChannelsDisabledMarksProcessedWithoutSending()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = await SeedEntryAsync(CreateReadyEntry(), ct);

        var processed = await _processor.ProcessPendingAsync(ct);

        Assert.Equal(1, processed);
        Assert.Empty(_sender.TwitchMessages);
        Assert.Empty(_sender.TelegramMessages);
        var stored = await LoadEntryAsync(id, ct);
        Assert.Equal(Start.UtcDateTime, stored.NotificationProcessedAtUtc);
    }

    [Fact]
    public async Task ReadyEntryWithOnlyTelegramEnabledSendsOnlyTelegram()
    {
        var ct = TestContext.Current.CancellationToken;
        await SeedEntryAsync(CreateReadyEntry(), ct);
        await SeedSettingsAsync(new VoiceClipSettings { NotifyTelegram = true }, ct);

        var processed = await _processor.ProcessPendingAsync(ct);

        Assert.Equal(1, processed);
        Assert.Empty(_sender.TwitchMessages);
        Assert.Single(_sender.TelegramMessages);
    }

    [Fact]
    public async Task ReadyEntryWithEmptyClipUrlMarksProcessedWithoutSending()
    {
        var ct = TestContext.Current.CancellationToken;
        var entry = CreateReadyEntry();
        entry.ClipUrl = null;
        var id = await SeedEntryAsync(entry, ct);
        await SeedSettingsAsync(
            new VoiceClipSettings { NotifyTwitchChat = true, NotifyTelegram = true },
            ct
        );

        Assert.Equal(1, await _processor.ProcessPendingAsync(ct));
        Assert.Empty(_sender.TwitchMessages);
        Assert.Empty(_sender.TelegramMessages);
        Assert.NotNull((await LoadEntryAsync(id, ct)).NotificationProcessedAtUtc);
    }

    [Fact]
    public async Task FailedEntryMarksProcessedWithoutSending()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = await SeedEntryAsync(
            new VoiceClipHistoryEntry
            {
                CreatedAtUtc = Start.UtcDateTime,
                Phrase = "фраза",
                Source = VoiceClipConstants.SourceAuto,
                Status = VoiceClipConstants.StatusFailed,
                Error = "ошибка",
            },
            ct
        );
        await SeedSettingsAsync(
            new VoiceClipSettings { NotifyTwitchChat = true, NotifyTelegram = true },
            ct
        );

        Assert.Equal(1, await _processor.ProcessPendingAsync(ct));
        Assert.Empty(_sender.TwitchMessages);
        Assert.Empty(_sender.TelegramMessages);
        Assert.NotNull((await LoadEntryAsync(id, ct)).NotificationProcessedAtUtc);
    }

    [Fact]
    public async Task UnknownStatusMarksProcessedWithoutSending()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = await SeedEntryAsync(
            new VoiceClipHistoryEntry
            {
                CreatedAtUtc = Start.UtcDateTime,
                Phrase = "фраза",
                Source = VoiceClipConstants.SourceAuto,
                Status = "archived",
            },
            ct
        );
        await SeedSettingsAsync(
            new VoiceClipSettings { NotifyTwitchChat = true, NotifyTelegram = true },
            ct
        );

        Assert.Equal(1, await _processor.ProcessPendingAsync(ct));
        Assert.Empty(_sender.TwitchMessages);
        Assert.NotNull((await LoadEntryAsync(id, ct)).NotificationProcessedAtUtc);
    }

    [Fact]
    public async Task OneChannelFailureDoesNotBlockSecondChannel()
    {
        var ct = TestContext.Current.CancellationToken;
        await SeedEntryAsync(CreateReadyEntry(), ct);
        await SeedSettingsAsync(
            new VoiceClipSettings { NotifyTwitchChat = true, NotifyTelegram = true },
            ct
        );
        _sender.TwitchHandler = (_, _) => throw new InvalidOperationException("boom");

        var processed = await _processor.ProcessPendingAsync(ct);

        Assert.Equal(1, processed);
        Assert.Single(_sender.TwitchMessages);
        Assert.Single(_sender.TelegramMessages);
        _activity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(activity =>
                        activity.Action == "notification-failed"
                        && activity.Outcome == BusinessActivityOutcome.Failed
                    )
                ),
            Times.Once
        );
        _activity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(activity =>
                        activity.Action == "notification-sent"
                        && activity.Outcome == BusinessActivityOutcome.Succeeded
                    )
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task CreatingEntryWithClipIdBecomesReadyAndNotifies()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = await SeedEntryAsync(
            new VoiceClipHistoryEntry
            {
                CreatedAtUtc = Start.UtcDateTime.AddMinutes(-5),
                Phrase = "фраза",
                Source = VoiceClipConstants.SourceManual,
                Status = VoiceClipConstants.StatusCreating,
                TwitchClipId = "clip-1",
                EditUrl = "https://clips.twitch.tv/edit/clip-1",
            },
            ct
        );
        await SeedSettingsAsync(
            new VoiceClipSettings
            {
                NotifyTwitchChat = true,
                TwitchNotificationTemplate =
                    "{phrase}|{clipUrl}|{editUrl}|{clipId}|{source}|{createdAt}",
            },
            ct
        );
        _clips.GetUrlHandler = _ => Task.FromResult<string?>("https://clips.twitch.tv/ReadyClip");

        var processed = await _processor.ProcessPendingAsync(ct);

        Assert.Equal(1, processed);
        Assert.Equal(["clip-1"], _clips.RequestedClipIds);
        var stored = await LoadEntryAsync(id, ct);
        Assert.Equal(VoiceClipConstants.StatusReady, stored.Status);
        Assert.Equal("https://clips.twitch.tv/ReadyClip", stored.ClipUrl);
        Assert.Null(stored.Error);
        Assert.Equal(Start.UtcDateTime, stored.NotificationProcessedAtUtc);
        Assert.Equal(
            [
                "фраза|https://clips.twitch.tv/ReadyClip|"
                    + "https://clips.twitch.tv/edit/clip-1|clip-1|вручную|01.01.2026 11:55 UTC",
            ],
            _sender.TwitchMessages
        );
    }

    [Fact]
    public async Task CreatingEntryWithClipIdStaysPendingUntilClipUrlAppears()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = await SeedEntryAsync(
            new VoiceClipHistoryEntry
            {
                CreatedAtUtc = Start.UtcDateTime,
                Phrase = "фраза",
                Source = VoiceClipConstants.SourceManual,
                Status = VoiceClipConstants.StatusCreating,
                TwitchClipId = "clip-1",
            },
            ct
        );
        await SeedSettingsAsync(new VoiceClipSettings { NotifyTelegram = true }, ct);
        _clips.GetUrlHandler = _ => Task.FromResult<string?>(null);

        Assert.Equal(0, await _processor.ProcessPendingAsync(ct));
        var pending = await LoadEntryAsync(id, ct);
        Assert.Equal(VoiceClipConstants.StatusCreating, pending.Status);
        Assert.Null(pending.NotificationProcessedAtUtc);
        Assert.Empty(_sender.TelegramMessages);

        _time.Advance(TimeSpan.FromSeconds(1));
        _clips.GetUrlHandler = _ => Task.FromResult<string?>("https://clips.twitch.tv/ReadyClip");

        Assert.Equal(1, await _processor.ProcessPendingAsync(ct));
        var ready = await LoadEntryAsync(id, ct);
        Assert.Equal(VoiceClipConstants.StatusReady, ready.Status);
        Assert.Equal("https://clips.twitch.tv/ReadyClip", ready.ClipUrl);
        Assert.NotNull(ready.NotificationProcessedAtUtc);
        Assert.Single(_sender.TelegramMessages);
    }

    [Fact]
    public async Task CreatingEntryWithClipIdExpiresWithoutUrl()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = await SeedEntryAsync(
            new VoiceClipHistoryEntry
            {
                CreatedAtUtc = Start.UtcDateTime.AddSeconds(
                    -VoiceClipConstants.ClipCreationTimeoutSeconds
                ),
                Phrase = "фраза",
                Source = VoiceClipConstants.SourceManual,
                Status = VoiceClipConstants.StatusCreating,
                TwitchClipId = "clip-1",
            },
            ct
        );
        await SeedSettingsAsync(
            new VoiceClipSettings { NotifyTwitchChat = true, NotifyTelegram = true },
            ct
        );
        _clips.GetUrlHandler = _ => Task.FromResult<string?>(null);

        Assert.Equal(1, await _processor.ProcessPendingAsync(ct));
        var stored = await LoadEntryAsync(id, ct);
        Assert.Equal(VoiceClipConstants.StatusFailed, stored.Status);
        Assert.Equal(VoiceClipConstants.ClipTimeoutError, stored.Error);
        Assert.NotNull(stored.NotificationProcessedAtUtc);
        Assert.Empty(_sender.TwitchMessages);
        Assert.Empty(_sender.TelegramMessages);
    }

    [Fact]
    public async Task CreatingEntryWithoutClipIdStaysPendingUntilTimeout()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = await SeedEntryAsync(
            new VoiceClipHistoryEntry
            {
                CreatedAtUtc = Start.UtcDateTime.AddSeconds(
                    -VoiceClipConstants.ClipCreationTimeoutSeconds + 1
                ),
                Phrase = "фраза",
                Source = VoiceClipConstants.SourceManual,
                Status = VoiceClipConstants.StatusCreating,
            },
            ct
        );

        Assert.Equal(0, await _processor.ProcessPendingAsync(ct));
        var pending = await LoadEntryAsync(id, ct);
        Assert.Equal(VoiceClipConstants.StatusCreating, pending.Status);
        Assert.Null(pending.NotificationProcessedAtUtc);
        Assert.Empty(_clips.RequestedClipIds);

        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(1, await _processor.ProcessPendingAsync(ct));
        var failed = await LoadEntryAsync(id, ct);
        Assert.Equal(VoiceClipConstants.StatusFailed, failed.Status);
        Assert.Equal(VoiceClipConstants.MissingClipIdError, failed.Error);
        Assert.NotNull(failed.NotificationProcessedAtUtc);
        Assert.Empty(_clips.RequestedClipIds);
    }

    [Fact]
    public async Task CreatingEntryGetClipsErrorLeavesPendingThenExpires()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = await SeedEntryAsync(
            new VoiceClipHistoryEntry
            {
                CreatedAtUtc = Start.UtcDateTime.AddSeconds(
                    -VoiceClipConstants.ClipCreationTimeoutSeconds + 1
                ),
                Phrase = "фраза",
                Source = VoiceClipConstants.SourceManual,
                Status = VoiceClipConstants.StatusCreating,
                TwitchClipId = "clip-1",
            },
            ct
        );
        _clips.GetUrlHandler = _ => throw new InvalidOperationException("Twitch недоступен");

        Assert.Equal(0, await _processor.ProcessPendingAsync(ct));
        var pending = await LoadEntryAsync(id, ct);
        Assert.Equal(VoiceClipConstants.StatusCreating, pending.Status);
        Assert.Null(pending.Error);
        Assert.Null(pending.NotificationProcessedAtUtc);

        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(1, await _processor.ProcessPendingAsync(ct));
        var failed = await LoadEntryAsync(id, ct);
        Assert.Equal(VoiceClipConstants.StatusFailed, failed.Status);
        Assert.Equal(VoiceClipConstants.ClipTimeoutError, failed.Error);
        Assert.NotNull(failed.NotificationProcessedAtUtc);
        Assert.Equal(["clip-1", "clip-1"], _clips.RequestedClipIds);
    }

    [Fact]
    public async Task BatchProcessesOldestEntriesUpToLimit()
    {
        var ct = TestContext.Current.CancellationToken;
        var ids = new List<Guid>();
        await using (var db = await _factory.CreateDbContextAsync(ct))
        {
            for (var index = 0; index <= VoiceClipConstants.NotificationBatchSize; index++)
            {
                var id = Guid.NewGuid();
                ids.Add(id);
                db.VoiceClipHistoryEntries.Add(
                    new VoiceClipHistoryEntry
                    {
                        Id = id,
                        CreatedAtUtc = Start.UtcDateTime.AddSeconds(index - 1000),
                        Phrase = $"фраза {index}",
                        Source = VoiceClipConstants.SourceManual,
                        Status = VoiceClipConstants.StatusReady,
                    }
                );
            }

            await db.SaveChangesAsync(ct);
        }

        Assert.Equal(
            VoiceClipConstants.NotificationBatchSize,
            await _processor.ProcessPendingAsync(ct)
        );
        await using (var db = await _factory.CreateDbContextAsync(ct))
        {
            var unprocessed = await db
                .VoiceClipHistoryEntries.Where(entry => entry.NotificationProcessedAtUtc == null)
                .ToListAsync(ct);
            var remaining = Assert.Single(unprocessed);
            Assert.Equal(ids[^1], remaining.Id);
        }

        Assert.Equal(1, await _processor.ProcessPendingAsync(ct));
    }

    [Fact]
    public async Task YoungCreatingEntriesWithoutClipIdDoNotBlockActionableBatch()
    {
        var ct = TestContext.Current.CancellationToken;
        var readyId = Guid.NewGuid();
        await using (var db = await _factory.CreateDbContextAsync(ct))
        {
            for (var index = 0; index <= VoiceClipConstants.NotificationBatchSize; index++)
            {
                db.VoiceClipHistoryEntries.Add(
                    new VoiceClipHistoryEntry
                    {
                        Id = Guid.NewGuid(),
                        CreatedAtUtc = Start.UtcDateTime.AddSeconds(-100 + index),
                        Phrase = $"молодая {index}",
                        Source = VoiceClipConstants.SourceManual,
                        Status = VoiceClipConstants.StatusCreating,
                    }
                );
            }

            db.VoiceClipHistoryEntries.Add(
                new VoiceClipHistoryEntry
                {
                    Id = readyId,
                    CreatedAtUtc = Start.UtcDateTime.AddSeconds(-1),
                    Phrase = "готовая",
                    Source = VoiceClipConstants.SourceManual,
                    Status = VoiceClipConstants.StatusReady,
                    TwitchClipId = "clip-ready",
                    ClipUrl = "https://clips.twitch.tv/Ready",
                }
            );
            await db.SaveChangesAsync(ct);
        }

        await SeedSettingsAsync(
            new VoiceClipSettings
            {
                NotifyTelegram = true,
                TelegramNotificationTemplate = "{phrase}|{clipUrl}",
            },
            ct
        );

        Assert.Equal(1, await _processor.ProcessPendingAsync(ct));
        Assert.Equal(["готовая|https://clips.twitch.tv/Ready"], _sender.TelegramMessages);
        Assert.NotNull((await LoadEntryAsync(readyId, ct)).NotificationProcessedAtUtc);
        Assert.Empty(_clips.RequestedClipIds);

        await using var verifyDb = await _factory.CreateDbContextAsync(ct);
        Assert.Equal(
            VoiceClipConstants.NotificationBatchSize + 1,
            await verifyDb.VoiceClipHistoryEntries.CountAsync(
                entry =>
                    entry.Status == VoiceClipConstants.StatusCreating
                    && entry.NotificationProcessedAtUtc == null,
                ct
            )
        );
    }

    [Fact]
    public async Task UiReadyDuringWorkerClipLookupIsNotOverwrittenByWorkerTimeout()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = await SeedEntryAsync(
            new VoiceClipHistoryEntry
            {
                CreatedAtUtc = Start.UtcDateTime.AddSeconds(
                    -VoiceClipConstants.ClipCreationTimeoutSeconds
                ),
                Phrase = "фраза",
                Source = VoiceClipConstants.SourceManual,
                Status = VoiceClipConstants.StatusCreating,
                TwitchClipId = "clip-1",
                EditUrl = "https://clips.twitch.tv/edit/clip-1",
            },
            ct
        );
        await SeedSettingsAsync(new VoiceClipSettings { NotifyTwitchChat = true }, ct);
        var uiClips = new FakeClipsApi
        {
            GetUrlHandler = _ => Task.FromResult<string?>("https://clips.twitch.tv/UiReady"),
        };
        var uiService = new VoiceClipsService(
            _factory,
            uiClips,
            _sender,
            _time,
            _activity.Object,
            NullLogger<VoiceClipsService>.Instance
        );
        _clips.GetUrlHandler = async _ =>
        {
            var ready = await uiService.GetHistoryEntryAsync(id, ct);
            Assert.NotNull(ready);
            Assert.Equal(VoiceClipConstants.StatusReady, ready.Status);
            Assert.Equal("https://clips.twitch.tv/UiReady", ready.ClipUrl);
            return null;
        };

        Assert.Equal(0, await _processor.ProcessPendingAsync(ct));
        var afterWorker = await LoadEntryAsync(id, ct);
        Assert.Equal(VoiceClipConstants.StatusReady, afterWorker.Status);
        Assert.Equal("https://clips.twitch.tv/UiReady", afterWorker.ClipUrl);
        Assert.Null(afterWorker.Error);
        Assert.Null(afterWorker.NotificationProcessedAtUtc);
        Assert.Empty(_sender.TwitchMessages);

        Assert.Equal(1, await _processor.ProcessPendingAsync(ct));
        var processed = await LoadEntryAsync(id, ct);
        Assert.Equal(VoiceClipConstants.StatusReady, processed.Status);
        Assert.Equal(Start.UtcDateTime, processed.NotificationProcessedAtUtc);
        Assert.Single(_sender.TwitchMessages);
        Assert.Contains("https://clips.twitch.tv/UiReady", _sender.TwitchMessages[0]);

        Assert.Equal(0, await _processor.ProcessPendingAsync(ct));
        Assert.Single(_sender.TwitchMessages);
    }

    [Fact]
    public async Task WorkerFailureDuringUiClipLookupIsNotOverwrittenByUiReady()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = await SeedEntryAsync(
            new VoiceClipHistoryEntry
            {
                CreatedAtUtc = Start.UtcDateTime.AddSeconds(
                    -VoiceClipConstants.ClipCreationTimeoutSeconds
                ),
                Phrase = "фраза",
                Source = VoiceClipConstants.SourceManual,
                Status = VoiceClipConstants.StatusCreating,
                TwitchClipId = "clip-1",
                EditUrl = "https://clips.twitch.tv/edit/clip-1",
            },
            ct
        );
        await SeedSettingsAsync(
            new VoiceClipSettings { NotifyTwitchChat = true, NotifyTelegram = true },
            ct
        );
        _clips.GetUrlHandler = _ => Task.FromResult<string?>(null);
        var uiClips = new FakeClipsApi();
        var uiService = new VoiceClipsService(
            _factory,
            uiClips,
            _sender,
            _time,
            _activity.Object,
            NullLogger<VoiceClipsService>.Instance
        );
        uiClips.GetUrlHandler = async _ =>
        {
            Assert.Equal(1, await _processor.ProcessPendingAsync(ct));
            return "https://clips.twitch.tv/UiTooLate";
        };

        var result = await uiService.GetHistoryEntryAsync(id, ct);

        Assert.NotNull(result);
        Assert.Equal(VoiceClipConstants.StatusFailed, result.Status);
        Assert.Equal(VoiceClipConstants.ClipTimeoutError, result.Error);
        Assert.Null(result.ClipUrl);
        var stored = await LoadEntryAsync(id, ct);
        Assert.Equal(VoiceClipConstants.StatusFailed, stored.Status);
        Assert.Equal(Start.UtcDateTime, stored.NotificationProcessedAtUtc);
        Assert.Equal(0, await _processor.ProcessPendingAsync(ct));
        Assert.Empty(_sender.TwitchMessages);
        Assert.Empty(_sender.TelegramMessages);
    }

    public void Dispose() => _factory.Dispose();

    private static VoiceClipHistoryEntry CreateReadyEntry() =>
        new()
        {
            CreatedAtUtc = Start.UtcDateTime.AddMinutes(-5),
            Phrase = "фраза",
            Source = VoiceClipConstants.SourceManual,
            Status = VoiceClipConstants.StatusReady,
            TwitchClipId = "clip-1",
            EditUrl = "https://clips.twitch.tv/edit/clip-1",
            ClipUrl = "https://clips.twitch.tv/ReadyClip",
        };

    private async Task<Guid> SeedEntryAsync(
        VoiceClipHistoryEntry entry,
        CancellationToken cancellationToken
    )
    {
        var id = Guid.NewGuid();
        entry.Id = id;
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        db.VoiceClipHistoryEntries.Add(entry);
        await db.SaveChangesAsync(cancellationToken);
        return id;
    }

    private async Task SeedSettingsAsync(
        VoiceClipSettings settings,
        CancellationToken cancellationToken
    )
    {
        settings.Id = VoiceClipConstants.SettingsId;
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        db.VoiceClipSettings.Add(settings);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<VoiceClipHistoryEntry> LoadEntryAsync(
        Guid id,
        CancellationToken cancellationToken
    )
    {
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        return await db
            .VoiceClipHistoryEntries.AsNoTracking()
            .SingleAsync(entry => entry.Id == id, cancellationToken);
    }

    private sealed class FakeTimeProvider(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan delta) => _now = _now.Add(delta);
    }

    private sealed class FakeClipsApi : ITwitchClipsApi
    {
        public List<string> RequestedClipIds { get; } = [];

        public Func<string, Task<string?>>? GetUrlHandler { get; set; }

        public Task<TwitchCreatedClip> CreateClipAsync(
            string title,
            CancellationToken cancellationToken
        ) => Task.FromResult(new TwitchCreatedClip { Id = "clip-1" });

        public Task<string?> GetClipUrlAsync(string clipId, CancellationToken cancellationToken)
        {
            RequestedClipIds.Add(clipId);
            return GetUrlHandler is not null
                ? GetUrlHandler(clipId)
                : Task.FromResult<string?>(null);
        }
    }
}
