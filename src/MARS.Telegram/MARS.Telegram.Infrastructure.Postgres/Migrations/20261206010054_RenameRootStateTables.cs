using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.Telegram.Infrastructure.Postgres.Migrations;

/// <inheritdoc />
public partial class RenameRootStateTables : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            @"DO $$
BEGIN
    IF to_regclass('chat.""RootState""') IS NOT NULL
        AND to_regclass('chat.""TelegramRootState""') IS NULL THEN
        ALTER TABLE chat.""RootState"" RENAME TO ""TelegramRootState"";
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
    IF to_regclass('chat.""TelegramRootState""') IS NOT NULL
        AND to_regclass('chat.""RootState""') IS NULL THEN
        ALTER TABLE chat.""TelegramRootState"" RENAME TO ""RootState"";
    END IF;
END $$;"
        );
    }
}
