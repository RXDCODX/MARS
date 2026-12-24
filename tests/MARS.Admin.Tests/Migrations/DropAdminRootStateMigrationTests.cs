using System.Data;
using MARS.Admin.Infrastructure.Postgres.Data;
using MARS.TestKit.Postgres;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace MARS.Admin.Tests.Migrations;

/// <summary>
/// DropAdminRootState на живой PostgreSQL: известные legacy-ключи переезжают
/// под канонические имена (с проверкой длины), технические строки и старые
/// копии удаляются, таблица исчезает, а откат возвращает её с действующими
/// значениями под историческими именами.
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
            await migrator.MigrateAsync(migrations[copyIndex], cancellationToken);

            await context.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO admin."RootState" ("Name","Value","Description","TypeDescription")
                VALUES ('SoundRequestLayout','deck','Тема пульта','string'),
                       ('SoundRequestOverlayVariant','','Пустое значение','string'),
                       ('PuntoSwitcherFilterEnabled','false','Флаг фильтра','bool'),
                       ('WaifuRollCooldownMinutes','7','Кулдаун','long'),
                       ('TekkenStreamsDiscordChannelId',repeat('9', 4001),'Слишком длинное','string'),
                       ('DiscordTtsRelayTargetUserId','111','TTS пользователь','long'),
                       ('DiscordTtsRelayTargetVoiceChannelId','222','TTS канал','long'),
                       ('RandomMemeOnlineIsStop','true','Пауза мема','bool'),
                       ('TtsFilterEnabled','True','Без читателя','bool'),
                       ('SevenTvProxyUrl','http://user:pass@host:port','Секрет прокси','string')
                ON CONFLICT ("Name") DO UPDATE
                SET "Value" = EXCLUDED."Value",
                    "Description" = EXCLUDED."Description",
                    "TypeDescription" = EXCLUDED."TypeDescription";

                INSERT INTO admin."ConstantOverrides" ("Key","Value","Description","UpdatedAt")
                VALUES ('SOUND_REQUEST_OVERLAY_VARIANT','compact','Существующее',now()),
                       ('PUNTO_SWITCHER_FILTER_ENABLED','true','Существующее',now()),
                       ('SoundRequestLayout','stale','Старая копия',now()),
                       ('TtsFilterEnabled','stale','Старая копия',now());
                """,
                cancellationToken
            );

            await migrator.MigrateAsync(null, cancellationToken);

            var overrides = await context
                .ConstantOverrides.AsNoTracking()
                .ToDictionaryAsync(entry => entry.Key, entry => entry.Value, cancellationToken);
            Assert.Equal("deck", overrides["SOUND_REQUEST_LAYOUT"]);
            Assert.Equal("compact", overrides["SOUND_REQUEST_OVERLAY_VARIANT"]);
            Assert.Equal("true", overrides["PUNTO_SWITCHER_FILTER_ENABLED"]);
            Assert.Equal("7", overrides["WAIFU_ROLL_COOLDOWN_MINUTES"]);
            Assert.Equal("111", overrides["DISCORD_TTS_RELAY_TARGET_USER_ID"]);
            Assert.Equal("222", overrides["DISCORD_TTS_RELAY_TARGET_VOICE_CHANNEL_ID"]);
            Assert.Equal("true", overrides["RANDOM_MEME_ONLINE_IS_STOP"]);
            Assert.Equal(
                [
                    "DISCORD_TTS_RELAY_TARGET_USER_ID",
                    "DISCORD_TTS_RELAY_TARGET_VOICE_CHANNEL_ID",
                    "PUNTO_SWITCHER_FILTER_ENABLED",
                    "RANDOM_MEME_ONLINE_IS_STOP",
                    "SOUND_REQUEST_LAYOUT",
                    "SOUND_REQUEST_OVERLAY_VARIANT",
                    "WAIFU_ROLL_COOLDOWN_MINUTES",
                ],
                overrides.Keys.Order(StringComparer.Ordinal)
            );
            Assert.DoesNotContain("TEKKEN_STREAMS_DISCORD_CHANNEL_ID", overrides.Keys);
            Assert.DoesNotContain("SoundRequestLayout", overrides.Keys);
            Assert.DoesNotContain("TtsFilterEnabled", overrides.Keys);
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
            Assert.Equal(
                "111",
                await ScalarAsync(
                    context,
                    """
                    SELECT "Value" FROM admin."RootState"
                    WHERE "Name"='DiscordTtsRelayTargetUserId'
                    """,
                    cancellationToken
                )
            );
            Assert.Equal(
                "222",
                await ScalarAsync(
                    context,
                    """
                    SELECT "Value" FROM admin."RootState"
                    WHERE "Name"='DiscordTtsRelayTargetVoiceChannelId'
                    """,
                    cancellationToken
                )
            );
            Assert.Equal(
                "true",
                await ScalarAsync(
                    context,
                    """
                    SELECT "Value" FROM admin."RootState"
                    WHERE "Name"='RandomMemeOnlineIsStop'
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
