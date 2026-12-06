using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.Twitch.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class RenameRootStateTables : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            @"DO $$
BEGIN
    IF to_regclass('twitch.""RootState""') IS NOT NULL
        AND to_regclass('twitch.""TwitchRootState""') IS NULL THEN
        ALTER TABLE twitch.""RootState"" RENAME TO ""TwitchRootState"";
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
    IF to_regclass('twitch.""TwitchRootState""') IS NOT NULL
        AND to_regclass('twitch.""RootState""') IS NULL THEN
        ALTER TABLE twitch.""TwitchRootState"" RENAME TO ""RootState"";
    END IF;
END $$;"
        );
    }
}
