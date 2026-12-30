using MARS.Alerts.Tests.EmojiRoulette;
using MARS.Modules.Alerts.Infrastructure.Postgres.Data;
using MARS.Modules.Alerts.Infrastructure.Postgres.Entities;
using MARS.Modules.Alerts.Infrastructure.Postgres.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Alerts.Tests.VoiceActivation;

public class VoiceActivationSettingsServiceTests : IDisposable
{
    private readonly AlertsTestDbContextFactory _factory = new();
    private readonly ManualTimeProvider _time = new(
        new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero)
    );

    public void Dispose()
    {
        _factory.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task GetAsync_CreatesDefaultRow()
    {
        var ct = TestContext.Current.CancellationToken;
        var service = CreateService();

        var result = await service.GetAsync(ct);

        Assert.True(result.Success);
        Assert.Equal(5, result.Result!.GlobalCooldownSeconds);
        Assert.Equal(30, result.Result.PerAlertCooldownSeconds);
        Assert.Equal(20, result.Result.TranscriptWindowWords);
        Assert.False(result.Result.IsPaused);

        await using var context = await _factory.CreateDbContextAsync(ct);
        var stored = await context.VoiceActivationSettings.SingleAsync(ct);
        Assert.Equal(1, stored.Id);
        Assert.Equal(_time.GetUtcNow().UtcDateTime, stored.UpdatedAtUtc);
    }

    [Fact]
    public async Task UpdateAsync_PersistsValuesAndKeepsPause()
    {
        var ct = TestContext.Current.CancellationToken;
        var service = CreateService();

        await service.SetPausedAsync(true, ct);
        var result = await service.UpdateAsync(10, 40, 30, ct);

        Assert.True(result.Success);
        Assert.Equal(10, result.Result!.GlobalCooldownSeconds);
        Assert.Equal(40, result.Result.PerAlertCooldownSeconds);
        Assert.Equal(30, result.Result.TranscriptWindowWords);
        Assert.True(result.Result.IsPaused);

        await using var context = await _factory.CreateDbContextAsync(ct);
        var stored = await context.VoiceActivationSettings.SingleAsync(ct);
        Assert.Equal(10, stored.GlobalCooldownSeconds);
        Assert.Equal(40, stored.PerAlertCooldownSeconds);
        Assert.Equal(30, stored.TranscriptWindowWords);
        Assert.True(stored.IsPaused);
    }

    [Theory]
    [InlineData(-1, 30, 20)]
    [InlineData(3601, 30, 20)]
    [InlineData(5, -1, 20)]
    [InlineData(5, 3601, 20)]
    [InlineData(5, 30, 4)]
    [InlineData(5, 30, 101)]
    public async Task UpdateAsync_RejectsOutOfRangeValues(int global, int perAlert, int windowWords)
    {
        var ct = TestContext.Current.CancellationToken;
        var service = CreateService();

        var result = await service.UpdateAsync(global, perAlert, windowWords, ct);

        Assert.False(result.Success);

        await using var context = await _factory.CreateDbContextAsync(ct);
        Assert.Equal(0, await context.VoiceActivationSettings.CountAsync(ct));
    }

    [Fact]
    public async Task SetPausedAsync_PersistsState()
    {
        var ct = TestContext.Current.CancellationToken;
        var service = CreateService();

        var paused = await service.SetPausedAsync(true, ct);
        var resumed = await service.SetPausedAsync(false, ct);

        Assert.True(paused.Result!.IsPaused);
        Assert.False(resumed.Result!.IsPaused);

        await using var context = await _factory.CreateDbContextAsync(ct);
        Assert.False((await context.VoiceActivationSettings.SingleAsync(ct)).IsPaused);
    }

    [Fact]
    public void VoiceActivationSettings_LivesInAlertsSchema()
    {
        using var context = _factory.CreateDbContext();

        var entity = context.Model.FindEntityType(typeof(VoiceActivationSettings));

        Assert.NotNull(entity);
        Assert.Equal("alerts", entity!.GetSchema());
        Assert.Equal("VoiceActivationSettings", entity!.GetTableName());
    }

    [Fact]
    public async Task ConcurrentFirstAccess_CreatesSingleRowWithoutErrors()
    {
        var ct = TestContext.Current.CancellationToken;
        var service = CreateService();
        var operations = Enumerable
            .Range(0, 12)
            .Select(
                (index) =>
                    (index % 3) switch
                    {
                        0 => service.GetAsync(ct),
                        1 => service.UpdateAsync(5, 30, 20, ct),
                        _ => service.SetPausedAsync(false, ct),
                    }
            )
            .ToArray();

        var results = await Task.WhenAll(operations);

        Assert.All(results, result => Assert.True(result.Success, result.ErrorMessage));
        await using var context = await _factory.CreateDbContextAsync(ct);
        Assert.Equal(1, await context.VoiceActivationSettings.CountAsync(ct));
    }

    [Fact]
    public async Task GetAsync_ReturnsStableErrorWithoutExceptionDetails()
    {
        var ct = TestContext.Current.CancellationToken;
        var factory = new Mock<IDbContextFactory<AlertsDbContext>>();
        factory
            .Setup(item => item.CreateDbContextAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("secret connection string"));
        var service = new VoiceActivationSettingsService(
            factory.Object,
            _time,
            NullLogger<VoiceActivationSettingsService>.Instance
        );

        var result = await service.GetAsync(ct);

        Assert.False(result.Success);
        Assert.Equal("Не удалось прочитать настройки голосовой активации.", result.ErrorMessage);
        Assert.DoesNotContain("secret", result.ErrorMessage!);
    }

    [Fact]
    public async Task GetAsync_RethrowsCancellation()
    {
        var service = CreateService();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.GetAsync(cts.Token));
    }

    private VoiceActivationSettingsService CreateService() =>
        new(_factory, _time, NullLogger<VoiceActivationSettingsService>.Instance);
}
