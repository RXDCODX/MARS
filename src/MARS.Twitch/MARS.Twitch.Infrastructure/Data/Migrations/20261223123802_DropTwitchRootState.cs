using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.Twitch.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261223123802_DropTwitchRootState : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Значения из TwitchRootState ждут отправки в переопределения Admin:
        // фоновая служба хоста перенесёт их и удалит строки после успеха.
        migrationBuilder.CreateTable(
            name: "ConstantOverrideBackfill",
            schema: "twitch",
            columns: table => new
            {
                Key = table.Column<string>(type: "text", nullable: false),
                Value = table.Column<string>(type: "text", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ConstantOverrideBackfill", x => x.Key);
            }
        );

        migrationBuilder.Sql(
            """
            INSERT INTO twitch."ConstantOverrideBackfill" ("Key","Value")
            SELECT CASE "Name"
                    WHEN 'PuntoSwitcherFilterEnabled' THEN 'PUNTO_SWITCHER_FILTER_ENABLED'
                    WHEN 'TekkenStreamsDiscordChannelId' THEN 'TEKKEN_STREAMS_DISCORD_CHANNEL_ID'
                END,
                "Value"
            FROM twitch."TwitchRootState"
            WHERE "Value" IS NOT NULL
              AND "Value" <> ''
              AND "Name" IN ('PuntoSwitcherFilterEnabled','TekkenStreamsDiscordChannelId')
            ON CONFLICT ("Key") DO NOTHING;

            -- TtsFilterEnabled и остальные ключи RootState читателей в сервисе
            -- не имеют: это техническое состояние, а не переопределения.
            """
        );

        migrationBuilder.DropTable(name: "TwitchRootState", schema: "twitch");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "TwitchRootState",
            schema: "twitch",
            columns: table => new
            {
                Name = table.Column<string>(type: "text", nullable: false),
                Description = table.Column<string>(type: "text", nullable: false),
                TypeDescription = table.Column<string>(type: "text", nullable: false),
                Value = table.Column<string>(type: "text", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TwitchRootState", x => x.Name);
            }
        );

        // Best effort: возвращаем только перенесённые пары под историческими
        // именами; описание и тип, как и пропущенные ключи, не восстановить.
        migrationBuilder.Sql(
            """
            INSERT INTO twitch."TwitchRootState" ("Name","Value","Description","TypeDescription")
            SELECT CASE "Key"
                    WHEN 'PUNTO_SWITCHER_FILTER_ENABLED' THEN 'PuntoSwitcherFilterEnabled'
                    WHEN 'TEKKEN_STREAMS_DISCORD_CHANNEL_ID' THEN 'TekkenStreamsDiscordChannelId'
                END,
                "Value", '', ''
            FROM twitch."ConstantOverrideBackfill"
            WHERE "Key" IN ('PUNTO_SWITCHER_FILTER_ENABLED','TEKKEN_STREAMS_DISCORD_CHANNEL_ID')
            ON CONFLICT ("Name") DO NOTHING;
            """
        );

        migrationBuilder.DropTable(name: "ConstantOverrideBackfill", schema: "twitch");
    }
}
