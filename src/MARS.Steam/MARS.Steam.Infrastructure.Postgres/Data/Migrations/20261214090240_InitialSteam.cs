using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace MARS.Steam.Infrastructure.Postgres.Data.Migrations;

/// <inheritdoc />
public partial class _20261214090240_InitialSteam : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(name: "steam");

        migrationBuilder.CreateTable(
            name: "steam_accounts",
            schema: "steam",
            columns: table => new
            {
                id = table
                    .Column<int>(type: "integer", nullable: false)
                    .Annotation(
                        "Npgsql:ValueGenerationStrategy",
                        NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                    ),
                steam_id64 = table.Column<string>(
                    type: "character varying(20)",
                    maxLength: 20,
                    nullable: false
                ),
                account_name = table.Column<string>(
                    type: "character varying(128)",
                    maxLength: 128,
                    nullable: true
                ),
                refresh_token = table.Column<string>(type: "text", nullable: true),
                created_at_utc = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
                last_logon_at_utc = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: true
                ),
                last_error = table.Column<string>(
                    type: "character varying(1024)",
                    maxLength: 1024,
                    nullable: true
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_steam_accounts", x => x.id);
            }
        );

        migrationBuilder.CreateTable(
            name: "steam_app_names",
            schema: "steam",
            columns: table => new
            {
                app_id = table.Column<int>(type: "integer", nullable: false),
                name = table.Column<string>(
                    type: "character varying(512)",
                    maxLength: 512,
                    nullable: false
                ),
                resolved_at_utc = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_steam_app_names", x => x.app_id);
            }
        );

        migrationBuilder.CreateTable(
            name: "steam_streamers",
            schema: "steam",
            columns: table => new
            {
                id = table
                    .Column<long>(type: "bigint", nullable: false)
                    .Annotation(
                        "Npgsql:ValueGenerationStrategy",
                        NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                    ),
                twitch_login = table.Column<string>(
                    type: "character varying(128)",
                    maxLength: 128,
                    nullable: false
                ),
                twitch_id = table.Column<string>(
                    type: "character varying(64)",
                    maxLength: 64,
                    nullable: true
                ),
                discord_guild_id = table.Column<string>(
                    type: "character varying(64)",
                    maxLength: 64,
                    nullable: true
                ),
                discord_channel_id = table.Column<string>(
                    type: "character varying(64)",
                    maxLength: 64,
                    nullable: true
                ),
                is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                created_at_utc = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
                updated_at_utc = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_steam_streamers", x => x.id);
            }
        );

        migrationBuilder.CreateTable(
            name: "steam_targets",
            schema: "steam",
            columns: table => new
            {
                id = table
                    .Column<long>(type: "bigint", nullable: false)
                    .Annotation(
                        "Npgsql:ValueGenerationStrategy",
                        NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                    ),
                streamer_id = table.Column<long>(type: "bigint", nullable: false),
                steam_id64 = table.Column<string>(
                    type: "character varying(20)",
                    maxLength: 20,
                    nullable: false
                ),
                discord_user_id = table.Column<string>(
                    type: "character varying(64)",
                    maxLength: 64,
                    nullable: true
                ),
                app_ids = table.Column<int[]>(type: "integer[]", nullable: false),
                is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                message_template = table.Column<string>(type: "text", nullable: true),
                send_non_joinable_lobbies = table.Column<bool>(type: "boolean", nullable: false),
                last_app_id = table.Column<int>(type: "integer", nullable: true),
                last_lobby_id = table.Column<string>(
                    type: "character varying(32)",
                    maxLength: 32,
                    nullable: true
                ),
                last_destination = table.Column<string>(
                    type: "character varying(160)",
                    maxLength: 160,
                    nullable: true
                ),
                updated_at_utc = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_steam_targets", x => x.id);
                table.ForeignKey(
                    name: "FK_steam_targets_steam_streamers_streamer_id",
                    column: x => x.streamer_id,
                    principalSchema: "steam",
                    principalTable: "steam_streamers",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade
                );
            }
        );

        migrationBuilder.CreateIndex(
            name: "IX_steam_streamers_twitch_login",
            schema: "steam",
            table: "steam_streamers",
            column: "twitch_login",
            unique: true
        );

        migrationBuilder.CreateIndex(
            name: "IX_steam_targets_streamer_id_steam_id64",
            schema: "steam",
            table: "steam_targets",
            columns: new[] { "streamer_id", "steam_id64" },
            unique: true
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "steam_accounts", schema: "steam");

        migrationBuilder.DropTable(name: "steam_app_names", schema: "steam");

        migrationBuilder.DropTable(name: "steam_targets", schema: "steam");

        migrationBuilder.DropTable(name: "steam_streamers", schema: "steam");
    }
}
