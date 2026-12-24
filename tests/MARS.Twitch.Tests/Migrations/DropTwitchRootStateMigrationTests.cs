using System.Data;
using MARS.TestKit.Postgres;
using MARS.Twitch.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace MARS.Twitch.Tests.Migrations;

/// <summary>
/// DropTwitchRootState на живой PostgreSQL: активные ключи переезжают в
/// очередь переноса в Admin, ключи без читателя не копируются, таблица
/// удаляется, а откат возвращает её с перенесёнными значениями.
/// </summary>
public sealed class DropTwitchRootStateMigrationTests
{
    [Fact]
    public async Task MovesActiveKeysToBackfillAndRestoresTableReversibly()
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
                name.Contains("DropTwitchRootState", StringComparison.Ordinal)
            );
            Assert.True(targetIndex > 0, "Миграция DropTwitchRootState не найдена.");
            var previousMigration = migrations[targetIndex - 1];
            var migrator = context.Database.GetService<IMigrator>();

            await migrator.MigrateAsync(previousMigration, cancellationToken);
            await context.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO twitch."TwitchRootState" ("Name","Value","Description","TypeDescription")
                VALUES ('PuntoSwitcherFilterEnabled','false','','bool'),
                       ('TekkenStreamsDiscordChannelId','12345','','string'),
                       ('TtsFilterEnabled','True','','bool'),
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
                await TableExistsAsync(context, "twitch.\"TwitchRootState\"", cancellationToken),
                "таблица TwitchRootState не удалена"
            );

            var backfill = await context
                .ConstantOverrideBackfill.AsNoTracking()
                .ToDictionaryAsync(row => row.Key, row => row.Value, cancellationToken);
            Assert.Equal(
                ["PUNTO_SWITCHER_FILTER_ENABLED", "TEKKEN_STREAMS_DISCORD_CHANNEL_ID"],
                backfill.Keys.Order(StringComparer.Ordinal)
            );
            Assert.Equal("false", backfill["PUNTO_SWITCHER_FILTER_ENABLED"]);
            Assert.Equal("12345", backfill["TEKKEN_STREAMS_DISCORD_CHANNEL_ID"]);

            await migrator.MigrateAsync(previousMigration, cancellationToken);

            Assert.True(
                await TableExistsAsync(context, "twitch.\"TwitchRootState\"", cancellationToken),
                "откат не вернул таблицу TwitchRootState"
            );
            Assert.False(
                await TableExistsAsync(
                    context,
                    "twitch.\"ConstantOverrideBackfill\"",
                    cancellationToken
                )
            );
            Assert.Equal(
                "false",
                await ScalarAsync(
                    context,
                    """
                    SELECT "Value" FROM twitch."TwitchRootState"
                    WHERE "Name" = 'PuntoSwitcherFilterEnabled'
                    """,
                    cancellationToken
                )
            );
            Assert.Equal(
                "12345",
                await ScalarAsync(
                    context,
                    """
                    SELECT "Value" FROM twitch."TwitchRootState"
                    WHERE "Name" = 'TekkenStreamsDiscordChannelId'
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

    private static TwitchDbContext CreateContext(string connectionString) =>
        new(
            new DbContextOptionsBuilder<TwitchDbContext>()
                .UseNpgsql(
                    connectionString,
                    npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "twitch")
                )
                .Options
        );

    private static async Task<bool> TableExistsAsync(
        TwitchDbContext context,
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
        TwitchDbContext context,
        string sql,
        CancellationToken cancellationToken
    )
    {
        await using var command = await CreateCommandAsync(context, sql, cancellationToken);

        return await command.ExecuteScalarAsync(cancellationToken);
    }

    private static async Task<System.Data.Common.DbCommand> CreateCommandAsync(
        TwitchDbContext context,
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
