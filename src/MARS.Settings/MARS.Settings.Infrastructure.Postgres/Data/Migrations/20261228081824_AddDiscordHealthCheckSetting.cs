using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.Settings.Infrastructure.Postgres.Data.Migrations;

/// <inheritdoc />
public partial class _20261228081824_AddDiscordHealthCheckSetting : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "DiscordHealthCheckSettings",
            schema: "settings",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                HealthCheckChannelId = table.Column<decimal>(type: "numeric(20,0)", nullable: true),
                UpdatedAtUtc = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DiscordHealthCheckSettings", x => x.Id);
            }
        );

        migrationBuilder.InsertData(
            schema: "settings",
            table: "DiscordHealthCheckSettings",
            columns: new[] { "Id", "HealthCheckChannelId", "UpdatedAtUtc" },
            values: new object[] { 1, null, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) }
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "DiscordHealthCheckSettings", schema: "settings");
    }
}
