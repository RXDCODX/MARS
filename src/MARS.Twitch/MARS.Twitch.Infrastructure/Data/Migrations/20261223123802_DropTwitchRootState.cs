using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.Twitch.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261223123802_DropTwitchRootState : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "TwitchRootState", schema: "twitch");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "TwitchRootState",
            schema: "twitch",
            columns: table => new
            {
                Name = table.Column<string>(type: "text", nullable: false),
                Description = table.Column<string>(type: "text", nullable: false),
                TypeDescription = table.Column<string>(type: "text", nullable: false),
                Value = table.Column<string>(type: "text", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TwitchRootState", x => x.Name);
            }
        );
    }
}
