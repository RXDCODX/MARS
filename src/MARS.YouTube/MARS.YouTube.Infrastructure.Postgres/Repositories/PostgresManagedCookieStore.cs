using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using MARS.YouTube.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace MARS.YouTube.Infrastructure.Postgres.Repositories;

/// <summary>
/// PostgreSQL-хранилище managed cookies: одна строка на провайдера, только
/// шифротекст, ревизия и безопасные метаданные.
/// </summary>
public sealed class PostgresManagedCookieStore(
    IDbContextFactory<YouTubeCookiesDbContext> factory,
    YouTubeCookiesMigrationRunner migrationRunner
) : IManagedCookieStore
{
    private const int SaveAttempts = 5;

    public Task EnsureReadyAsync(CancellationToken cancellationToken) =>
        migrationRunner.EnsureReadyAsync(cancellationToken);

    public async Task<IReadOnlyList<StoredManagedCookieJar>> LoadAllAsync(
        CancellationToken cancellationToken
    )
    {
        await EnsureReadyAsync(cancellationToken);
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        var rows = await context
            .CookieJars.AsNoTracking()
            .OrderBy(item => item.Provider)
            .ToListAsync(cancellationToken);

        return rows.Select(Map).ToList();
    }

    public async Task<StoredManagedCookieJar> SaveAsync(
        NewManagedCookieJar jar,
        CancellationToken cancellationToken
    )
    {
        await EnsureReadyAsync(cancellationToken);
        var slug = CookieProviderIds.ToSlug(jar.Provider);
        var domains = string.Join('\n', jar.Domains);

        for (var attempt = 1; ; attempt++)
        {
            await using var context = await factory.CreateDbContextAsync(cancellationToken);
            var entity = await context.CookieJars.FirstOrDefaultAsync(
                item => item.Provider == slug,
                cancellationToken
            );

            if (entity is null)
            {
                entity = new YouTubeCookieEntity
                {
                    Provider = slug,
                    Revision = 1,
                    ProtectedPayload = jar.EncryptedPayload,
                    CookieCount = jar.CookieCount,
                    DomainsSummary = domains,
                    UpdatedAtUtc = jar.UpdatedAtUtc.UtcDateTime,
                    VerifiedAtUtc = jar.VerifiedAtUtc?.UtcDateTime,
                    VerificationStatus = jar.VerificationStatus,
                    VerificationMessage = jar.VerificationMessage,
                };
                context.CookieJars.Add(entity);
            }
            else
            {
                entity.Revision += 1;
                entity.ProtectedPayload = jar.EncryptedPayload;
                entity.CookieCount = jar.CookieCount;
                entity.DomainsSummary = domains;
                entity.UpdatedAtUtc = jar.UpdatedAtUtc.UtcDateTime;
                entity.VerifiedAtUtc = jar.VerifiedAtUtc?.UtcDateTime;
                entity.VerificationStatus = jar.VerificationStatus;
                entity.VerificationMessage = jar.VerificationMessage;
            }

            try
            {
                await context.SaveChangesAsync(cancellationToken);

                return Map(entity);
            }
            catch (DbUpdateConcurrencyException) when (attempt < SaveAttempts)
            {
                // Другая реплика изменила строку: перечитываем и сохраняем
                // целую строку заново, не смешивая jar-ы.
            }
            catch (DbUpdateException exception)
                when (attempt < SaveAttempts
                    && exception.InnerException
                        is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }
                )
            {
                // Параллельная вставка той же строки.
            }
        }
    }

    public async Task<StoredManagedCookieJar?> TryUpdateVerificationAsync(
        string provider,
        int expectedRevision,
        string verificationStatus,
        string? verificationMessage,
        DateTimeOffset? verifiedAtUtc,
        CancellationToken cancellationToken
    )
    {
        await EnsureReadyAsync(cancellationToken);
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        var entity = await context.CookieJars.FirstOrDefaultAsync(
            item => item.Provider == provider,
            cancellationToken
        );

        if (entity is null || entity.Revision != expectedRevision)
        {
            return null;
        }

        entity.Revision += 1;
        entity.VerificationStatus = verificationStatus;
        entity.VerificationMessage = verificationMessage;
        entity.VerifiedAtUtc = verifiedAtUtc?.UtcDateTime;

        try
        {
            await context.SaveChangesAsync(cancellationToken);

            return Map(entity);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Конкурентное обновление: вызывающий код повторит операцию.
            return null;
        }
    }

    public async Task<bool> DeleteAsync(
        string provider,
        int? expectedRevision,
        CancellationToken cancellationToken
    )
    {
        await EnsureReadyAsync(cancellationToken);

        for (var attempt = 1; ; attempt++)
        {
            await using var context = await factory.CreateDbContextAsync(cancellationToken);
            var entity = await context.CookieJars.FirstOrDefaultAsync(
                item => item.Provider == provider,
                cancellationToken
            );

            if (entity is null)
            {
                return true;
            }

            if (expectedRevision is not null && entity.Revision != expectedRevision)
            {
                return false;
            }

            context.CookieJars.Remove(entity);

            try
            {
                await context.SaveChangesAsync(cancellationToken);

                return true;
            }
            catch (DbUpdateConcurrencyException) when (attempt < SaveAttempts)
            {
                // Строка изменилась между чтением и удалением: перечитываем
                // и проверяем ожидаемую ревизию снова.
            }
        }
    }

    private static StoredManagedCookieJar Map(YouTubeCookieEntity entity)
    {
        if (!CookieProviderIds.TryParse(entity.Provider, out var provider))
        {
            throw new InvalidOperationException($"Unknown cookie provider '{entity.Provider}'.");
        }

        var domains = entity
            .DomainsSummary.Split(
                '\n',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            )
            .ToList();

        return new StoredManagedCookieJar(
            provider,
            entity.ProtectedPayload,
            entity.Revision,
            entity.CookieCount,
            domains,
            new DateTimeOffset(DateTime.SpecifyKind(entity.UpdatedAtUtc, DateTimeKind.Utc)),
            entity.VerifiedAtUtc is null
                ? null
                : new DateTimeOffset(
                    DateTime.SpecifyKind(entity.VerifiedAtUtc.Value, DateTimeKind.Utc)
                ),
            entity.VerificationStatus,
            entity.VerificationMessage
        );
    }
}
