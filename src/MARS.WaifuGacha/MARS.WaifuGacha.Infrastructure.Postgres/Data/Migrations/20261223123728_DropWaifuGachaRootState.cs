using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.WaifuGacha.Infrastructure.Postgres.Data.Migrations;

/// <inheritdoc />
public partial class _20261223123728_DropWaifuGachaRootState : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "WaifuGachaRootState", schema: "waifu");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "WaifuGachaRootState",
            schema: "waifu",
            columns: table => new
            {
                Name = table.Column<string>(type: "text", nullable: false),
                Description = table.Column<string>(type: "text", nullable: false),
                TypeDescription = table.Column<string>(type: "text", nullable: false),
                Value = table.Column<string>(type: "text", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WaifuGachaRootState", x => x.Name);
            }
        );
    }
}
