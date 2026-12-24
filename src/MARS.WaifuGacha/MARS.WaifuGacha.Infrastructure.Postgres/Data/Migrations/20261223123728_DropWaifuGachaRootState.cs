using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.WaifuGacha.Infrastructure.Postgres.Data.Migrations;

/// <inheritdoc />
public partial class _20261223123728_DropWaifuGachaRootState : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Значения из WaifuGachaRootState ждут отправки в переопределения
        // Admin: фоновая служба хоста перенесёт их и удалит строки после успеха.
        migrationBuilder.CreateTable(
            name: "ConstantOverrideBackfill",
            schema: "waifu",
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
            INSERT INTO waifu."ConstantOverrideBackfill" ("Key","Value")
            SELECT CASE "Name"
                    WHEN 'WaifuRollCooldownMinutes' THEN 'WAIFU_ROLL_COOLDOWN_MINUTES'
                    WHEN 'FumoRollCooldownMinutes' THEN 'FUMO_ROLL_COOLDOWN_MINUTES'
                    WHEN 'MikuRollCooldownMinutes' THEN 'MIKU_ROLL_COOLDOWN_MINUTES'
                    WHEN 'FrogRollCooldownMinutes' THEN 'FROG_ROLL_COOLDOWN_MINUTES'
                END,
                "Value"
            FROM waifu."WaifuGachaRootState"
            WHERE "Value" IS NOT NULL
              AND "Value" <> ''
              AND "Name" IN (
                  'WaifuRollCooldownMinutes',
                  'FumoRollCooldownMinutes',
                  'MikuRollCooldownMinutes',
                  'FrogRollCooldownMinutes'
              )
            ON CONFLICT ("Key") DO NOTHING;
            """
        );

        migrationBuilder.DropTable(name: "WaifuGachaRootState", schema: "waifu");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "WaifuGachaRootState",
            schema: "waifu",
            columns: table => new
            {
                Name = table.Column<string>(type: "text", nullable: false),
                Description = table.Column<string>(type: "text", nullable: false),
                TypeDescription = table.Column<string>(type: "text", nullable: false),
                Value = table.Column<string>(type: "text", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WaifuGachaRootState", x => x.Name);
            }
        );

        // Best effort: возвращаем только перенесённые пары под историческими
        // именами; описание и тип, как и пропущенные ключи, не восстановить.
        migrationBuilder.Sql(
            """
            INSERT INTO waifu."WaifuGachaRootState" ("Name","Value","Description","TypeDescription")
            SELECT CASE "Key"
                    WHEN 'WAIFU_ROLL_COOLDOWN_MINUTES' THEN 'WaifuRollCooldownMinutes'
                    WHEN 'FUMO_ROLL_COOLDOWN_MINUTES' THEN 'FumoRollCooldownMinutes'
                    WHEN 'MIKU_ROLL_COOLDOWN_MINUTES' THEN 'MikuRollCooldownMinutes'
                    WHEN 'FROG_ROLL_COOLDOWN_MINUTES' THEN 'FrogRollCooldownMinutes'
                END,
                "Value", '', ''
            FROM waifu."ConstantOverrideBackfill"
            WHERE "Key" IN (
                'WAIFU_ROLL_COOLDOWN_MINUTES',
                'FUMO_ROLL_COOLDOWN_MINUTES',
                'MIKU_ROLL_COOLDOWN_MINUTES',
                'FROG_ROLL_COOLDOWN_MINUTES'
            )
            ON CONFLICT ("Name") DO NOTHING;
            """
        );

        migrationBuilder.DropTable(name: "ConstantOverrideBackfill", schema: "waifu");
    }
}
