using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.Admin.Infrastructure.Postgres.Data.Migrations;

/// <inheritdoc />
public partial class _20261223120547_DropAdminRootState : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Действующие значения RootState переезжают под канонические ключи
        // .constants: PascalCase-имя RootState -> UPPER_SNAKE-ключ. Пустые
        // значения пропускаются: это «не задано», а не переопределение.
        migrationBuilder.Sql(
            """
            INSERT INTO admin."ConstantOverrides" ("Key","Value","Description","UpdatedAt")
            SELECT mapping."Key", state."Value", state."Description", now()
            FROM admin."RootState" AS state
            JOIN (
                VALUES
                    ('SoundRequestLayout', 'SOUND_REQUEST_LAYOUT'),
                    ('SoundRequestOverlayVariant', 'SOUND_REQUEST_OVERLAY_VARIANT'),
                    ('PuntoSwitcherFilterEnabled', 'PUNTO_SWITCHER_FILTER_ENABLED'),
                    ('WaifuRollCooldownMinutes', 'WAIFU_ROLL_COOLDOWN_MINUTES'),
                    ('TekkenStreamsDiscordChannelId', 'TEKKEN_STREAMS_DISCORD_CHANNEL_ID')
            ) AS mapping("Name","Key") ON mapping."Name" = state."Name"
            WHERE state."Value" IS NOT NULL AND state."Value" <> ''
            ON CONFLICT ("Key") DO NOTHING;
            """
        );

        // Копия из предыдущей миграции под старыми именами больше не нужна:
        // пять ключей продублированы каноническими, у остальных нет читателя
        // (RandomMemeOnlineIsStop, TtsFilterEnabled, TwitchFumoFridayNightVideoPath,
        // RandomRewardCooldownSeconds), а WTelegram*/GooglePhotos* — техническое
        // состояние и токены, которым место не в переопределениях констант.
        migrationBuilder.Sql(
            """
            DELETE FROM admin."ConstantOverrides"
            WHERE "Key" IN (
                'SoundRequestLayout',
                'SoundRequestOverlayVariant',
                'PuntoSwitcherFilterEnabled',
                'WaifuRollCooldownMinutes',
                'TekkenStreamsDiscordChannelId',
                'RandomMemeOnlineIsStop',
                'TtsFilterEnabled',
                'TwitchFumoFridayNightVideoPath',
                'RandomRewardCooldownSeconds',
                'WTelegramMtProxyUrl',
                'WTelegramProxyUrl',
                'GooglePhotosAccessToken',
                'GooglePhotosRefreshToken',
                'GooglePhotosAccessTokenExpiresAtUtc',
                'GooglePhotosOAuthState',
                'GooglePhotosIsAuthorized'
            );
            """
        );

        migrationBuilder.DropTable(name: "RootState", schema: "admin");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "RootState",
            schema: "admin",
            columns: table => new
            {
                Name = table.Column<string>(
                    type: "character varying(500)",
                    maxLength: 500,
                    nullable: false
                ),
                Description = table.Column<string>(type: "text", nullable: false),
                TypeDescription = table.Column<string>(type: "text", nullable: false),
                Value = table.Column<string>(type: "text", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RootState", x => x.Name);
            }
        );

        // Возвращаем действующие переопределения в старую таблицу под её
        // историческими именами. Технические ключи, удалённые в Up, не
        // восстанавливаются: их значения не переопределения констант.
        migrationBuilder.Sql(
            """
            INSERT INTO admin."RootState" ("Name","Value","Description","TypeDescription")
            SELECT
                CASE "Key"
                    WHEN 'SOUND_REQUEST_LAYOUT' THEN 'SoundRequestLayout'
                    WHEN 'SOUND_REQUEST_OVERLAY_VARIANT' THEN 'SoundRequestOverlayVariant'
                    WHEN 'PUNTO_SWITCHER_FILTER_ENABLED' THEN 'PuntoSwitcherFilterEnabled'
                    WHEN 'WAIFU_ROLL_COOLDOWN_MINUTES' THEN 'WaifuRollCooldownMinutes'
                    WHEN 'TEKKEN_STREAMS_DISCORD_CHANNEL_ID' THEN 'TekkenStreamsDiscordChannelId'
                    ELSE "Key"
                END,
                COALESCE("Value", ''),
                COALESCE("Description", ''),
                ''
            FROM admin."ConstantOverrides"
            ON CONFLICT ("Name") DO NOTHING;
            """
        );
    }
}
