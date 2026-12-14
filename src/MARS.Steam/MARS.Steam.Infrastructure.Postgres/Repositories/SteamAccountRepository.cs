using MARS.Steam.Application.Ports;
using MARS.Steam.Domain.Entities;
using MARS.Steam.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MARS.Steam.Infrastructure.Postgres.Repositories;

/// <summary>
/// Единственная учётная запись Steam. Refresh token шифруется на записи и
/// расшифровывается на чтении — открытым текстом в базу он не попадает.
/// </summary>
public sealed class SteamAccountRepository(
    IDbContextFactory<SteamDbContext> contextFactory,
    ITokenProtector tokenProtector,
    TimeProvider timeProvider,
    ILogger<SteamAccountRepository> logger
) : ISteamAccountRepository
{
    public async Task<SteamAccount?> GetAsync(CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var account = await context
            .Accounts.AsNoTracking()
            .OrderBy(entity => entity.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (account?.RefreshToken is not null)
        {
            account.RefreshToken = tokenProtector.Unprotect(account.RefreshToken);
        }

        return account;
    }

    public async Task SaveAsync(SteamAccount account, CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var existing =
            account.Id == 0
                ? await context
                    .Accounts.OrderBy(entity => entity.Id)
                    .FirstOrDefaultAsync(cancellationToken)
                : await context.Accounts.FirstOrDefaultAsync(
                    entity => entity.Id == account.Id,
                    cancellationToken
                );

        if (existing is null)
        {
            existing = new SteamAccount
            {
                CreatedAtUtc =
                    account.CreatedAtUtc == default
                        ? timeProvider.GetUtcNow().UtcDateTime
                        : account.CreatedAtUtc,
            };

            await context.Accounts.AddAsync(existing, cancellationToken);
        }

        existing.SteamId64 = account.SteamId64;
        existing.AccountName = account.AccountName;
        existing.LastLogonAtUtc = account.LastLogonAtUtc;
        existing.LastError = account.LastError;
        existing.RefreshToken = account.RefreshToken is null
            ? null
            : tokenProtector.Protect(account.RefreshToken);

        await context.SaveChangesAsync(cancellationToken);

        account.Id = existing.Id;
        account.CreatedAtUtc = existing.CreatedAtUtc;
    }

    public async Task DeleteAsync(CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var accounts = await context.Accounts.ToListAsync(cancellationToken);

        if (accounts.Count == 0)
        {
            logger.LogDebug("Удалять нечего: учётная запись Steam не подключена");

            return;
        }

        context.Accounts.RemoveRange(accounts);
        await context.SaveChangesAsync(cancellationToken);
    }
}
