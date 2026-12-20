using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.Commands.Infrastructure.Postgres.Data.Migrations;

/// <inheritdoc />
public partial class _20261220124334_AddCommandDeliveryContext : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "CallerUserName",
            schema: "commands",
            table: "CommandExecutions",
            type: "character varying(256)",
            maxLength: 256,
            nullable: true
        );

        migrationBuilder.AddColumn<string>(
            name: "ReplyTo",
            schema: "commands",
            table: "CommandExecutions",
            type: "character varying(256)",
            maxLength: 256,
            nullable: true
        );

        migrationBuilder.AddColumn<string>(
            name: "SourceMessageId",
            schema: "commands",
            table: "CommandExecutions",
            type: "character varying(128)",
            maxLength: 128,
            nullable: true
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "CallerUserName",
            schema: "commands",
            table: "CommandExecutions"
        );

        migrationBuilder.DropColumn(
            name: "ReplyTo",
            schema: "commands",
            table: "CommandExecutions"
        );

        migrationBuilder.DropColumn(
            name: "SourceMessageId",
            schema: "commands",
            table: "CommandExecutions"
        );
    }
}
