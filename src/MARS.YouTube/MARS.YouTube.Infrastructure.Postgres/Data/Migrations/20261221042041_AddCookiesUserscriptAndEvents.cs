using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace MARS.YouTube.Infrastructure.Postgres.Data.Migrations;

/// <inheritdoc />
public partial class _20261221042041_AddCookiesUserscriptAndEvents : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "cookie_events",
            schema: "youtube",
            columns: table => new
            {
                id = table
                    .Column<long>(type: "bigint", nullable: false)
                    .Annotation(
                        "Npgsql:ValueGenerationStrategy",
                        NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                    ),
                occurred_at_utc = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
                provider = table.Column<string>(
                    type: "character varying(32)",
                    maxLength: 32,
                    nullable: true
                ),
                source = table.Column<string>(
                    type: "character varying(32)",
                    maxLength: 32,
                    nullable: false
                ),
                action = table.Column<string>(
                    type: "character varying(64)",
                    maxLength: 64,
                    nullable: false
                ),
                outcome = table.Column<string>(
                    type: "character varying(64)",
                    maxLength: 64,
                    nullable: false
                ),
                level = table.Column<string>(
                    type: "character varying(16)",
                    maxLength: 16,
                    nullable: false
                ),
                message = table.Column<string>(type: "text", nullable: false),
                duration_ms = table.Column<int>(type: "integer", nullable: true),
                revision = table.Column<int>(type: "integer", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_cookie_events", x => x.id);
            }
        );

        migrationBuilder.CreateTable(
            name: "userscript_revisions",
            schema: "youtube",
            columns: table => new
            {
                revision = table
                    .Column<int>(type: "integer", nullable: false)
                    .Annotation(
                        "Npgsql:ValueGenerationStrategy",
                        NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                    ),
                content = table.Column<string>(type: "text", nullable: false),
                size_bytes = table.Column<int>(type: "integer", nullable: false),
                created_at_utc = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
                is_pinned = table.Column<bool>(
                    type: "boolean",
                    nullable: false,
                    defaultValue: false
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_userscript_revisions", x => x.revision);
            }
        );

        migrationBuilder.CreateIndex(
            name: "ix_cookie_events_occurred_at_utc",
            schema: "youtube",
            table: "cookie_events",
            column: "occurred_at_utc",
            descending: new bool[0]
        );

        migrationBuilder.CreateIndex(
            name: "ix_cookie_events_provider",
            schema: "youtube",
            table: "cookie_events",
            column: "provider"
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "cookie_events", schema: "youtube");

        migrationBuilder.DropTable(name: "userscript_revisions", schema: "youtube");
    }
}
