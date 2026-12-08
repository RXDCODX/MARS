namespace MARS.MediaStorage.Tests;

/// <summary>
/// Журнал конвертаций для суточного дайджеста на настоящем PostgreSQL.
/// </summary>
/// <remarks>
/// Проверяется именно поведение запросов: <c>ExecuteUpdateAsync</c> и
/// <c>ExecuteDeleteAsync</c> есть только у relational-провайдера, поэтому
/// in-memory заменитель проверил бы не тот код, который работает на стенде.
/// </remarks>
public sealed class MemeTranscodeDigestRepositoryTests : IDisposable
{
    private readonly TestDbContextFactory _factory = new();

    private readonly MemeTranscodeDigestRepository _repository;

    public MemeTranscodeDigestRepositoryTests()
    {
        _repository = new MemeTranscodeDigestRepository(_factory);
    }

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task UndeliveredRecordsAreReturnedInChronologicalOrder()
    {
        var now = DateTimeOffset.UtcNow;

        await AddAsync("second.mp4", now.AddMinutes(-1));
        await AddAsync("first.mp4", now.AddMinutes(-5));
        await AddAsync("delivered.mp4", now.AddMinutes(-10), deliveredAtUtc: now.AddDays(-1));

        var undelivered = await _repository.GetUndeliveredAsync(
            TestContext.Current.CancellationToken
        );

        Assert.Equal(["first.mp4", "second.mp4"], undelivered.Select(item => item.FilePath));
    }

    [Fact]
    public async Task MarkDelivered_SetsTimestampAndHidesRecordsFromUndelivered()
    {
        var now = DateTimeOffset.UtcNow;
        await AddAsync("a.mp4", now);
        await AddAsync("b.mp4", now);

        var undelivered = await _repository.GetUndeliveredAsync(
            TestContext.Current.CancellationToken
        );

        await _repository.MarkDeliveredAsync(
            undelivered.Select(item => item.Id).ToList(),
            now,
            TestContext.Current.CancellationToken
        );

        Assert.Empty(await _repository.GetUndeliveredAsync(TestContext.Current.CancellationToken));

        var lastDelivered = await _repository.GetLastDeliveredAtAsync(
            TestContext.Current.CancellationToken
        );

        Assert.NotNull(lastDelivered);
        Assert.True(
            Math.Abs((lastDelivered.Value - now).TotalMilliseconds) < 1,
            $"Ожидалось {now:O}, получено {lastDelivered.Value:O}"
        );
    }

    [Fact]
    public async Task LastDelivery_IsTheLatestDeliveryMoment()
    {
        var now = DateTimeOffset.UtcNow;

        await AddAsync("old.mp4", now.AddDays(-3), deliveredAtUtc: now.AddDays(-3));
        await AddAsync("new.mp4", now.AddDays(-1), deliveredAtUtc: now.AddDays(-1));

        var lastDelivered = await _repository.GetLastDeliveredAtAsync(
            TestContext.Current.CancellationToken
        );

        // timestamptz хранит микросекунды, поэтому точность сравнения — не тики.
        Assert.NotNull(lastDelivered);
        Assert.True(
            Math.Abs((lastDelivered.Value - now.AddDays(-1)).TotalMilliseconds) < 1,
            $"Ожидалось {now.AddDays(-1):O}, получено {lastDelivered.Value:O}"
        );
    }

    [Fact]
    public async Task Cleanup_RemovesOnlyDeliveredRecordsOlderThanCutoff()
    {
        var now = DateTimeOffset.UtcNow;

        await AddAsync("expired.mp4", now.AddDays(-40), deliveredAtUtc: now.AddDays(-40));
        await AddAsync("recent.mp4", now.AddDays(-5), deliveredAtUtc: now.AddDays(-5));
        await AddAsync("pending.mp4", now.AddDays(-40));

        var removed = await _repository.DeleteDeliveredBeforeAsync(
            now.AddDays(-30),
            TestContext.Current.CancellationToken
        );

        Assert.Equal(1, removed);

        var pending = await _repository.GetUndeliveredAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["pending.mp4"], pending.Select(item => item.FilePath));
    }

    [Fact]
    public async Task MarkDelivered_WithNoIds_DoesNotThrow()
    {
        await _repository.MarkDeliveredAsync(
            [],
            DateTimeOffset.UtcNow,
            TestContext.Current.CancellationToken
        );
    }

    private Task AddAsync(
        string filePath,
        DateTimeOffset occurredAtUtc,
        DateTimeOffset? deliveredAtUtc = null
    ) =>
        _repository.AddAsync(
            new MemeTranscodeConversion
            {
                FilePath = filePath,
                Succeeded = true,
                OccurredAtUtc = occurredAtUtc,
                DeliveredAtUtc = deliveredAtUtc,
            },
            TestContext.Current.CancellationToken
        );
}
