using MARS.Admin.Infrastructure.Postgres.Data;
using MARS.TestKit.Postgres;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Npgsql;

namespace MARS.Admin.Tests.Migrations;

/// <summary>
/// Миграция ConstantOverrides на живой PostgreSQL: значения RootState
/// копируются, пустые пропускаются, повторный запуск SQL ничего не перетирает,
/// откат удаляет только новую таблицу.
/// </summary>
public sealed class AddConstantOverridesMigrationTests
{
    private const string MigrationFragment = "AddConstantOverrides";

    [Fact]
    public async Task CopiesRootStateAndStaysReversible()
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
                VALUES ('COPIED_KEY','copied','описание','string'),
                       ('EMPTY_KEY','','пусто','string');
                """,
                cancellationToken
            );

            // Только эта миграция: следующая (DropAdminRootState) удаляет
            // RootState, а тест проверяет копирование и откат именно здесь.
            await migrator.MigrateAsync(migrations[targetIndex], cancellationToken);

            var copied = await context
                .ConstantOverrides.AsNoTracking()
                .SingleOrDefaultAsync(entry => entry.Key == "COPIED_KEY", cancellationToken);
            Assert.NotNull(copied);
            Assert.Equal("copied", copied.Value);
            Assert.Equal("описание", copied.Description);
            Assert.False(
                await context
                    .ConstantOverrides.AsNoTracking()
                    .AnyAsync(entry => entry.Key == "EMPTY_KEY", cancellationToken)
            );

            // Повторный запуск той же вставки (например, ручной re-run на стенде)
            // не должен перетереть действующее переопределение.
            await context.Database.ExecuteSqlRawAsync(
                """
                UPDATE admin."RootState" SET "Value"='changed' WHERE "Name"='COPIED_KEY';
                """,
                cancellationToken
            );
            await context.Database.ExecuteSqlRawAsync(MigrationSql(context), cancellationToken);

            Assert.Equal(
                "copied",
                (
                    await context
                        .ConstantOverrides.AsNoTracking()
                        .SingleAsync(entry => entry.Key == "COPIED_KEY", cancellationToken)
                ).Value
            );

            await migrator.MigrateAsync(previousMigration, cancellationToken);

            // RootState не удаляется этой миграцией: таблица остаётся до
            // DropAdminRootState.
            var legacyNames = await context
                .Database.SqlQueryRaw<string>(
                    """SELECT "Name" AS "Value" FROM admin."RootState" WHERE "Name"='COPIED_KEY'"""
                )
                .ToListAsync(cancellationToken);
            Assert.Single(legacyNames);
            var failure = await Assert.ThrowsAsync<PostgresException>(() =>
                context.ConstantOverrides.AsNoTracking().CountAsync(cancellationToken)
            );
            Assert.Equal(PostgresErrorCodes.UndefinedTable, failure.SqlState);
        }
        finally
        {
            NpgsqlConnection.ClearAllPools();
            await MarsPostgres.DropDatabaseAsync(databaseName, CancellationToken.None);
        }
    }

    private static string MigrationSql(AdminDbContext context)
    {
        var migrationType = context
            .GetService<IMigrationsAssembly>()
            .Migrations.Values.Single(type =>
                type.Name.Contains(MigrationFragment, StringComparison.Ordinal)
            );
        var migration = (Migration)Activator.CreateInstance(migrationType)!;

        return migration.UpOperations.OfType<SqlOperation>().Single().Sql;
    }
}
