using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.Steam.Infrastructure.Postgres.Data.Migrations;

/// <inheritdoc />
public partial class _20270101131143_AddSteamServiceSettings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "steam_service_settings",
            schema: "steam",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false),
                forward_lobby_invites = table.Column<bool>(type: "boolean", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_steam_service_settings", x => x.id);
            }
        );

        migrationBuilder.InsertData(
            schema: "steam",
            table: "steam_service_settings",
            columns: new[] { "id", "forward_lobby_invites" },
            values: new object[] { 1, true }
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "steam_service_settings", schema: "steam");
    }
}
