using MARS.Telegram.Infrastructure.Postgres.Data;
using MARS.TestKit.Postgres;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace MARS.Telegram.Tests.Migrations;

/// <summary>
/// ReplaceTelegramRootState на живой PostgreSQL: Google/Bot переносятся в
/// отдельные таблицы, паузы лент — в очередь переноса в Admin, WTelegram-прокси
/// не копируется (его заменяет TelegramConfiguration), legacy-таблица и
/// мёртвая таблица прокси не создаются; откат возвращает legacy-таблицу.
/// </summary>
public sealed class ReplaceTelegramRootStateMigrationTests
{
    [Fact]
    public async Task CopiesLegacyKeysIntoDedicatedTables()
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
                name.Contains("ReplaceTelegramRootState", StringComparison.Ordinal)
            );
            Assert.True(targetIndex > 0, "миграция ReplaceTelegramRootState не найдена");
            var previousMigration = migrations[targetIndex - 1];
            var migrator = context.Database.GetService<IMigrator>();

            await migrator.MigrateAsync(previousMigration, cancellationToken);
            await context.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO chat."TelegramRootState" ("Name","Value","Description","TypeDescription")
                VALUES
                    ('GooglePhotosAccessToken','access-1','','string'),
                    ('GooglePhotosRefreshToken','refresh-1','','string'),
                    ('GooglePhotosAccessTokenExpiresAtUtc','2026-12-23T12:00:00.0000000+04:00','','string'),
                    ('GooglePhotosOAuthState','oauth-1','','string'),
                    ('GooglePhotosIsAuthorized','true','','string'),
                    ('WTelegramBotUpdatesState','{{"1":{{"pts":7}}}}','','string'),
                    ('WTelegramProxyUrl','http://proxy:8080','','string'),
                    ('WTelegramMtProxyUrl','mt://proxy:443','','string'),
                    ('RandomMemOnlineIsStop','true','','bool'),
                    ('PyroAlertsChatIsStopped','true','','bool')
                ON CONFLICT ("Name") DO UPDATE SET "Value" = EXCLUDED."Value";
                """,
                cancellationToken
            );

            await migrator.MigrateAsync(null, cancellationToken);

            Assert.False(
                await TableExistsAsync(context, "chat.\"TelegramRootState\"", cancellationToken),
                "legacy-таблица не удалена"
            );
            Assert.False(
                await TableExistsAsync(context, "chat.\"TelegramProxyState\"", cancellationToken),
                "таблица TelegramProxyState не должна создаваться"
            );

            var google = await context
                .GooglePhotosAuthState.AsNoTracking()
                .SingleAsync(cancellationToken);
            Assert.Equal("access-1", google.AccessToken);
            Assert.Equal("refresh-1", google.RefreshToken);
            Assert.Equal("2026-12-23T12:00:00.0000000+04:00", google.AccessTokenExpiresAtUtc);
            Assert.Equal("oauth-1", google.OAuthState);
            Assert.True(google.IsAuthorized);

            var bot = await context.TelegramBotState.AsNoTracking().SingleAsync(cancellationToken);
            Assert.Equal("{\"1\":{\"pts\":7}}", bot.BotUpdatesState);

            var backfill = await context
                .ConstantOverrideBackfill.AsNoTracking()
                .ToDictionaryAsync(row => row.Key, row => row.Value, cancellationToken);
            Assert.Equal(
                ["PYRO_ALERTS_CHAT_IS_STOPPED", "RANDOM_MEME_ONLINE_IS_STOP"],
                backfill.Keys.Order(StringComparer.Ordinal)
            );
            Assert.Equal("true", backfill["RANDOM_MEME_ONLINE_IS_STOP"]);
            Assert.Equal("true", backfill["PYRO_ALERTS_CHAT_IS_STOPPED"]);
            Assert.DoesNotContain("WTelegramProxyUrl", backfill.Keys);
            Assert.DoesNotContain("WTelegramMtProxyUrl", backfill.Keys);

            await migrator.MigrateAsync(previousMigration, cancellationToken);

            Assert.True(
                await TableExistsAsync(context, "chat.\"TelegramRootState\"", cancellationToken),
                "откат не вернул legacy-таблицу"
            );
            Assert.False(
                await TableExistsAsync(context, "chat.\"TelegramProxyState\"", cancellationToken),
                "откат не должен возвращать мёртвую таблицу прокси"
            );
            Assert.False(
                await TableExistsAsync(
                    context,
                    "chat.\"ConstantOverrideBackfill\"",
                    cancellationToken
                )
            );
            Assert.Equal(
                "access-1",
                await ScalarAsync(
                    context,
                    """
                    SELECT "Value" FROM chat."TelegramRootState"
                    WHERE "Name" = 'GooglePhotosAccessToken'
                    """,
                    cancellationToken
                ) as string
            );
            Assert.Equal(
                "true",
                await ScalarAsync(
                    context,
                    """
                    SELECT "Value" FROM chat."TelegramRootState"
                    WHERE "Name" = 'RandomMemOnlineIsStop'
                    """,
                    cancellationToken
                ) as string
            );
            Assert.Equal(
                "true",
                await ScalarAsync(
                    context,
                    """
                    SELECT "Value" FROM chat."TelegramRootState"
                    WHERE "Name" = 'PyroAlertsChatIsStopped'
                    """,
                    cancellationToken
                ) as string
            );
            Assert.Null(
                await ScalarAsync(
                    context,
                    """
                    SELECT "Value" FROM chat."TelegramRootState"
                    WHERE "Name" = 'WTelegramProxyUrl'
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

    private static ChatDbContext CreateContext(string connectionString) =>
        new(
            new DbContextOptionsBuilder<ChatDbContext>()
                .UseNpgsql(
                    connectionString,
                    npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "chat")
                )
                .Options
        );

    private static async Task<bool> TableExistsAsync(
        ChatDbContext context,
        string qualifiedTable,
        CancellationToken cancellationToken
    ) =>
        (bool)
            (
                await ScalarAsync(
                    context,
                    $"SELECT to_regclass('{qualifiedTable}') IS NOT NULL",
                    cancellationToken
                )
            )!;

    private static async Task<object?> ScalarAsync(
        ChatDbContext context,
        string sql,
        CancellationToken cancellationToken
    )
    {
        var connection = context.Database.GetDbConnection();

        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = sql;

        return await command.ExecuteScalarAsync(cancellationToken);
    }
}
