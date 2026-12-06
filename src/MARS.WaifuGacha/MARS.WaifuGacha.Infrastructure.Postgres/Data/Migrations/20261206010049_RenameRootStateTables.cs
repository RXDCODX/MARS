using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.WaifuGacha.Infrastructure.Postgres.Data.Migrations;

/// <inheritdoc />
public partial class RenameRootStateTables : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            @"DO $$
BEGIN
    IF to_regclass('waifu.""RootState""') IS NOT NULL
        AND to_regclass('waifu.""WaifuGachaRootState""') IS NULL THEN
        ALTER TABLE waifu.""RootState"" RENAME TO ""WaifuGachaRootState"";
    END IF;
END $$;"
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            @"DO $$
BEGIN
    IF to_regclass('waifu.""WaifuGachaRootState""') IS NOT NULL
        AND to_regclass('waifu.""RootState""') IS NULL THEN
        ALTER TABLE waifu.""WaifuGachaRootState"" RENAME TO ""RootState"";
    END IF;
END $$;"
        );
    }
}
