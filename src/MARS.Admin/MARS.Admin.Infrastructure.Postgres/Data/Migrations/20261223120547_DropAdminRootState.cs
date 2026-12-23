using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.Admin.Infrastructure.Postgres.Data.Migrations;

/// <inheritdoc />
public partial class _20261223120547_DropAdminRootState : Migration
{
    // Единственный список действующих legacy-ключей Admin: из него строятся и
    // вставка под каноническими именами, и allowlist очистки, и обратный маппинг.
    // Остальные строки RootState — техническое состояние и секреты, которым не
    // место в переопределениях констант.
    private static readonly (string Name, string Key)[] ActiveMappings =
    [
        ("SoundRequestLayout", "SOUND_REQUEST_LAYOUT"),
        ("SoundRequestOverlayVariant", "SOUND_REQUEST_OVERLAY_VARIANT"),
        ("PuntoSwitcherFilterEnabled", "PUNTO_SWITCHER_FILTER_ENABLED"),
        ("WaifuRollCooldownMinutes", "WAIFU_ROLL_COOLDOWN_MINUTES"),
        ("TekkenStreamsDiscordChannelId", "TEKKEN_STREAMS_DISCORD_CHANNEL_ID"),
        ("DiscordTtsRelayTargetUserId", "DISCORD_TTS_RELAY_TARGET_USER_ID"),
        ("DiscordTtsRelayTargetVoiceChannelId", "DISCORD_TTS_RELAY_TARGET_VOICE_CHANNEL_ID"),
        ("RandomMemeOnlineIsStop", "RANDOM_MEME_ONLINE_IS_STOP"),
    ];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        var mappingValues = string.Join(
            ",\n                    ",
            ActiveMappings.Select(mapping => $"('{mapping.Name}', '{mapping.Key}')")
        );
        var canonicalKeys = string.Join(
            ",\n                    ",
            ActiveMappings.Select(mapping => $"'{mapping.Key}'")
        );

        // Действующие значения RootState переезжают под канонические ключи
        // .constants: PascalCase-имя RootState -> UPPER_SNAKE-ключ. Пустые,
        // слишком длинные и неизвестные ключи пропускаются.
        migrationBuilder.Sql(
            $"""
            INSERT INTO admin."ConstantOverrides" ("Key","Value","Description","UpdatedAt")
            SELECT mapping."Key", state."Value", state."Description", now()
            FROM admin."RootState" AS state
            JOIN (
                VALUES
                    {mappingValues}
            ) AS mapping("Name","Key") ON mapping."Name" = state."Name"
            WHERE state."Value" IS NOT NULL
              AND state."Value" <> ''
              AND char_length(state."Value") <= 4000
            ON CONFLICT ("Key") DO NOTHING;
            """
        );

        // Копия из прежней миграции под старыми именами больше не нужна:
        // удаляем строки ConstantOverrides, совпавшие с именами RootState, кроме
        // канонического allowlist. Так забытый ключ не остаётся в базе.
        migrationBuilder.Sql(
            $"""
            DELETE FROM admin."ConstantOverrides" AS o
            USING admin."RootState" AS r
            WHERE o."Key" = r."Name"
              AND o."Key" NOT IN (
                  {canonicalKeys}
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

        var reverseCases = string.Join(
            "\n            ",
            ActiveMappings.Select(mapping => $"WHEN '{mapping.Key}' THEN '{mapping.Name}'")
        );

        // Возвращаем действующие переопределения в старую таблицу под её
        // историческими именами. Технические ключи, удалённые в Up, не
        // восстанавливаются: их значения не переопределения констант.
        migrationBuilder.Sql(
            $"""
            INSERT INTO admin."RootState" ("Name","Value","Description","TypeDescription")
            SELECT
                CASE "Key"
                    {reverseCases}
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
