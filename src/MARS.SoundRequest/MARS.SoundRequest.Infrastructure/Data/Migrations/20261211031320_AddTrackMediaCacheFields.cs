using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.SoundRequest.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261211031320_AddTrackMediaCacheFields : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "CacheStatus",
            schema: "media",
            table: "Tracks",
            type: "character varying(16)",
            maxLength: 16,
            nullable: false,
            defaultValue: "none"
        );

        migrationBuilder.AddColumn<string>(
            name: "MediaKind",
            schema: "media",
            table: "Tracks",
            type: "character varying(16)",
            maxLength: 16,
            nullable: true
        );

        migrationBuilder.AddColumn<string>(
            name: "MediaUrl",
            schema: "media",
            table: "Tracks",
            type: "character varying(512)",
            maxLength: 512,
            nullable: true
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "CacheStatus", schema: "media", table: "Tracks");

        migrationBuilder.DropColumn(name: "MediaKind", schema: "media", table: "Tracks");

        migrationBuilder.DropColumn(name: "MediaUrl", schema: "media", table: "Tracks");
    }
}
