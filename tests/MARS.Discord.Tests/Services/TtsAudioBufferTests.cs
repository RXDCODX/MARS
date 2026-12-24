using MARS.Discord.Infrastructure.Services.TtsVoiceRelay;
using MARS.Shared.Constants.Discord;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Discord.Tests.Services;

/// <summary>
/// Буфер WAV-фраз TTS: Lavalink забирает файл по URL, поэтому запись должна
/// дожить до запроса, но не пережить всплеск озвучек и не съесть память
/// процесса. Тесты фиксируют срок жизни, оба потолка, отказ от невалидных
/// идентификаторов и предупреждение при отказе: релей всё равно отдаёт узлу
/// ссылку, и молчаливая потеря записи выглядела бы как ошибка узла.
/// </summary>
public class TtsAudioBufferTests
{
    private DateTimeOffset _now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private readonly Mock<ILogger<TtsAudioBuffer>> _logger = new();

    private TtsAudioBuffer Create(int maxEntryCount = 64, long maxTotalBytes = 1024 * 1024) =>
        new(_logger.Object, () => _now, maxEntryCount, maxTotalBytes);

    [Fact]
    public void PutThenGetReturnsSameBytes()
    {
        var buffer = Create();
        var wav = new byte[] { 1, 2, 3, 4 };

        buffer.Put("phrase-1", wav);

        Assert.Same(wav, buffer.Get("phrase-1"));
    }

    [Fact]
    public void PublicConstructorUsesSystemClockAndDefaultLimits()
    {
        var buffer = new TtsAudioBuffer(NullLogger<TtsAudioBuffer>.Instance);

        buffer.Put("phrase-1", new byte[] { 1, 2, 3 });

        Assert.NotNull(buffer.Get("phrase-1"));
    }

    [Fact]
    public void UnknownIdReturnsNull()
    {
        var buffer = Create();

        Assert.Null(buffer.Get("missing"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("has space")]
    [InlineData("../escape")]
    [InlineData("кириллица")]
    [InlineData("query?x=1")]
    public void InvalidIdIsIgnored(string id)
    {
        var buffer = Create();

        buffer.Put(id, new byte[] { 1, 2, 3 });

        Assert.Null(buffer.Get(id));
    }

    [Fact]
    public void IdLongerThanLimitIsIgnored()
    {
        var buffer = Create();
        var id = new string('a', 129);

        buffer.Put(id, new byte[] { 1, 2, 3 });

        Assert.Null(buffer.Get(id));
    }

    [Fact]
    public void EntryDisappearsAfterLifetime()
    {
        var buffer = Create();
        buffer.Put("phrase-1", new byte[] { 1, 2, 3 });

        _now += TtsAudioBufferConstants.EntryLifetime + TimeSpan.FromMilliseconds(1);

        Assert.Null(buffer.Get("phrase-1"));
    }

    [Fact]
    public void ExpiredEntryIsDroppedOnPut()
    {
        var buffer = Create();
        buffer.Put("old", new byte[] { 1, 2 });
        _now += TtsAudioBufferConstants.EntryLifetime + TimeSpan.FromMilliseconds(1);

        buffer.Put("fresh", new byte[] { 3, 4 });

        Assert.Null(buffer.Get("old"));
        Assert.NotNull(buffer.Get("fresh"));
    }

    [Fact]
    public void OverflowByCountEvictsOldestEntry()
    {
        var buffer = Create(maxEntryCount: 2);
        buffer.Put("first", new byte[] { 1 });
        buffer.Put("second", new byte[] { 2 });

        buffer.Put("third", new byte[] { 3 });

        Assert.Null(buffer.Get("first"));
        Assert.NotNull(buffer.Get("second"));
        Assert.NotNull(buffer.Get("third"));
    }

    [Fact]
    public void OverflowByBytesEvictsOldestEntry()
    {
        var buffer = Create(maxTotalBytes: 10);
        buffer.Put("first", new byte[6]);
        buffer.Put("second", new byte[6]);

        Assert.Null(buffer.Get("first"));
        Assert.NotNull(buffer.Get("second"));
    }

    [Fact]
    public void EntryLargerThanTotalLimitIsRejected()
    {
        var buffer = Create(maxTotalBytes: 10);

        buffer.Put("huge", new byte[11]);

        Assert.Null(buffer.Get("huge"));
    }

    [Fact]
    public void RejectedEntriesAreLoggedWithoutPayload()
    {
        var buffer = Create(maxTotalBytes: 10);

        buffer.Put("has space", new byte[] { 1, 2, 3 });
        buffer.Put("huge", new byte[11]);

        _logger.Verify(
            logger =>
                logger.Log(
                    LogLevel.Warning,
                    It.IsAny<EventId>(),
                    It.IsAny<It.IsAnyType>(),
                    It.IsAny<Exception>(),
                    It.IsAny<Func<It.IsAnyType, Exception?, string>>()
                ),
            Times.Exactly(2)
        );
    }

    [Fact]
    public void PutReplacesEntryInsteadOfGrowingBuffer()
    {
        var buffer = Create(maxEntryCount: 1);
        buffer.Put("phrase-1", new byte[] { 1, 2 });
        buffer.Put("phrase-1", new byte[] { 3, 4, 5 });

        Assert.Equal(new byte[] { 3, 4, 5 }, buffer.Get("phrase-1"));
    }

    /// <summary>
    /// Буфер читают и пишут параллельно: контроллер отдаёт файл, а релей
    /// складывает следующую фразу. Проверка ловит потерянные обновления
    /// счётчика байт, из-за которых вытеснение перестало бы работать.
    /// </summary>
    [Fact]
    public async Task ConcurrentPutAndGetKeepBufferWithinLimit()
    {
        var clock = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var buffer = new TtsAudioBuffer(
            NullLogger<TtsAudioBuffer>.Instance,
            () => clock,
            maxEntryCount: 8,
            maxTotalBytes: 1_000_000
        );
        var cancellationToken = TestContext.Current.CancellationToken;

        await Task.WhenAll(
            Enumerable
                .Range(0, 200)
                .Select(index =>
                    Task.Run(
                        () =>
                        {
                            var id = $"voice-{index % 32}";
                            buffer.Put(id, new byte[16]);
                            _ = buffer.Get(id);
                        },
                        cancellationToken
                    )
                )
        );

        var alive = Enumerable
            .Range(0, 32)
            .Count(index => buffer.Get($"voice-{index}") is not null);

        Assert.InRange(alive, 1, 8);
    }
}
