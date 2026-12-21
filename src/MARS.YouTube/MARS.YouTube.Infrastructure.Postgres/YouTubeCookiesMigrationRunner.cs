using MARS.YouTube.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MARS.YouTube.Infrastructure.Postgres;

/// <summary>
/// Ленивое применение миграций БД cookies. Не вызывается на этапе старта хоста,
/// поэтому недоступная БД не мешает запуску сервиса.
/// </summary>
public sealed class YouTubeCookiesMigrationRunner(
    IDbContextFactory<YouTubeCookiesDbContext> factory,
    ILogger<YouTubeCookiesMigrationRunner> logger
)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private volatile bool _migrated;

    public async Task EnsureReadyAsync(CancellationToken cancellationToken)
    {
        if (_migrated)
        {
            return;
        }

        await _gate.WaitAsync(cancellationToken);

        try
        {
            if (_migrated)
            {
                return;
            }

            await using var context = await factory.CreateDbContextAsync(cancellationToken);
            await context.Database.MigrateAsync(cancellationToken);
            _migrated = true;
            logger.LogInformation("Схема managed cookies MARS.YouTube готова.");
        }
        finally
        {
            _gate.Release();
        }
    }
}
