using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MARS.Telegram.Application.Services;
using MARS.Telegram.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MARS.Telegram.Infrastructure.Postgres.Services;

[ExcludeFromCodeCoverage]
public sealed class TelegramWhitelistService(IDbContextFactory<ChatDbContext> dbContextFactory)
    : ITelegramWhitelistService
{
    public async Task<IReadOnlyList<PyroAlertsWhitelistEntry>> GetPyroAlertsUsersAsync(
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await db
            .TelegramUsers.AsNoTracking()
            .Where(user => user.PyroAlertsAccess || user.PyroAlertsChatMember)
            .OrderBy(user => user.Name)
            .Select(user => new PyroAlertsWhitelistEntry(
                string.IsNullOrWhiteSpace(user.Name) ? user.UserId.ToString() : user.Name,
                user.PyroAlertsAccess
                    ? user.PyroAlertsChatMember
                        ? "manual+chat"
                        : "manual"
                    : "chat"
            ))
            .ToListAsync(cancellationToken);
    }
}
