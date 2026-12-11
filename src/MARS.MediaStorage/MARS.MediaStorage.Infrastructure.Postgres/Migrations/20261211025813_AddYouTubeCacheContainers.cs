using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.MediaStorage.Infrastructure.Postgres.Migrations;

/// <inheritdoc />
public partial class AddYouTubeCacheContainers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "AudioContainer",
            schema: "mediastorage",
            table: "YouTubeMediaCacheEntries",
            type: "text",
            nullable: true
        );

        migrationBuilder.AddColumn<string>(
            name: "VideoContainer",
            schema: "mediastorage",
            table: "YouTubeMediaCacheEntries",
            type: "text",
            nullable: true
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "AudioContainer",
            schema: "mediastorage",
            table: "YouTubeMediaCacheEntries"
        );

        migrationBuilder.DropColumn(
            name: "VideoContainer",
            schema: "mediastorage",
            table: "YouTubeMediaCacheEntries"
        );
    }
}
