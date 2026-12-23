using System.Data;
using MARS.Admin.Infrastructure.Postgres.Data;
using MARS.TestKit.Postgres;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace MARS.Admin.Tests.Migrations;

/// <summary>
/// DropAdminRootState на живой PostgreSQL: значения пяти ключей переезжают под
/// канонические имена, старые/технические строки удаляются, таблица исчезает, а
/// откат возвращает её с действующими значениями.
/// </summary>
public sealed class DropAdminRootStateMigrationTests
{
    private const string MigrationFragment = "DropAdminRootState";

    [Fact]
    public async Task MovesCanonicalValuesAndDropsTableReversibly()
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
            Assert.True(targetIndex > 0, "Миграция DropAdminRootState не найдена.");
            var previousMigration = migrations[targetIndex - 1];
            var copyIndex = migrations.FindIndex(name =>
                name.Contains("AddConstantOverrides", StringComparison.Ordinal)
            );
            Assert.True(copyIndex > 0, "Миграция AddConstantOverrides не найдена.");

            var migrator = context.Database.GetService<IMigrator>();
            // Строки RootState сидятся до копирующей миграции: Up DropAdminRootState
            // должен увидеть состояние стенда, где legacy-ключи уже лежат и в
            // ConstantOverrides.
            await migrator.MigrateAsync(migrations[copyIndex - 1], cancellationToken);

            await context.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO admin."RootState" ("Name","Value","Description","TypeDescription")
                VALUES ('SoundRequestLayout','deck','Тема пульта','string'),
                       ('WaifuRollCooldownMinutes','7','Кулдаун','long'),
                       ('TtsFilterEnabled','True','Без читателя','bool'),
                       ('GooglePhotosAccessToken','token','Техническое состояние','string'),
                       ('SevenTvProxyUrl','http://user:pass@host:port','Секрет прокси','string')
                ON CONFLICT ("Name") DO UPDATE
                SET "Value" = EXCLUDED."Value",
                    "Description" = EXCLUDED."Description",
                    "TypeDescription" = EXCLUDED."TypeDescription";
                """,
                cancellationToken
            );

            await migrator.MigrateAsync(null, cancellationToken);

            var overrides = await context
                .ConstantOverrides.AsNoTracking()
                .ToDictionaryAsync(entry => entry.Key, entry => entry.Value, cancellationToken);
            Assert.Equal("deck", overrides["SOUND_REQUEST_LAYOUT"]);
            Assert.Equal("7", overrides["WAIFU_ROLL_COOLDOWN_MINUTES"]);
            Assert.DoesNotContain("SoundRequestLayout", overrides.Keys);
            Assert.DoesNotContain("TtsFilterEnabled", overrides.Keys);
            Assert.DoesNotContain("GooglePhotosAccessToken", overrides.Keys);
            Assert.DoesNotContain("SevenTvProxyUrl", overrides.Keys);
            Assert.False(await TableExistsAsync(context, "admin.\"RootState\"", cancellationToken));

            await migrator.MigrateAsync(previousMigration, cancellationToken);

            Assert.True(await TableExistsAsync(context, "admin.\"RootState\"", cancellationToken));
            Assert.Equal(
                "deck",
                await ScalarAsync(
                    context,
                    """SELECT "Value" FROM admin."RootState" WHERE "Name"='SoundRequestLayout'""",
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

    private static async Task<bool> TableExistsAsync(
        AdminDbContext context,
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

    private static async Task<string?> ScalarAsync(
        AdminDbContext context,
        string sql,
        CancellationToken cancellationToken
    )
    {
        await using var command = await CreateCommandAsync(context, sql, cancellationToken);

        return await command.ExecuteScalarAsync(cancellationToken) as string;
    }

    private static async Task<System.Data.Common.DbCommand> CreateCommandAsync(
        AdminDbContext context,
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
