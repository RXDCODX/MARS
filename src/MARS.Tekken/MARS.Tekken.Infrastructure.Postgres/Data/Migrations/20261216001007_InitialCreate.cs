using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace MARS.Tekken.Infrastructure.Postgres.Data.Migrations;

/// <inheritdoc />
public partial class _20261216001007_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(name: "tekken");

        migrationBuilder.CreateTable(
            name: "connection_state",
            schema: "tekken",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false),
                backend_user_id = table.Column<string>(
                    type: "character varying(64)",
                    maxLength: 64,
                    nullable: true
                ),
                protected_session = table.Column<string>(
                    type: "character varying(4096)",
                    maxLength: 4096,
                    nullable: true
                ),
                last_authorized_at_utc = table.Column<DateTimeOffset>(
                    type: "timestamp with time zone",
                    nullable: true
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_connection_state", x => x.id);
            }
        );

        migrationBuilder.CreateTable(
            name: "rank_point_changes",
            schema: "tekken",
            columns: table => new
            {
                id = table
                    .Column<long>(type: "bigint", nullable: false)
                    .Annotation(
                        "Npgsql:ValueGenerationStrategy",
                        NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                    ),
                polaris_id = table.Column<string>(
                    type: "character varying(32)",
                    maxLength: 32,
                    nullable: false
                ),
                delta = table.Column<int>(type: "integer", nullable: false),
                chara_id = table.Column<string>(
                    type: "character varying(32)",
                    maxLength: 32,
                    nullable: true
                ),
                observed_at_utc = table.Column<DateTimeOffset>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
                battle_id = table.Column<string>(
                    type: "character varying(128)",
                    maxLength: 128,
                    nullable: true
                ),
                kind = table.Column<string>(
                    type: "character varying(16)",
                    maxLength: 16,
                    nullable: false
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_rank_point_changes", x => x.id);
            }
        );

        migrationBuilder.CreateTable(
            name: "ranked_battles",
            schema: "tekken",
            columns: table => new
            {
                id = table
                    .Column<long>(type: "bigint", nullable: false)
                    .Annotation(
                        "Npgsql:ValueGenerationStrategy",
                        NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                    ),
                battle_id = table.Column<string>(
                    type: "character varying(128)",
                    maxLength: 128,
                    nullable: false
                ),
                polaris_id = table.Column<string>(
                    type: "character varying(32)",
                    maxLength: 32,
                    nullable: false
                ),
                battle_at_utc = table.Column<DateTimeOffset>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
                is_win = table.Column<bool>(type: "boolean", nullable: false),
                chara_id = table.Column<string>(
                    type: "character varying(32)",
                    maxLength: 32,
                    nullable: true
                ),
                opponent_polaris_id = table.Column<string>(
                    type: "character varying(32)",
                    maxLength: 32,
                    nullable: true
                ),
                opponent_name = table.Column<string>(
                    type: "character varying(256)",
                    maxLength: 256,
                    nullable: true
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ranked_battles", x => x.id);
            }
        );

        migrationBuilder.CreateTable(
            name: "settings",
            schema: "tekken",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false),
                poll_interval_seconds = table.Column<int>(type: "integer", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_settings", x => x.id);
            }
        );

        migrationBuilder.CreateTable(
            name: "tracked_targets",
            schema: "tekken",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false),
                polaris_id = table.Column<string>(
                    type: "character varying(32)",
                    maxLength: 32,
                    nullable: false
                ),
                display_tekken_id = table.Column<string>(
                    type: "character varying(32)",
                    maxLength: 32,
                    nullable: false
                ),
                player_name = table.Column<string>(
                    type: "character varying(256)",
                    maxLength: 256,
                    nullable: false
                ),
                platform = table.Column<int>(type: "integer", nullable: false),
                platform_label = table.Column<string>(
                    type: "character varying(64)",
                    maxLength: 64,
                    nullable: false
                ),
                steam_id64 = table.Column<string>(
                    type: "character varying(32)",
                    maxLength: 32,
                    nullable: true
                ),
                steam_nickname = table.Column<string>(
                    type: "character varying(256)",
                    maxLength: 256,
                    nullable: true
                ),
                avatar_url = table.Column<string>(
                    type: "character varying(1024)",
                    maxLength: 1024,
                    nullable: true
                ),
                main_chara_id = table.Column<string>(
                    type: "character varying(32)",
                    maxLength: 32,
                    nullable: true
                ),
                main_chara_name = table.Column<string>(
                    type: "character varying(128)",
                    maxLength: 128,
                    nullable: true
                ),
                main_chara_rank = table.Column<int>(type: "integer", nullable: true),
                main_chara_rank_name = table.Column<string>(
                    type: "character varying(128)",
                    maxLength: 128,
                    nullable: true
                ),
                main_chara_rank_point = table.Column<int>(type: "integer", nullable: true),
                tekken_power = table.Column<int>(type: "integer", nullable: true),
                baseline_chara_id = table.Column<string>(
                    type: "character varying(32)",
                    maxLength: 32,
                    nullable: true
                ),
                baseline_rank_point = table.Column<int>(type: "integer", nullable: true),
                tracking_started_at_utc = table.Column<DateTimeOffset>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
                last_polled_at_utc = table.Column<DateTimeOffset>(
                    type: "timestamp with time zone",
                    nullable: true
                ),
                last_success_at_utc = table.Column<DateTimeOffset>(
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
                table.PrimaryKey("PK_tracked_targets", x => x.id);
            }
        );

        migrationBuilder.CreateIndex(
            name: "IX_rank_point_changes_polaris_id_observed_at_utc",
            schema: "tekken",
            table: "rank_point_changes",
            columns: new[] { "polaris_id", "observed_at_utc" }
        );

        migrationBuilder.CreateIndex(
            name: "IX_ranked_battles_battle_id",
            schema: "tekken",
            table: "ranked_battles",
            column: "battle_id",
            unique: true
        );

        migrationBuilder.CreateIndex(
            name: "IX_ranked_battles_polaris_id_battle_at_utc",
            schema: "tekken",
            table: "ranked_battles",
            columns: new[] { "polaris_id", "battle_at_utc" }
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "connection_state", schema: "tekken");

        migrationBuilder.DropTable(name: "rank_point_changes", schema: "tekken");

        migrationBuilder.DropTable(name: "ranked_battles", schema: "tekken");

        migrationBuilder.DropTable(name: "settings", schema: "tekken");

        migrationBuilder.DropTable(name: "tracked_targets", schema: "tekken");
    }
}
