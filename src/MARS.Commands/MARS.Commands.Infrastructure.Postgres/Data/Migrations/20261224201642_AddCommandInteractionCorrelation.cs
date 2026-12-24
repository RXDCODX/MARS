using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.Commands.Infrastructure.Postgres.Data.Migrations;

/// <inheritdoc />
public partial class _20261224201642_AddCommandInteractionCorrelation : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "InteractionCorrelationId",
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
            name: "InteractionCorrelationId",
            schema: "commands",
            table: "CommandExecutions"
        );
    }
}
