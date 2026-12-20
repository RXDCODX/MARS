using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.SoundRequest.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261219232259_AddPlayerSeekRevision : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<long>(
            name: "SeekRevision",
            schema: "media",
            table: "PlayerStates",
            type: "bigint",
            nullable: false,
            defaultValue: 0L
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "SeekRevision", schema: "media", table: "PlayerStates");
    }
}
