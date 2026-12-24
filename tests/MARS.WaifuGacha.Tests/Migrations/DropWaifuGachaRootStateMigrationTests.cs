using System.Data;
using MARS.TestKit.Postgres;
using MARS.WaifuGacha.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace MARS.WaifuGacha.Tests.Migrations;

/// <summary>
/// DropWaifuGachaRootState на живой PostgreSQL: кулдауны переезжают в очередь
/// переноса в Admin (пустые значения пропускаются), таблица удаляется, а откат
/// возвращает её с перенесёнными значениями.
/// </summary>
public sealed class DropWaifuGachaRootStateMigrationTests
{
    [Fact]
    public async Task MovesCooldownsToBackfillAndRestoresTableReversibly()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var databaseName = "mars_test_migration_" + Guid.NewGuid().ToString("N");
        var connectionString = await MarsPostgres.CreateDatabaseAsync(
            databaseName,
            cancellationToken
        );

        try
        {
            await using var context = CreateContext(connectionString);
            var migrations = context.Database.GetMigrations().ToList();
            var targetIndex = migrations.FindIndex(name =>
                name.Contains("DropWaifuGachaRootState", StringComparison.Ordinal)
            );
            Assert.True(targetIndex > 0, "Миграция DropWaifuGachaRootState не найдена.");
            var previousMigration = migrations[targetIndex - 1];
            var migrator = context.Database.GetService<IMigrator>();

            await migrator.MigrateAsync(previousMigration, cancellationToken);
            await context.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO waifu."WaifuGachaRootState" ("Name","Value","Description","TypeDescription")
                VALUES ('WaifuRollCooldownMinutes','5','','long'),
                       ('FumoRollCooldownMinutes','','Пусто','long'),
                       ('MikuRollCooldownMinutes','10','','long'),
                       ('FrogRollCooldownMinutes','15','','long'),
                       ('UnusedKey','ignored','','string')
                ON CONFLICT ("Name") DO UPDATE
                SET "Value" = EXCLUDED."Value",
                    "Description" = EXCLUDED."Description",
                    "TypeDescription" = EXCLUDED."TypeDescription";
                """,
                cancellationToken
            );

            await migrator.MigrateAsync(null, cancellationToken);

            Assert.False(
                await TableExistsAsync(context, "waifu.\"WaifuGachaRootState\"", cancellationToken),
                "таблица WaifuGachaRootState не удалена"
            );

            var backfill = await context
                .ConstantOverrideBackfill.AsNoTracking()
                .ToDictionaryAsync(row => row.Key, row => row.Value, cancellationToken);
            Assert.Equal(
                [
                    "FROG_ROLL_COOLDOWN_MINUTES",
                    "MIKU_ROLL_COOLDOWN_MINUTES",
                    "WAIFU_ROLL_COOLDOWN_MINUTES",
                ],
                backfill.Keys.Order(StringComparer.Ordinal)
            );
            Assert.Equal("5", backfill["WAIFU_ROLL_COOLDOWN_MINUTES"]);
            Assert.Equal("10", backfill["MIKU_ROLL_COOLDOWN_MINUTES"]);
            Assert.Equal("15", backfill["FROG_ROLL_COOLDOWN_MINUTES"]);

            await migrator.MigrateAsync(previousMigration, cancellationToken);

            Assert.True(
                await TableExistsAsync(context, "waifu.\"WaifuGachaRootState\"", cancellationToken),
                "откат не вернул таблицу WaifuGachaRootState"
            );
            Assert.False(
                await TableExistsAsync(
                    context,
                    "waifu.\"ConstantOverrideBackfill\"",
                    cancellationToken
                )
            );
            Assert.Equal(
                "5",
                await ScalarAsync(
                    context,
                    """
                    SELECT "Value" FROM waifu."WaifuGachaRootState"
                    WHERE "Name" = 'WaifuRollCooldownMinutes'
                    """,
                    cancellationToken
                )
            );
            Assert.Null(
                await ScalarAsync(
                    context,
                    """
                    SELECT "Value" FROM waifu."WaifuGachaRootState"
                    WHERE "Name" = 'FumoRollCooldownMinutes'
                    """,
                    cancellationToken
                )
            );
            Assert.Equal(
                "15",
                await ScalarAsync(
                    context,
                    """
                    SELECT "Value" FROM waifu."WaifuGachaRootState"
                    WHERE "Name" = 'FrogRollCooldownMinutes'
                    """,
                    cancellationToken
                )
            );
        }
        finally
        {
            NpgsqlConnection.ClearAllPools();
            await MarsPostgres.DropDatabaseAsync(databaseName, CancellationToken.None);
        }
    }

    private static WaifuDbContext CreateContext(string connectionString) =>
        new(
            new DbContextOptionsBuilder<WaifuDbContext>()
                .UseNpgsql(
                    connectionString,
                    npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "waifu")
                )
                .Options
        );

    private static async Task<bool> TableExistsAsync(
        WaifuDbContext context,
        string qualifiedTable,
        CancellationToken cancellationToken
    )
    {
        await using var command = await CreateCommandAsync(
            context,
            $"SELECT to_regclass('{qualifiedTable}') IS NOT NULL",
            cancellationToken
        );

        return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    private static async Task<object?> ScalarAsync(
        WaifuDbContext context,
        string sql,
        CancellationToken cancellationToken
    )
    {
        await using var command = await CreateCommandAsync(context, sql, cancellationToken);

        return await command.ExecuteScalarAsync(cancellationToken);
    }

    private static async Task<System.Data.Common.DbCommand> CreateCommandAsync(
        WaifuDbContext context,
        string sql,
        CancellationToken cancellationToken
    )
    {
        var connection = context.Database.GetDbConnection();

        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        var command = connection.CreateCommand();
        command.CommandText = sql;

        return command;
    }
}
