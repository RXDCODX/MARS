using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.MediaStorage.Infrastructure.Postgres.Migrations;

/// <inheritdoc />
public partial class AddYouTubeMediaCache : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "YouTubeMediaCacheEntries",
            schema: "mediastorage",
            columns: table => new
            {
                VideoId = table.Column<string>(
                    type: "character varying(64)",
                    maxLength: 64,
                    nullable: false
                ),
                Url = table.Column<string>(type: "text", nullable: false),
                Title = table.Column<string>(type: "text", nullable: false),
                Author = table.Column<string>(type: "text", nullable: true),
                ArtworkUrl = table.Column<string>(type: "text", nullable: true),
                DurationSeconds = table.Column<double>(type: "double precision", nullable: false),
                AudioStatus = table.Column<int>(type: "integer", nullable: false),
                VideoStatus = table.Column<int>(type: "integer", nullable: false),
                AudioBytes = table.Column<long>(type: "bigint", nullable: false),
                VideoBytes = table.Column<long>(type: "bigint", nullable: false),
                AudioFormatId = table.Column<string>(type: "text", nullable: true),
                VideoFormatId = table.Column<string>(type: "text", nullable: true),
                FailureReason = table.Column<string>(
                    type: "character varying(1000)",
                    maxLength: 1000,
                    nullable: true
                ),
                AttemptCount = table.Column<int>(type: "integer", nullable: false),
                LastAccessUtc = table.Column<DateTimeOffset>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
                CreatedAtUtc = table.Column<DateTimeOffset>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
                UpdatedAtUtc = table.Column<DateTimeOffset>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_YouTubeMediaCacheEntries", x => x.VideoId);
            }
        );

        migrationBuilder.CreateIndex(
            name: "IX_YouTubeMediaCacheEntries_LastAccessUtc",
            schema: "mediastorage",
            table: "YouTubeMediaCacheEntries",
            column: "LastAccessUtc"
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "YouTubeMediaCacheEntries", schema: "mediastorage");
    }
}
