using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.SoundRequest.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261220122611_AddYouTubeCacheLastAccess : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "LastAccessUtc",
            schema: "media",
            table: "YouTubeCacheMedia",
            type: "timestamp with time zone",
            nullable: true
        );

        migrationBuilder.Sql(
            """UPDATE media."YouTubeCacheMedia" SET "LastAccessUtc" = "UpdatedAtUtc";"""
        );

        migrationBuilder.AlterColumn<DateTimeOffset>(
            name: "LastAccessUtc",
            schema: "media",
            table: "YouTubeCacheMedia",
            type: "timestamp with time zone",
            nullable: false,
            oldClrType: typeof(DateTimeOffset),
            oldType: "timestamp with time zone",
            oldNullable: true
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "LastAccessUtc",
            schema: "media",
            table: "YouTubeCacheMedia"
        );
    }
}
