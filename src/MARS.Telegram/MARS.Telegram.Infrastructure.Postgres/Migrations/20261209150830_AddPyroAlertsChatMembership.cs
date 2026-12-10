using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.Telegram.Infrastructure.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261209150830_AddPyroAlertsChatMembership : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "PyroAlertsChatMember",
            schema: "chat",
            table: "TelegramUsers",
            type: "boolean",
            nullable: false,
            defaultValue: false
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "PyroAlertsChatMember",
            schema: "chat",
            table: "TelegramUsers"
        );
    }
}
