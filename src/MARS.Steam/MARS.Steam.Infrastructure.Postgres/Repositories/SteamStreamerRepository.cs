using MARS.Steam.Application.Ports;
using MARS.Steam.Domain.Entities;
using MARS.Steam.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;

namespace MARS.Steam.Infrastructure.Postgres.Repositories;

/// <summary>Стримеры с целями: список для экрана управления и правка одной строки.</summary>
public sealed class SteamStreamerRepository(
    IDbContextFactory<SteamDbContext> contextFactory,
    TimeProvider timeProvider
) : ISteamStreamerRepository
{
    public async Task<IReadOnlyList<SteamStreamer>> ListAsync(
        CancellationToken cancellationToken = default
    )
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        return await context
            .Streamers.AsNoTracking()
            .Include(streamer => streamer.Targets)
            .OrderBy(streamer => streamer.TwitchLogin)
            .ToListAsync(cancellationToken);
    }

    public async Task<SteamStreamer?> GetAsync(
        long id,
        CancellationToken cancellationToken = default
    )
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        return await context
            .Streamers.AsNoTracking()
            .Include(streamer => streamer.Targets)
            .FirstOrDefaultAsync(streamer => streamer.Id == id, cancellationToken);
    }

    public async Task<SteamStreamer> AddAsync(
        SteamStreamer streamer,
        CancellationToken cancellationToken = default
    )
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var now = timeProvider.GetUtcNow().UtcDateTime;

        streamer.CreatedAtUtc = now;
        streamer.UpdatedAtUtc = now;

        await context.Streamers.AddAsync(streamer, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        return streamer;
    }

    public async Task<bool> UpdateAsync(
        SteamStreamer streamer,
        CancellationToken cancellationToken = default
    )
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var existing = await context.Streamers.FirstOrDefaultAsync(
            entity => entity.Id == streamer.Id,
            cancellationToken
        );

        if (existing is null)
        {
            return false;
        }

        existing.TwitchLogin = streamer.TwitchLogin;
        existing.TwitchId = streamer.TwitchId;
        existing.DiscordGuildId = streamer.DiscordGuildId;
        existing.DiscordChannelId = streamer.DiscordChannelId;
        existing.IsEnabled = streamer.IsEnabled;
        existing.UpdatedAtUtc = timeProvider.GetUtcNow().UtcDateTime;

        await context.SaveChangesAsync(cancellationToken);
        streamer.UpdatedAtUtc = existing.UpdatedAtUtc;

        return true;
    }

    public async Task<bool> DeleteAsync(long id, CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var existing = await context.Streamers.FirstOrDefaultAsync(
            entity => entity.Id == id,
            cancellationToken
        );

        if (existing is null)
        {
            return false;
        }

        context.Streamers.Remove(existing);
        await context.SaveChangesAsync(cancellationToken);

        return true;
    }
}
