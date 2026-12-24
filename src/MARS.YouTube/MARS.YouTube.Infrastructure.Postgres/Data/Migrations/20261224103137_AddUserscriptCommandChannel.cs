using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.YouTube.Infrastructure.Postgres.Data.Migrations;

/// <inheritdoc />
public partial class _20261224103137_AddUserscriptCommandChannel : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "capabilities",
            schema: "youtube",
            table: "cookie_userscript_state",
            type: "text",
            nullable: true
        );

        migrationBuilder.AddColumn<DateTime>(
            name: "capabilities_updated_at_utc",
            schema: "youtube",
            table: "cookie_userscript_state",
            type: "timestamp with time zone",
            nullable: true
        );

        migrationBuilder.AddColumn<DateTime>(
            name: "ping_requested_at_utc",
            schema: "youtube",
            table: "cookie_userscript_state",
            type: "timestamp with time zone",
            nullable: true
        );

        migrationBuilder.AddColumn<DateTime>(
            name: "sync_requested_at_utc",
            schema: "youtube",
            table: "cookie_userscript_state",
            type: "timestamp with time zone",
            nullable: true
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "capabilities",
            schema: "youtube",
            table: "cookie_userscript_state"
        );

        migrationBuilder.DropColumn(
            name: "capabilities_updated_at_utc",
            schema: "youtube",
            table: "cookie_userscript_state"
        );

        migrationBuilder.DropColumn(
            name: "ping_requested_at_utc",
            schema: "youtube",
            table: "cookie_userscript_state"
        );

        migrationBuilder.DropColumn(
            name: "sync_requested_at_utc",
            schema: "youtube",
            table: "cookie_userscript_state"
        );
    }
}
