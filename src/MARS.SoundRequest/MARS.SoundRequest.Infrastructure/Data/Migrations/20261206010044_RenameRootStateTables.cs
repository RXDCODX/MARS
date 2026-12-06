using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.SoundRequest.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class RenameRootStateTables : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            @"DO $$
BEGIN
    IF to_regclass('media.""RootState""') IS NOT NULL
        AND to_regclass('media.""SoundRequestRootState""') IS NULL THEN
        ALTER TABLE media.""RootState"" RENAME TO ""SoundRequestRootState"";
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
    IF to_regclass('media.""SoundRequestRootState""') IS NOT NULL
        AND to_regclass('media.""RootState""') IS NULL THEN
        ALTER TABLE media.""SoundRequestRootState"" RENAME TO ""RootState"";
    END IF;
END $$;"
        );
    }
}
