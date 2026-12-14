using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.Steam.Infrastructure.Postgres.Data.Migrations;

/// <inheritdoc />
public partial class _20261214101007_AllowMissingSteamId64 : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "steam_id64",
            schema: "steam",
            table: "steam_accounts",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "character varying(20)",
            oldMaxLength: 20
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "steam_id64",
            schema: "steam",
            table: "steam_accounts",
            type: "character varying(20)",
            maxLength: 20,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "character varying(20)",
            oldMaxLength: 20,
            oldNullable: true
        );
    }
}
