using Grpc.Core;
using MARS.MediaStorage.Models;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Telegram;
using MARS.Shared.Contracts.TelegramAdmin;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.MediaStorage.Tests;

/// <summary>
/// Фоновый проход по файлам мемов: раз в три часа проверяет, что всё
/// проигрывается, и копит события перекодирования для суточного дайджеста.
/// </summary>
/// <remarks>
/// Главное, что проверяется, — отсутствие повторов: проход без реальных
/// перекодов не должен ни писать событий, ни отправлять сообщений, а дайджест
/// уходит не чаще раза в сутки.
/// </remarks>
public class MemeMediaTranscodeWorkerTests : IDisposable
{
    private static readonly MediaProbeResult Playable = new(
        BitrateKbps: 500,
        AverageFrameRate: 30,
        RawFrameRate: 30,
        VideoCodecName: "h264",
        AudioCodecName: "mp3"
    );

    private static readonly MediaProbeResult LowBitrate = Playable with { BitrateKbps = 50 };

    private static readonly DateTimeOffset Now = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private readonly string _webRoot = Directory.CreateTempSubdirectory("mars-memes-").FullName;

    public void Dispose()
    {
        Directory.Delete(_webRoot, true);
        GC.SuppressFinalize(this);
    }

    private MemeOrder Order(string fileName, bool notConvertable = false)
    {
        var path = Path.Combine(_webRoot, fileName);
        File.WriteAllBytes(path, [1, 2, 3]);

        return new MemeOrder
        {
            Id = Guid.CreateVersion7(),
            FilePath = path,
            Order = 1,
            IsFileNotConvertable = notConvertable,
        };
    }

    private static Mock<IMarsGrpcClient> CreateGrpcMock()
    {
        var admin = new Mock<ITelegramAdminApi>();
        admin
            .Setup(x =>
                x.SendToAdminsAsync(It.IsAny<AdminMessageRequest>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(new AdminMessageReply { Recipients = 1 });
        var telegramApi = new Mock<ITelegramApi>();
        telegramApi.SetupGet(x => x.Admin).Returns(admin.Object);
        var grpc = new Mock<IMarsGrpcClient>();
        grpc.SetupGet(x => x.Telegram).Returns(telegramApi.Object);
        return grpc;
    }

    private MemeMediaPreparationService Preparation(Func<string, TranscodeOutcome> transcode)
    {
        var environment = new Mock<IWebHostEnvironment>();
        environment.SetupGet(webHost => webHost.WebRootPath).Returns(_webRoot);

        return new MemeMediaPreparationService(
            environment.Object,
            new StubTranscoder(transcode),
            NullLogger<MemeMediaPreparationService>.Instance
        );
    }

    private (
        MemeMediaTranscodeWorker Worker,
        List<string> Sent,
        InMemoryDigestRepository Digest
    ) Build(
        IReadOnlyList<MemeOrder> orders,
        Func<string, TranscodeOutcome> transcode,
        Mock<IRandomMemeService>? memes = null,
        long[]? admins = null,
        int recipients = 1,
        IMediaGitService? gitService = null,
        TimeProvider? timeProvider = null,
        InMemoryDigestRepository? digest = null,
        Func<int, AdminMessageReply>? replyFactory = null
    )
    {
        memes ??= new Mock<IRandomMemeService>();
        memes
            .Setup(x => x.GetAllMemeOrdersAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(orders);

        var sent = new List<string>();
        var admin = new Mock<ITelegramAdminApi>();
        admin
            .Setup(x =>
                x.SendToAdminsAsync(It.IsAny<AdminMessageRequest>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(
                (AdminMessageRequest request, CancellationToken _) =>
                {
                    var index = sent.Count;
                    sent.Add(request.Message);
                    return replyFactory?.Invoke(index)
                        ?? new AdminMessageReply { Recipients = recipients };
                }
            );

        var telegramApi = new Mock<ITelegramApi>();
        telegramApi.SetupGet(x => x.Admin).Returns(admin.Object);
        var grpc = new Mock<IMarsGrpcClient>();
        grpc.SetupGet(x => x.Telegram).Returns(telegramApi.Object);

        digest ??= new InMemoryDigestRepository();

        var worker = new MemeMediaTranscodeWorker(
            memes.Object,
            Preparation(transcode),
            digest,
            grpc.Object,
            NullLogger<MemeMediaTranscodeWorker>.Instance,
            gitService,
            null,
            timeProvider ?? new FakeTimeProvider(Now)
        );

        return (worker, sent, digest);
    }

    private static TranscodeOutcome Converted(string sourcePath) =>
        TranscodeOutcome.Converted(
            sourcePath,
            sourcePath,
            LowBitrate,
            replacedOriginal: true,
            outputBitrateKbps: 200,
            outputSizeBytes: 1024
        );

    private static TranscodeOutcome Unchanged(string sourcePath) =>
        TranscodeOutcome.Unchanged(sourcePath, MediaType.Video, Playable);

    /// <summary>
    /// Файл, помеченный как неконвертируемый, — уже известный битый файл:
    /// повторная попытка лишь жгла бы CPU.
    /// </summary>
    [Fact]
    public async Task RunPassAsync_SkipsFilesMarkedAsNotConvertable()
    {
        var (worker, sent, digest) = Build([Order("a.mp4", notConvertable: true)], Converted);

        await worker.RunPassAsync(TestContext.Current.CancellationToken);

        Assert.Empty(digest.Items);
        Assert.Empty(sent);
    }

    /// <summary>
    /// Проход без реальных перекодов не пишет записи и не отправляет сообщений.
    /// </summary>
    [Fact]
    public async Task RunPassAsync_RecordsNothing_WhenNothingWasTranscoded()
    {
        var (worker, sent, digest) = Build([Order("a.mp4")], Unchanged);

        await worker.RunPassAsync(TestContext.Current.CancellationToken);

        Assert.Empty(digest.Items);
        Assert.Empty(sent);
    }

    /// <summary>
    /// Один перекод — одна запись и одно сообщение всем администраторам.
    /// </summary>
    [Fact]
    public async Task RunPassAsync_ReportsTranscodedFilesToEveryAdmin()
    {
        var order = Order("a.mp4");
        var (worker, sent, digest) = Build([order], Converted, admins: [111, 222]);

        await worker.RunPassAsync(TestContext.Current.CancellationToken);

        var conversion = Assert.Single(digest.Items);
        Assert.True(conversion.Succeeded);
        Assert.True(conversion.ReplacedOriginal);
        Assert.Equal(MemeTranscodeOrigin.Worker, conversion.Origin);

        Assert.Single(sent);
        Assert.All(sent, message => Assert.Contains("Перекодирование мемов: сводка", message));
        Assert.All(sent, message => Assert.Contains(Path.GetFileName(order.FilePath), message));
        Assert.All(sent, message => Assert.Contains("Сконвертировано: 1", message));
    }

    /// <summary>
    /// Повторный проход в тот же день не шлёт второй дайджест: записи остаются
    /// недоставленными и попадут в следующее сообщение.
    /// </summary>
    [Fact]
    public async Task RunPassAsync_DoesNotSendSecondDigestWithinADay()
    {
        var started = Now;
        var time = new FakeTimeProvider(started);

        var first = Build([Order("a.mp4")], Converted, timeProvider: time);
        await first.Worker.RunPassAsync(TestContext.Current.CancellationToken);
        Assert.Single(first.Sent);

        time.Advance(TimeSpan.FromHours(3));
        var second = Build([Order("b.mp4")], Converted, timeProvider: time, digest: first.Digest);
        await second.Worker.RunPassAsync(TestContext.Current.CancellationToken);

        Assert.Empty(second.Sent);
        Assert.Equal(2, first.Digest.Items.Count);
        Assert.Single(first.Digest.Items, conversion => conversion.DeliveredAtUtc is null);
    }

    [Fact]
    public async Task RunPassAsync_SendsDigest_AfterADayPassed()
    {
        var time = new FakeTimeProvider(Now);
        var digest = new InMemoryDigestRepository { LastDeliveredAt = Now.AddHours(-25) };
        digest.Items.Add(
            new MemeTranscodeConversion
            {
                FilePath = "Alerts/random_meme/a.mp4",
                Succeeded = true,
                OccurredAtUtc = Now.AddHours(-2),
            }
        );

        var (worker, sent, _) = Build([], Unchanged, timeProvider: time, digest: digest);

        await worker.RunPassAsync(TestContext.Current.CancellationToken);

        Assert.Single(sent);
        Assert.Contains("Alerts/random_meme/a.mp4", sent[0]);
    }

    /// <summary>
    /// Сбой конвертации помечает файл, чтобы битый файл не перекодировался на
    /// каждом проходе, и попадает в дайджест как ошибка.
    /// </summary>
    [Fact]
    public async Task RunPassAsync_FlagsFileAndReportsFailure()
    {
        var order = Order("broken.mp4");
        var memes = new Mock<IRandomMemeService>();

        var (worker, sent, digest) = Build(
            [order],
            _ => TranscodeOutcome.Failed(order.FilePath, LowBitrate, "ffmpeg завершился с ошибкой"),
            memes
        );

        await worker.RunPassAsync(TestContext.Current.CancellationToken);

        memes.Verify(
            service =>
                service.SetFileNotConvertableAsync(order.Id, true, It.IsAny<CancellationToken>()),
            Times.Once
        );

        var conversion = Assert.Single(digest.Items);
        Assert.False(conversion.Succeeded);
        Assert.Contains("Не удалось сконвертировать: 1", Assert.Single(sent));
    }

    /// <summary>
    /// Остаточная петля: если даже после перекода битрейт ниже порога, файл
    /// помечается, чтобы каждый проход не запускал ffmpeg заново.
    /// </summary>
    [Fact]
    public async Task RunPassAsync_FlagsFile_WhenTranscodedResultStaysBelowThreshold()
    {
        var order = Order("a.mp4");
        var memes = new Mock<IRandomMemeService>();

        var (worker, sent, digest) = Build(
            [order],
            path =>
                TranscodeOutcome.Converted(
                    path,
                    path,
                    LowBitrate,
                    replacedOriginal: true,
                    outputBitrateKbps: 120,
                    outputSizeBytes: 500
                ),
            memes
        );

        await worker.RunPassAsync(TestContext.Current.CancellationToken);

        memes.Verify(
            service =>
                service.SetFileNotConvertableAsync(order.Id, true, It.IsAny<CancellationToken>()),
            Times.Once
        );

        var conversion = Assert.Single(digest.Items);
        Assert.False(conversion.Succeeded);
        Assert.Contains("остался 120 kbps", Assert.Single(sent));
    }

    /// <summary>
    /// Каталог в списке мемов (раньше это был <c>Alerts/random_meme/.git</c>) —
    /// не файл: ни записи, ни жалобы в журнале.
    /// </summary>
    [Fact]
    public async Task RunPassAsync_IgnoresDirectories()
    {
        var directory = Path.Combine(_webRoot, ".git");
        Directory.CreateDirectory(directory);

        var order = new MemeOrder
        {
            Id = Guid.CreateVersion7(),
            FilePath = directory,
            Order = 1,
        };

        var (worker, sent, digest) = Build([order], Converted);

        await worker.RunPassAsync(TestContext.Current.CancellationToken);

        Assert.Empty(digest.Items);
        Assert.Empty(sent);
    }

    /// <summary>
    /// Без адресатов проход всё равно идёт, записи не теряются и не помечаются
    /// доставленными.
    /// </summary>
    [Fact]
    public async Task RunPassAsync_KeepsRecords_WithoutAdmins()
    {
        var (worker, sent, digest) = Build([Order("a.mp4")], Converted, recipients: 0);

        await worker.RunPassAsync(TestContext.Current.CancellationToken);

        Assert.Single(sent);
        Assert.Single(digest.Items);
        Assert.Null(Assert.Single(digest.Items).DeliveredAtUtc);
    }

    /// <summary>
    /// Ошибка отправки не должна ронять проход: файлы уже перекодированы, а
    /// отчёт — это диагностика, а не результат работы.
    /// </summary>
    [Fact]
    public async Task RunPassAsync_SurvivesAFailingMessenger()
    {
        var memes = new Mock<IRandomMemeService>();
        memes
            .Setup(x => x.GetAllMemeOrdersAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([Order("a.mp4")]);

        var admin = new Mock<ITelegramAdminApi>();
        admin
            .Setup(x =>
                x.SendToAdminsAsync(It.IsAny<AdminMessageRequest>(), It.IsAny<CancellationToken>())
            )
            .ThrowsAsync(new InvalidOperationException("Telegram недоступен"));

        var telegramApi = new Mock<ITelegramApi>();
        telegramApi.SetupGet(x => x.Admin).Returns(admin.Object);
        var grpc = new Mock<IMarsGrpcClient>();
        grpc.SetupGet(x => x.Telegram).Returns(telegramApi.Object);

        var digest = new InMemoryDigestRepository();
        var worker = new MemeMediaTranscodeWorker(
            memes.Object,
            Preparation(Converted),
            digest,
            grpc.Object,
            NullLogger<MemeMediaTranscodeWorker>.Instance,
            null,
            null,
            new FakeTimeProvider(Now)
        );

        await worker.RunPassAsync(TestContext.Current.CancellationToken);

        admin.Verify(
            x =>
                x.SendToAdminsAsync(It.IsAny<AdminMessageRequest>(), It.IsAny<CancellationToken>()),
            Times.Once
        );
        Assert.Null(Assert.Single(digest.Items).DeliveredAtUtc);
    }

    /// <summary>
    /// Доставленные записи старше срока хранения удаляются, недоставленные
    /// остаются.
    /// </summary>
    [Fact]
    public async Task RunPassAsync_CleansUpDeliveredRecordsOlderThanRetention()
    {
        var digest = new InMemoryDigestRepository();
        digest.Items.Add(
            new MemeTranscodeConversion
            {
                FilePath = "old.mp4",
                Succeeded = true,
                OccurredAtUtc = Now.AddDays(-40),
                DeliveredAtUtc = Now.AddDays(-40),
            }
        );
        digest.Items.Add(
            new MemeTranscodeConversion
            {
                FilePath = "pending.mp4",
                Succeeded = true,
                OccurredAtUtc = Now.AddDays(-40),
            }
        );
        digest.LastDeliveredAt = Now.AddHours(-1);

        var (worker, _, _) = Build([], Unchanged, digest: digest);

        await worker.RunPassAsync(TestContext.Current.CancellationToken);

        Assert.Single(digest.Items);
        Assert.Equal("pending.mp4", digest.Items[0].FilePath);
    }

    /// <summary>
    /// Подвал дайджеста говорит, удалось ли отправить изменённые файлы в git:
    /// замена оригиналов меняет tracked-файлы медиарепозитория.
    /// </summary>
    [Fact]
    public async Task RunPassAsync_MentionsPendingGitPush()
    {
        var git = new Mock<IMediaGitService>();
        git.Setup(service => service.GetStatusAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GitStatusResult(true, [], "master", null));
        git.SetupGet(service => service.HasPendingPush).Returns(true);

        var (worker, sent, _) = Build([Order("a.mp4")], Converted, gitService: git.Object);

        await worker.RunPassAsync(TestContext.Current.CancellationToken);

        Assert.Contains("push в очереди", Assert.Single(sent));
    }

    [Fact]
    public async Task RunPassAsync_DeliversAllParts_WhenOneAdminReceivesEveryPart()
    {
        var digest = MultiPartDigest();
        var (worker, sent, _) = Build(
            [],
            Unchanged,
            digest: digest,
            replyFactory: _ => new AdminMessageReply { Recipients = 1, RecipientIds = { 111 } }
        );

        await worker.RunPassAsync(TestContext.Current.CancellationToken);

        Assert.True(sent.Count > 1);
        Assert.All(digest.Items, item => Assert.NotNull(item.DeliveredAtUtc));
    }

    [Fact]
    public async Task RunPassAsync_DeliversAllParts_WhenCommonAdminGotEveryPart()
    {
        var digest = MultiPartDigest();
        var (worker, sent, _) = Build(
            [],
            Unchanged,
            digest: digest,
            replyFactory: index =>
                index == 0
                    ? new AdminMessageReply { Recipients = 2, RecipientIds = { 111, 222 } }
                    : new AdminMessageReply { Recipients = 1, RecipientIds = { 111 } }
        );

        await worker.RunPassAsync(TestContext.Current.CancellationToken);

        Assert.True(sent.Count > 1);
        Assert.All(digest.Items, item => Assert.NotNull(item.DeliveredAtUtc));
    }

    [Fact]
    public async Task RunPassAsync_DoesNotMarkDelivered_WhenAnyPartHasNoRecipients()
    {
        var digest = MultiPartDigest();
        var (worker, sent, _) = Build(
            [],
            Unchanged,
            digest: digest,
            replyFactory: index =>
                index == 0
                    ? new AdminMessageReply { Recipients = 1, RecipientIds = { 111 } }
                    : new AdminMessageReply { Recipients = 0 }
        );

        await worker.RunPassAsync(TestContext.Current.CancellationToken);

        Assert.True(sent.Count > 1);
        Assert.All(digest.Items, item => Assert.Null(item.DeliveredAtUtc));
    }

    [Fact]
    public async Task RunPassAsync_DoesNotMarkDelivered_WhenDifferentAdminsGotDifferentParts()
    {
        var digest = MultiPartDigest();
        var (worker, sent, _) = Build(
            [],
            Unchanged,
            digest: digest,
            replyFactory: index => new AdminMessageReply
            {
                Recipients = 1,
                RecipientIds = { index == 0 ? 111 : 222 },
            }
        );

        await worker.RunPassAsync(TestContext.Current.CancellationToken);

        Assert.True(sent.Count > 1);
        Assert.All(digest.Items, item => Assert.Null(item.DeliveredAtUtc));
    }

    [Fact]
    public async Task RunPassAsync_DoesNotMarkDelivered_WhenCountOnlyRepliesDiffer()
    {
        var digest = MultiPartDigest();
        var (worker, sent, _) = Build(
            [],
            Unchanged,
            digest: digest,
            replyFactory: index => new AdminMessageReply { Recipients = index == 0 ? 2 : 1 }
        );

        await worker.RunPassAsync(TestContext.Current.CancellationToken);

        Assert.True(sent.Count > 1);
        Assert.All(digest.Items, item => Assert.Null(item.DeliveredAtUtc));
    }

    private static InMemoryDigestRepository MultiPartDigest()
    {
        var digest = new InMemoryDigestRepository();

        for (var index = 0; index < 80; index++)
        {
            digest.Items.Add(
                new MemeTranscodeConversion
                {
                    FilePath =
                        $"Alerts/random_meme/very-long-file-name-{index:D3}-{new string('x', 60)}.mp4",
                    Succeeded = true,
                    OccurredAtUtc = Now.AddMinutes(-index),
                }
            );
        }

        return digest;
    }

    private sealed class StubTranscoder(Func<string, TranscodeOutcome> transcode) : IMediaTranscoder
    {
        public Task<TranscodeOutcome> EnsurePlayableAsync(
            string sourceFullPath,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(transcode(sourceFullPath));
    }

    private sealed class InMemoryDigestRepository : IMemeTranscodeDigestRepository
    {
        public List<MemeTranscodeConversion> Items { get; } = [];

        public DateTimeOffset? LastDeliveredAt { get; set; }

        public Task AddAsync(
            MemeTranscodeConversion conversion,
            CancellationToken cancellationToken = default
        )
        {
            Items.Add(conversion);

            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<MemeTranscodeConversion>> GetUndeliveredAsync(
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult<IReadOnlyList<MemeTranscodeConversion>>(
                Items.Where(conversion => conversion.DeliveredAtUtc is null).ToList()
            );

        public Task<DateTimeOffset?> GetLastDeliveredAtAsync(
            CancellationToken cancellationToken = default
        ) => Task.FromResult(LastDeliveredAt);

        public Task MarkDeliveredAsync(
            IReadOnlyList<Guid> ids,
            DateTimeOffset deliveredAtUtc,
            CancellationToken cancellationToken = default
        )
        {
            foreach (var conversion in Items.Where(item => ids.Contains(item.Id)))
            {
                conversion.DeliveredAtUtc = deliveredAtUtc;
            }

            LastDeliveredAt = deliveredAtUtc;

            return Task.CompletedTask;
        }

        public Task<int> DeleteDeliveredBeforeAsync(
            DateTimeOffset cutoffUtc,
            CancellationToken cancellationToken = default
        )
        {
            var removed = Items.RemoveAll(conversion =>
                conversion.DeliveredAtUtc is not null && conversion.DeliveredAtUtc < cutoffUtc
            );

            return Task.FromResult(removed);
        }
    }

    /// <summary>
    /// Фоновый проход отрабатывает один раз и завершается по отмене: без этого
    /// остановка сервиса ждала бы трёхчасовой паузы между проходами.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_RunsOnce_AndStopsOnCancellation()
    {
        var (worker, sent, _) = Build([], Unchanged);

        var execute = typeof(MemeMediaTranscodeWorker).GetMethod(
            "ExecuteAsync",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
        )!;
        using var stopping = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));

        // Цикл живёт до отмены: сам PeriodicTimer при отмене бросает
        // OperationCanceledException, и это ожидаемое завершение фоновой задачи.
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            (Task)execute.Invoke(worker, [stopping.Token])!
        );

        Assert.Empty(sent);
    }

    /// <summary>
    /// Первый проход не начинается до полного старта приложения: иначе
    /// перекодирование мемов бежит до того, как хост начинает слушать порт.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_DoesNotRunPass_BeforeApplicationStarted()
    {
        var memes = new Mock<IRandomMemeService>();
        memes
            .Setup(x => x.GetAllMemeOrdersAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<MemeOrder>());

        var lifetime = new Mock<IHostApplicationLifetime>();
        var started = new CancellationTokenSource();
        lifetime.SetupGet(x => x.ApplicationStarted).Returns(started.Token);

        var worker = new MemeMediaTranscodeWorker(
            memes.Object,
            Preparation(Unchanged),
            new InMemoryDigestRepository(),
            CreateGrpcMock().Object,
            NullLogger<MemeMediaTranscodeWorker>.Instance,
            null,
            lifetime.Object,
            TimeProvider.System
        );

        using var stopping = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        var execute = typeof(MemeMediaTranscodeWorker).GetMethod(
            "ExecuteAsync",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
        )!;

        var task = (Task)execute.Invoke(worker, [stopping.Token])!;

        await Task.Delay(80, TestContext.Current.CancellationToken);

        memes.Verify(x => x.GetAllMemeOrdersAsync(It.IsAny<CancellationToken>()), Times.Never);

        started.Cancel();

        try
        {
            await task;
        }
        catch (OperationCanceledException)
        {
            // Ожидаемая остановка по токену.
        }
    }

    /// <summary>
    /// Как только приложение стартовало, первый проход выполняется.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_RunsPass_AfterApplicationStarted()
    {
        var memes = new Mock<IRandomMemeService>();
        memes
            .Setup(x => x.GetAllMemeOrdersAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<MemeOrder>());

        var lifetime = new Mock<IHostApplicationLifetime>();
        var started = new CancellationTokenSource();
        started.Cancel();
        lifetime.SetupGet(x => x.ApplicationStarted).Returns(started.Token);

        var worker = new MemeMediaTranscodeWorker(
            memes.Object,
            Preparation(Unchanged),
            new InMemoryDigestRepository(),
            CreateGrpcMock().Object,
            NullLogger<MemeMediaTranscodeWorker>.Instance,
            null,
            lifetime.Object,
            TimeProvider.System
        );

        using var stopping = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        var execute = typeof(MemeMediaTranscodeWorker).GetMethod(
            "ExecuteAsync",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
        )!;

        var task = (Task)execute.Invoke(worker, [stopping.Token])!;

        await Task.Delay(80, TestContext.Current.CancellationToken);

        memes.Verify(
            x => x.GetAllMemeOrdersAsync(It.IsAny<CancellationToken>()),
            Times.AtLeastOnce
        );

        try
        {
            await task;
        }
        catch (OperationCanceledException)
        {
            // Ожидаемая остановка по токену.
        }
    }
}
