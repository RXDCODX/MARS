using MARS.Steam.Application.Models;
using MARS.Steam.Application.Ports;
using MARS.Steam.Application.Services;
using MARS.Steam.Domain.Entities;
using MARS.Steam.Infrastructure.Postgres.Data;
using MARS.Steam.Infrastructure.Postgres.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.Steam.Tests;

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

    [Fact]
    public async Task StreamerCrudRoundTrip()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var repository = new SteamStreamerRepository(_factory, TimeProvider.System);

        var added = await repository.AddAsync(
            new SteamStreamer { TwitchLogin = "streamer", DiscordGuildId = "guild" },
            cancellationToken
        );

        Assert.True(added.Id > 0);
        Assert.Equal(added.CreatedAtUtc, added.UpdatedAtUtc);

        var listed = await repository.ListAsync(cancellationToken);

        Assert.Single(listed);
        Assert.Equal("streamer", listed[0].TwitchLogin);

        var loaded = await repository.GetAsync(added.Id, cancellationToken);

        Assert.NotNull(loaded);
        Assert.Equal("guild", loaded.DiscordGuildId);

        loaded.TwitchLogin = "renamed";
        loaded.DiscordChannelId = "channel";

        Assert.True(await repository.UpdateAsync(loaded, cancellationToken));
        Assert.Equal(
            "renamed",
            (await repository.GetAsync(added.Id, cancellationToken))?.TwitchLogin
        );

        Assert.False(
            await repository.UpdateAsync(
                new SteamStreamer { Id = added.Id + 100, TwitchLogin = "ghost" },
                cancellationToken
            )
        );

        Assert.True(await repository.DeleteAsync(added.Id, cancellationToken));
        Assert.False(await repository.DeleteAsync(added.Id, cancellationToken));
        Assert.Empty(await repository.ListAsync(cancellationToken));
    }

    [Fact]
    public async Task DeletingTargetRemovesOnlyThatRow()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var streamerId = await SeedStreamerAsync(cancellationToken);
        var repository = new SteamTargetRepository(_factory, TimeProvider.System);

        var target = await repository.AddAsync(
            new SteamTarget
            {
                StreamerId = streamerId,
                SteamId64 = "76561197960287930",
                AppIds = [730],
            },
            cancellationToken
        );

        Assert.True(await repository.DeleteAsync(target.Id, cancellationToken));
        Assert.False(await repository.DeleteAsync(target.Id, cancellationToken));
        Assert.Empty(await repository.ListEnabledAsync(cancellationToken));
    }

    [Fact]
    public async Task DeletingAccountClearsSingleRow()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var repository = new SteamAccountRepository(
            _factory,
            new PrefixTokenProtector(),
            TimeProvider.System,
            NullLogger<SteamAccountRepository>.Instance
        );

        await repository.SaveAsync(
            new SteamAccount { SteamId64 = "76561197960287930", RefreshToken = "token" },
            cancellationToken
        );

        await repository.DeleteAsync(cancellationToken);

        Assert.Null(await repository.GetAsync(cancellationToken));

        // Повторное удаление пустой таблицы не падает.
        await repository.DeleteAsync(cancellationToken);
    }

    [Fact]
    public async Task ServiceSettingsDefaultToTrueAndSurviveRoundTrip()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var repository = new SteamServiceSettingsRepository(_factory);

        var initial = await repository.GetAsync(cancellationToken);

        Assert.Equal(1, initial.Id);
        Assert.True(initial.ForwardLobbyInvites);

        initial.ForwardLobbyInvites = false;
        await repository.SaveAsync(initial, cancellationToken);

        var reloaded = await new SteamServiceSettingsRepository(_factory).GetAsync(
            cancellationToken
        );

        Assert.False(reloaded.ForwardLobbyInvites);
    }

    [Fact]
    public async Task ServiceSettingsFallBackToDefaultWhenRowIsMissing()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        await using (var context = await _factory.CreateDbContextAsync(cancellationToken))
        {
            await context.ServiceSettings.ExecuteDeleteAsync(cancellationToken);
        }

        var settings = await new SteamServiceSettingsRepository(_factory).GetAsync(
            cancellationToken
        );

        Assert.True(settings.ForwardLobbyInvites);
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
