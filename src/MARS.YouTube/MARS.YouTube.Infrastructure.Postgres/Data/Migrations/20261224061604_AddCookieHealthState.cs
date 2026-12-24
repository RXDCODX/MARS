using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.YouTube.Infrastructure.Postgres.Data.Migrations;

/// <inheritdoc />
public partial class _20261224061604_AddCookieHealthState : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "last_checked_message",
            schema: "youtube",
            table: "cookie_probe_targets",
            type: "text",
            nullable: true
        );

        migrationBuilder.AddColumn<string>(
            name: "last_checked_outcome",
            schema: "youtube",
            table: "cookie_probe_targets",
            type: "character varying(32)",
            maxLength: 32,
            nullable: true
        );

        migrationBuilder.CreateTable(
            name: "cookie_probe_state",
            schema: "youtube",
            columns: table => new
            {
                provider = table.Column<string>(
                    type: "character varying(32)",
                    maxLength: 32,
                    nullable: false
                ),
                probed_at_utc = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
                source = table.Column<string>(
                    type: "character varying(32)",
                    maxLength: 32,
                    nullable: false
                ),
                scope = table.Column<string>(
                    type: "character varying(16)",
                    maxLength: 16,
                    nullable: false
                ),
                outcome = table.Column<string>(
                    type: "character varying(32)",
                    maxLength: 32,
                    nullable: false
                ),
                stage = table.Column<string>(
                    type: "character varying(32)",
                    maxLength: 32,
                    nullable: true
                ),
                failed_target = table.Column<string>(
                    type: "character varying(1024)",
                    maxLength: 1024,
                    nullable: true
                ),
                message = table.Column<string>(type: "text", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_cookie_probe_state", x => x.provider);
            }
        );

        migrationBuilder.CreateTable(
            name: "cookie_userscript_state",
            schema: "youtube",
            columns: table => new
            {
                provider = table.Column<string>(
                    type: "character varying(32)",
                    maxLength: 32,
                    nullable: false
                ),
                last_seen_at_utc = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: true
                ),
                last_seen_kind = table.Column<string>(
                    type: "character varying(64)",
                    maxLength: 64,
                    nullable: true
                ),
                loader_version = table.Column<string>(
                    type: "character varying(64)",
                    maxLength: 64,
                    nullable: true
                ),
                script_revision = table.Column<int>(type: "integer", nullable: true),
                last_client_log_at_utc = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: true
                ),
                last_client_log_level = table.Column<string>(
                    type: "character varying(16)",
                    maxLength: 16,
                    nullable: true
                ),
                last_client_log_action = table.Column<string>(
                    type: "character varying(64)",
                    maxLength: 64,
                    nullable: true
                ),
                last_client_log_message = table.Column<string>(type: "text", nullable: true),
                last_sync_at_utc = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: true
                ),
                last_sync_outcome = table.Column<string>(
                    type: "character varying(64)",
                    maxLength: 64,
                    nullable: true
                ),
                last_sync_message = table.Column<string>(type: "text", nullable: true),
                last_sync_cookie_count = table.Column<int>(type: "integer", nullable: true),
                last_sync_domains = table.Column<string>(type: "text", nullable: true),
                last_sync_revision = table.Column<int>(type: "integer", nullable: true),
                last_sync_compared_jar_revision = table.Column<int>(
                    type: "integer",
                    nullable: true
                ),
                last_sync_matches_jar = table.Column<bool>(type: "boolean", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_cookie_userscript_state", x => x.provider);
            }
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "cookie_probe_state", schema: "youtube");

        migrationBuilder.DropTable(name: "cookie_userscript_state", schema: "youtube");

        migrationBuilder.DropColumn(
            name: "last_checked_message",
            schema: "youtube",
            table: "cookie_probe_targets"
        );

        migrationBuilder.DropColumn(
            name: "last_checked_outcome",
            schema: "youtube",
            table: "cookie_probe_targets"
        );
    }
}
