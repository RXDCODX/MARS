using MARS.Admin.Infrastructure.Postgres.Data;
using MARS.TestKit.Postgres;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace MARS.Admin.Tests.Migrations;

/// <summary>
/// Миграция AddConstantOverrides на живой PostgreSQL только создаёт пустую
/// таблицу: перенос действующих ключей RootState делает следующая миграция,
/// поэтому технические строки сюда не попадают. Откат удаляет таблицу.
/// </summary>
public sealed class AddConstantOverridesMigrationTests
{
    private const string MigrationFragment = "AddConstantOverrides";

    [Fact]
    public async Task CreatesEmptyTableAndStaysReversible()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var databaseName = "mars_test_migration_" + Guid.NewGuid().ToString("N");
        var connectionString = await MarsPostgres.CreateDatabaseAsync(
            databaseName,
            cancellationToken
        );

        try
        {
            var options = new DbContextOptionsBuilder<AdminDbContext>()
                .UseNpgsql(
                    connectionString,
                    npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "admin")
                )
                .Options;
            await using var context = new AdminDbContext(options);

            var migrations = context.Database.GetMigrations().ToList();
            var targetIndex = migrations.FindIndex(name =>
                name.Contains(MigrationFragment, StringComparison.Ordinal)
            );
            Assert.True(targetIndex > 0, "Миграция ConstantOverrides не найдена.");
            var previousMigration = migrations[targetIndex - 1];

            var migrator = context.Database.GetService<IMigrator>();
            await migrator.MigrateAsync(previousMigration, cancellationToken);

            await context.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO admin."RootState" ("Name","Value","Description","TypeDescription")
                VALUES ('PROBE_COPIED_KEY','deck','Тема пульта','string'),
                       ('PROBE_TECH_KEY','True','Технический ключ','bool'),
                       ('PROBE_EMPTY_KEY','','пусто','string')
                ON CONFLICT ("Name") DO UPDATE
                SET "Value" = EXCLUDED."Value",
                    "Description" = EXCLUDED."Description",
                    "TypeDescription" = EXCLUDED."TypeDescription";
                """,
                cancellationToken
            );

            // Только эта миграция: следующая (DropAdminRootState) переносит
            // канонические ключи и удаляет RootState.
            await migrator.MigrateAsync(migrations[targetIndex], cancellationToken);

            Assert.False(
                await context.ConstantOverrides.AsNoTracking().AnyAsync(cancellationToken),
                "AddConstantOverrides не должна копировать строки RootState"
            );

            var probeCount = await context
                .Database.SqlQueryRaw<int>(
                    """
                    SELECT COUNT(*)::int AS "Value" FROM admin."RootState"
                    WHERE "Name" IN ('PROBE_COPIED_KEY','PROBE_TECH_KEY','PROBE_EMPTY_KEY')
                    """
                )
                .SingleAsync(cancellationToken);
            Assert.Equal(3, probeCount);

            await migrator.MigrateAsync(previousMigration, cancellationToken);

            var failure = await Assert.ThrowsAsync<PostgresException>(() =>
                context.ConstantOverrides.AsNoTracking().CountAsync(cancellationToken)
            );
            Assert.Equal(PostgresErrorCodes.UndefinedTable, failure.SqlState);
            Assert.Equal(
                3,
                await context
                    .Database.SqlQueryRaw<int>(
                        """
                        SELECT COUNT(*)::int AS "Value" FROM admin."RootState"
                        WHERE "Name" IN ('PROBE_COPIED_KEY','PROBE_TECH_KEY','PROBE_EMPTY_KEY')
                        """
                    )
                    .SingleAsync(cancellationToken)
            );
        }
        finally
        {
            NpgsqlConnection.ClearAllPools();
            await MarsPostgres.DropDatabaseAsync(databaseName, CancellationToken.None);
        }
    }
}
