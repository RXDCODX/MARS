using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.YouTube.Infrastructure.Postgres.Data.Migrations;

/// <inheritdoc />
public partial class _20261224054319_AddCookieProbeTargets : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "cookie_probe_targets",
            schema: "youtube",
            columns: table => new
            {
                provider = table.Column<string>(
                    type: "character varying(32)",
                    maxLength: 32,
                    nullable: false
                ),
                target = table.Column<string>(
                    type: "character varying(1024)",
                    maxLength: 1024,
                    nullable: false
                ),
                failure_count = table.Column<int>(type: "integer", nullable: false),
                first_failed_at_utc = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
                last_failed_at_utc = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
                last_checked_at_utc = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: true
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_cookie_probe_targets", x => new { x.provider, x.target });
            }
        );

        migrationBuilder.CreateIndex(
            name: "ix_cookie_probe_targets_provider_last_checked_at_utc",
            schema: "youtube",
            table: "cookie_probe_targets",
            columns: new[] { "provider", "last_checked_at_utc" }
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "cookie_probe_targets", schema: "youtube");
    }
}
