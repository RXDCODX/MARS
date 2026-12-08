using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.MediaStorage.Infrastructure.Postgres.Migrations;

/// <inheritdoc />
public partial class AddMemeTranscodeConversions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "MemeTranscodeConversions",
            schema: "mediastorage",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                FilePath = table.Column<string>(type: "text", nullable: false),
                Origin = table.Column<int>(type: "integer", nullable: false),
                Succeeded = table.Column<bool>(type: "boolean", nullable: false),
                ReplacedOriginal = table.Column<bool>(type: "boolean", nullable: false),
                Error = table.Column<string>(type: "text", nullable: true),
                SourceBitrateKbps = table.Column<long>(type: "bigint", nullable: true),
                OutputBitrateKbps = table.Column<long>(type: "bigint", nullable: true),
                OutputSizeBytes = table.Column<long>(type: "bigint", nullable: true),
                OccurredAtUtc = table.Column<DateTimeOffset>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
                DeliveredAtUtc = table.Column<DateTimeOffset>(
                    type: "timestamp with time zone",
                    nullable: true
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MemeTranscodeConversions", x => x.Id);
            }
        );

        migrationBuilder.CreateIndex(
            name: "IX_MemeTranscodeConversions_DeliveredAtUtc",
            schema: "mediastorage",
            table: "MemeTranscodeConversions",
            column: "DeliveredAtUtc"
        );

        migrationBuilder.CreateIndex(
            name: "IX_MemeTranscodeConversions_OccurredAtUtc",
            schema: "mediastorage",
            table: "MemeTranscodeConversions",
            column: "OccurredAtUtc"
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "MemeTranscodeConversions", schema: "mediastorage");
    }
}
