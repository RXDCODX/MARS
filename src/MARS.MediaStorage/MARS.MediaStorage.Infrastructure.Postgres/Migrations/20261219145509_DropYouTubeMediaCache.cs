using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.MediaStorage.Infrastructure.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261219145509_DropYouTubeMediaCache : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "YouTubeMediaCacheEntries", schema: "mediastorage");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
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
                ArtworkUrl = table.Column<string>(type: "text", nullable: true),
                AttemptCount = table.Column<int>(type: "integer", nullable: false),
                AudioBytes = table.Column<long>(type: "bigint", nullable: false),
                AudioContainer = table.Column<string>(type: "text", nullable: true),
                AudioFormatId = table.Column<string>(type: "text", nullable: true),
                AudioStatus = table.Column<int>(type: "integer", nullable: false),
                Author = table.Column<string>(type: "text", nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
                DurationSeconds = table.Column<double>(type: "double precision", nullable: false),
                FailureReason = table.Column<string>(
                    type: "character varying(1000)",
                    maxLength: 1000,
                    nullable: true
                ),
                LastAccessUtc = table.Column<DateTimeOffset>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
                Title = table.Column<string>(type: "text", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
                Url = table.Column<string>(type: "text", nullable: false),
                VideoBytes = table.Column<long>(type: "bigint", nullable: false),
                VideoContainer = table.Column<string>(type: "text", nullable: true),
                VideoFormatId = table.Column<string>(type: "text", nullable: true),
                VideoStatus = table.Column<int>(type: "integer", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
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
}
