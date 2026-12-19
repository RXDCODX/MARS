using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.SoundRequest.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261219145501_AddYouTubeCacheStorage : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "YouTubeCacheMedia",
            schema: "media",
            columns: table => new
            {
                VideoId = table.Column<string>(
                    type: "character varying(64)",
                    maxLength: 64,
                    nullable: false
                ),
                Kind = table.Column<int>(type: "integer", nullable: false),
                Container = table.Column<string>(
                    type: "character varying(16)",
                    maxLength: 16,
                    nullable: true
                ),
                FormatId = table.Column<string>(
                    type: "character varying(64)",
                    maxLength: 64,
                    nullable: true
                ),
                TotalBytes = table.Column<long>(type: "bigint", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_YouTubeCacheMedia", x => new { x.VideoId, x.Kind });
            }
        );

        migrationBuilder.CreateTable(
            name: "YouTubeCacheChunks",
            schema: "media",
            columns: table => new
            {
                VideoId = table.Column<string>(
                    type: "character varying(64)",
                    maxLength: 64,
                    nullable: false
                ),
                Kind = table.Column<int>(type: "integer", nullable: false),
                ChunkIndex = table.Column<int>(type: "integer", nullable: false),
                Data = table.Column<byte[]>(type: "bytea", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey(
                    "PK_YouTubeCacheChunks",
                    x => new
                    {
                        x.VideoId,
                        x.Kind,
                        x.ChunkIndex,
                    }
                );
                table.ForeignKey(
                    name: "FK_YouTubeCacheChunks_YouTubeCacheMedia_VideoId_Kind",
                    columns: x => new { x.VideoId, x.Kind },
                    principalSchema: "media",
                    principalTable: "YouTubeCacheMedia",
                    principalColumns: new[] { "VideoId", "Kind" },
                    onDelete: ReferentialAction.Cascade
                );
            }
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "YouTubeCacheChunks", schema: "media");

        migrationBuilder.DropTable(name: "YouTubeCacheMedia", schema: "media");
    }
}
