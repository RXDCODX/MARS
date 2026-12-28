using MARS.Settings.Application;
using MARS.Settings.Domain;
using MARS.Settings.Infrastructure.Postgres.Data;
using MARS.Shared.Constants.Settings;
using Microsoft.EntityFrameworkCore;

namespace MARS.Settings.Infrastructure.Postgres.Repositories;

/// <summary>Хранилище настройки техканала проверки Discord.</summary>
public sealed class DiscordHealthCheckSettingRepository(
    IDbContextFactory<SettingsDbContext> contextFactory
) : IDiscordHealthCheckSettingRepository
{
    public async Task<DiscordHealthCheckSetting?> GetAsync(CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        return await context
            .DiscordHealthCheckSettings.AsNoTracking()
            .FirstOrDefaultAsync(
                setting => setting.Id == DiscordHealthCheckSettingConstants.SingletonId,
                cancellationToken
            );
    }

    public async Task SetChannelIdAsync(
        ulong? channelId,
        DateTime updatedAtUtc,
        CancellationToken cancellationToken
    )
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var setting = await context.DiscordHealthCheckSettings.FirstOrDefaultAsync(
            item => item.Id == DiscordHealthCheckSettingConstants.SingletonId,
            cancellationToken
        );

        if (setting is null)
        {
            context.DiscordHealthCheckSettings.Add(
                new DiscordHealthCheckSetting
                {
                    Id = DiscordHealthCheckSettingConstants.SingletonId,
                    HealthCheckChannelId = channelId,
                    UpdatedAtUtc = updatedAtUtc,
                }
            );
        }
        else
        {
            setting.HealthCheckChannelId = channelId;
            setting.UpdatedAtUtc = updatedAtUtc;
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
