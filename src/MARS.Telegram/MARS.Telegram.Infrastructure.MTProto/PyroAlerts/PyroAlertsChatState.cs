using MARS.Shared.Kernel.Observability;
using MARS.Telegram.Domain.Entities;
using MARS.Telegram.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;
using static MARS.Shared.Constants.Telegram.PyroAlertsChatStateConstants;

namespace MARS.Telegram.Infrastructure.MTProto.PyroAlerts;

/// <summary>
/// Пауза ленты PyroAlerts. Состояние лежит в <c>TelegramRootState</c> рядом с
/// флагом RandomMem, поэтому переживает рестарт и не требует схемы БД.
/// </summary>
public sealed class PyroAlertsChatState(
    IDbContextFactory<ChatDbContext> dbContextFactory,
    IBusinessActivityLogger businessActivity
)
{
    public async Task<bool> IsStoppedAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var value = await db
            .TelegramRootState.AsNoTracking()
            .Where(state => state.Name == StopStateName)
            .Select(state => state.Value)
            .FirstOrDefaultAsync(cancellationToken);

        return bool.TryParse(value, out var stopped) && stopped;
    }

    public async Task<bool> SetStoppedAsync(
        bool stopped,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var state = await db.TelegramRootState.FirstOrDefaultAsync(
            row => row.Name == StopStateName,
            cancellationToken
        );

        if (state is null)
        {
            db.TelegramRootState.Add(
                new TelegramRootState
                {
                    Name = StopStateName,
                    Value = stopped.ToString(),
                    Description = "PyroAlerts: приём медиа из донатного чата остановлен",
                    TypeDescription = "bool",
                }
            );
        }
        else
        {
            state.Value = stopped.ToString();
        }

        await db.SaveChangesAsync(cancellationToken);

        businessActivity.Log(
            new BusinessActivity
            {
                Category = "pyro-alerts",
                Action = stopped ? "feed-paused" : "feed-resumed",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "admin",
                ActorDisplayName = "MARS.Telegram",
                Platform = "telegram",
                SubjectType = "pyro-alerts-chat",
                Summary = stopped
                    ? "приём медиа из донатного чата остановлен"
                    : "приём медиа из донатного чата возобновлён",
            }
        );

        return stopped;
    }
}
