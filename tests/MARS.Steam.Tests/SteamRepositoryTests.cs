using MARS.Steam.Application.Models;
using MARS.Steam.Application.Ports;
using MARS.Steam.Application.Services;
using MARS.Steam.Domain.Entities;
using MARS.Steam.Infrastructure.Postgres.Data;
using MARS.Steam.Infrastructure.Postgres.Repositories;
using MARS.TestKit.Postgres;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.Steam.Tests;

internal sealed class SteamTestDbContextFactory : PostgresTestDbContextFactory<SteamDbContext>;

/// <summary>
/// Проверка на живой PostgreSQL из Testcontainers: настоящие миграции сервиса,
/// никакого InMemory/SQLite.
/// </summary>
public sealed class SteamRepositoryTests : IDisposable
{
    private readonly SteamTestDbContextFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task TargetStateSurvivesRoundTrip()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var streamerId = await SeedStreamerAsync(cancellationToken);
        var repository = new SteamTargetRepository(_factory, TimeProvider.System);

        var target = await repository.AddAsync(
            new SteamTarget
            {
                StreamerId = streamerId,
                SteamId64 = "76561197960287930",
                AppIds = [730, 570],
                DiscordUserId = "111",
                MessageTemplate = "{game}",
            },
            cancellationToken
        );

        target.LastAppId = 730;
        target.LastLobbyId = "109775241234567890";
        target.LastDestination = "discord:42";

        Assert.True(await repository.UpdateAsync(target, cancellationToken));

        var reloaded = await repository.GetAsync(target.Id, cancellationToken);

        Assert.NotNull(reloaded);
        Assert.Equal("76561197960287930", reloaded.SteamId64);
        Assert.Equal([730, 570], reloaded.AppIds);
        Assert.Equal(730, reloaded.LastAppId);
        Assert.Equal("109775241234567890", reloaded.LastLobbyId);
        Assert.Equal("discord:42", reloaded.LastDestination);
        Assert.Equal("twitch-user", reloaded.Streamer.TwitchLogin);
    }

    [Fact]
    public async Task DisabledStreamerOrTargetIsNotListedForPolling()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var streamerId = await SeedStreamerAsync(cancellationToken);
        var disabledStreamerId = await SeedStreamerAsync(cancellationToken, enabled: false);
        var repository = new SteamTargetRepository(_factory, TimeProvider.System);

        await repository.AddAsync(
            new SteamTarget
            {
                StreamerId = streamerId,
                SteamId64 = "76561197960287930",
                AppIds = [730],
            },
            cancellationToken
        );

        await repository.AddAsync(
            new SteamTarget
            {
                StreamerId = streamerId,
                SteamId64 = "76561197960287931",
                AppIds = [730],
                IsEnabled = false,
            },
            cancellationToken
        );

        await repository.AddAsync(
            new SteamTarget
            {
                StreamerId = disabledStreamerId,
                SteamId64 = "76561197960287932",
                AppIds = [730],
            },
            cancellationToken
        );

        var enabled = await repository.ListEnabledAsync(cancellationToken);

        var only = Assert.Single(enabled);

        Assert.Equal("76561197960287930", only.SteamId64);
        Assert.Equal("twitch-user", only.Streamer.TwitchLogin);
    }

    [Fact]
    public async Task AppNameIsCachedAndOverwritten()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var repository = new SteamAppNameRepository(_factory);

        await repository.SaveAsync(
            new SteamAppName
            {
                AppId = 730,
                Name = "Counter-Strike 2",
                ResolvedAtUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            },
            cancellationToken
        );

        await repository.SaveAsync(
            new SteamAppName
            {
                AppId = 730,
                Name = "Counter-Strike",
                ResolvedAtUtc = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc),
            },
            cancellationToken
        );

        var stored = await repository.GetAsync(730, cancellationToken);

        Assert.NotNull(stored);
        Assert.Equal("Counter-Strike", stored.Name);
        Assert.Equal(DateTimeKind.Utc, stored.ResolvedAtUtc.Kind);
    }

    [Fact]
    public async Task AccountTokenIsEncryptedInDatabase()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var repository = new SteamAccountRepository(
            _factory,
            new PrefixTokenProtector(),
            TimeProvider.System,
            NullLogger<SteamAccountRepository>.Instance
        );

        await repository.SaveAsync(
            new SteamAccount
            {
                SteamId64 = "76561197960287930",
                AccountName = "mars",
                RefreshToken = "secret-token",
                CreatedAtUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            },
            cancellationToken
        );

        await using (var context = await _factory.CreateDbContextAsync(cancellationToken))
        {
            var raw = await context.Accounts.AsNoTracking().SingleAsync(cancellationToken);

            Assert.Equal("enc:secret-token", raw.RefreshToken);
        }

        var read = await repository.GetAsync(cancellationToken);

        Assert.Equal("secret-token", read?.RefreshToken);
    }

    private async Task<long> SeedStreamerAsync(
        CancellationToken cancellationToken,
        bool enabled = true
    )
    {
        await using var context = await _factory.CreateDbContextAsync(cancellationToken);
        var now = DateTime.UtcNow;

        var streamer = new SteamStreamer
        {
            TwitchLogin = enabled ? "twitch-user" : "twitch-disabled",
            IsEnabled = enabled,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };

        context.Streamers.Add(streamer);
        await context.SaveChangesAsync(cancellationToken);

        return streamer.Id;
    }

    private sealed class PrefixTokenProtector : ITokenProtector
    {
        public string Protect(string token) => $"enc:{token}";

        public string? Unprotect(string protectedToken) =>
            protectedToken.StartsWith("enc:", StringComparison.Ordinal)
                ? protectedToken[4..]
                : null;
    }
}
