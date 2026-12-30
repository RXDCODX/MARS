using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.Modules.Alerts.Infrastructure.Postgres.Data.Migrations;

/// <inheritdoc />
public partial class _20261230084814_AddVoiceActivation : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "VoiceActivationSettings",
            schema: "alerts",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                IsPaused = table.Column<bool>(
                    type: "boolean",
                    nullable: false,
                    defaultValue: false
                ),
                GlobalCooldownSeconds = table.Column<int>(
                    type: "integer",
                    nullable: false,
                    defaultValue: 5
                ),
                PerAlertCooldownSeconds = table.Column<int>(
                    type: "integer",
                    nullable: false,
                    defaultValue: 30
                ),
                TranscriptWindowWords = table.Column<int>(
                    type: "integer",
                    nullable: false,
                    defaultValue: 20
                ),
                UpdatedAtUtc = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: false,
                    defaultValueSql: "now()"
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VoiceActivationSettings", x => x.Id);
            }
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "VoiceActivationSettings", schema: "alerts");
    }
}
