using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.MediaStorage.Infrastructure.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261230084811_AddVoiceActivation : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "MetaInfo_IsVoiceActivationEnabled",
            schema: "mediastorage",
            table: "Alerts",
            type: "boolean",
            nullable: false,
            defaultValue: true
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "MetaInfo_IsVoiceActivationEnabled",
            schema: "mediastorage",
            table: "Alerts"
        );
    }
}
