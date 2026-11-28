using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.WaifuGacha.Infrastructure.Postgres.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddMikuMondayWeeklyUniqueIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_MikuMondayActivations_TwitchUserId_Year_WeekOfYear",
                schema: "waifu",
                table: "MikuMondayActivations",
                columns: new[] { "TwitchUserId", "Year", "WeekOfYear" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MikuMondayActivations_TwitchUserId_Year_WeekOfYear",
                schema: "waifu",
                table: "MikuMondayActivations"
            );
        }
    }
}
