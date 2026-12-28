using MARS.Settings.Application;
using MARS.Settings.Infrastructure.Postgres.Repositories;
using Microsoft.EntityFrameworkCore;

namespace MARS.Settings.Tests.Services;

/// <summary>
/// Настройка техканала проверки Discord поверх живой PostgreSQL и настоящей
/// миграции: пустая стартовая строка, сохранение, очистка и перезапись.
/// </summary>
public sealed class DiscordHealthCheckSettingServiceTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 10, 0, 0, TimeSpan.Zero);

    private readonly SettingsTestDbContextFactory _factory = new();
    private readonly FixedTimeProvider _time = new(Now);
    private readonly RecordingActivityLogger _activity = new();
    private readonly DiscordHealthCheckSettingService _service;

    public DiscordHealthCheckSettingServiceTests()
    {
        _service = new DiscordHealthCheckSettingService(
            new DiscordHealthCheckSettingRepository(_factory),
            _activity,
            _time
        );
    }

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task MigrationSeedsSingletonWithEmptyChannel()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var context = await _factory.CreateDbContextAsync(ct);

        Assert.Contains(
            await context.Database.GetAppliedMigrationsAsync(ct),
            migration =>
                migration.EndsWith("_AddDiscordHealthCheckSetting", StringComparison.Ordinal)
        );

        var setting = await context.DiscordHealthCheckSettings.SingleAsync(ct);
        Assert.Equal(1, setting.Id);
        Assert.Null(setting.HealthCheckChannelId);
    }

    [Fact]
    public async Task GetInitiallyReturnsEmptyChannel()
    {
        var snapshot = await _service.GetAsync(TestContext.Current.CancellationToken);

        Assert.Null(snapshot.ChannelId);
        Assert.Equal(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), snapshot.UpdatedAtUtc);
    }

    [Fact]
    public async Task SetChannelPersistsValueAndClearRemovesIt()
    {
        var ct = TestContext.Current.CancellationToken;

        var saved = await _service.SetChannelIdAsync(1524029812459573348, ct);
        Assert.Equal(1524029812459573348UL, saved.ChannelId);
        Assert.Equal(Now.UtcDateTime, saved.UpdatedAtUtc);
        Assert.Equal(1524029812459573348UL, (await _service.GetAsync(ct)).ChannelId);

        _time.Now = Now.AddMinutes(5);
        var cleared = await _service.SetChannelIdAsync(null, ct);

        Assert.Null(cleared.ChannelId);
        Assert.Equal(Now.AddMinutes(5).UtcDateTime, cleared.UpdatedAtUtc);
        var persisted = await _service.GetAsync(ct);
        Assert.Null(persisted.ChannelId);
        Assert.Equal(Now.AddMinutes(5).UtcDateTime, persisted.UpdatedAtUtc);
    }

    [Fact]
    public async Task ZeroChannelIsRejectedBeforeSaving()
    {
        var ct = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            _service.SetChannelIdAsync(0, ct)
        );

        Assert.Null((await _service.GetAsync(ct)).ChannelId);
    }

    [Fact]
    public async Task ChangingChannelLogsSetAndClearActivities()
    {
        var ct = TestContext.Current.CancellationToken;

        await _service.SetChannelIdAsync(42, ct);
        await _service.SetChannelIdAsync(null, ct);

        Assert.Collection(
            _activity.Activities,
            first =>
            {
                Assert.Equal("settings", first.Category);
                Assert.Equal("discord-health-channel-set", first.Action);
                Assert.Equal("42", first.Metadata!["channelId"]);
            },
            second =>
            {
                Assert.Equal("discord-health-channel-cleared", second.Action);
                Assert.Null(second.Metadata!["channelId"]);
            }
        );
    }

    [Fact]
    public async Task RepositoryCreatesMissingRowDefensively()
    {
        var ct = TestContext.Current.CancellationToken;
        await using (var context = await _factory.CreateDbContextAsync(ct))
        {
            context.DiscordHealthCheckSettings.RemoveRange(context.DiscordHealthCheckSettings);
            await context.SaveChangesAsync(ct);
        }

        await _service.SetChannelIdAsync(99, ct);

        Assert.Equal(99UL, (await _service.GetAsync(ct)).ChannelId);
    }
}
