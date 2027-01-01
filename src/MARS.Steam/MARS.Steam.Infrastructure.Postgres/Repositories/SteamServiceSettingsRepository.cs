using MARS.Shared.Constants.Steam;
using MARS.Steam.Application.Ports;
using MARS.Steam.Domain.Entities;
using MARS.Steam.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;

namespace MARS.Steam.Infrastructure.Postgres.Repositories;

/// <summary>Единственная строка глобальных настроек сервиса Steam.</summary>
public sealed class SteamServiceSettingsRepository(IDbContextFactory<SteamDbContext> contextFactory)
    : ISteamServiceSettingsRepository
{
    public async Task<SteamServiceSettings> GetAsync(CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var stored = await context
            .ServiceSettings.AsNoTracking()
            .FirstOrDefaultAsync(
                settings => settings.Id == SteamServiceSettingsConstants.SingletonId,
                cancellationToken
            );

        return stored ?? new SteamServiceSettings();
    }

    public async Task SaveAsync(
        SteamServiceSettings settings,
        CancellationToken cancellationToken = default
    )
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var existing = await context.ServiceSettings.FirstOrDefaultAsync(
            item => item.Id == SteamServiceSettingsConstants.SingletonId,
            cancellationToken
        );

        if (existing is null)
        {
            context.ServiceSettings.Add(
                new SteamServiceSettings
                {
                    Id = SteamServiceSettingsConstants.SingletonId,
                    ForwardLobbyInvites = settings.ForwardLobbyInvites,
                }
            );
        }
        else
        {
            existing.ForwardLobbyInvites = settings.ForwardLobbyInvites;
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
