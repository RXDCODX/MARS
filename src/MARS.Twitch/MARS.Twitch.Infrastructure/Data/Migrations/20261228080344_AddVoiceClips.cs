using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.Twitch.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261228080344_AddVoiceClips : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "VoiceClipHistoryEntries",
            schema: "twitch",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
                Phrase = table.Column<string>(type: "text", nullable: false),
                Source = table.Column<string>(
                    type: "character varying(16)",
                    maxLength: 16,
                    nullable: false
                ),
                Status = table.Column<string>(
                    type: "character varying(16)",
                    maxLength: 16,
                    nullable: false
                ),
                TwitchClipId = table.Column<string>(
                    type: "character varying(64)",
                    maxLength: 64,
                    nullable: true
                ),
                EditUrl = table.Column<string>(
                    type: "character varying(1000)",
                    maxLength: 1000,
                    nullable: true
                ),
                ClipUrl = table.Column<string>(
                    type: "character varying(1000)",
                    maxLength: 1000,
                    nullable: true
                ),
                Error = table.Column<string>(
                    type: "character varying(1000)",
                    maxLength: 1000,
                    nullable: true
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VoiceClipHistoryEntries", x => x.Id);
            }
        );

        migrationBuilder.CreateTable(
            name: "VoiceClipSettings",
            schema: "twitch",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                Phrases = table.Column<string[]>(type: "text[]", nullable: false),
                Language = table.Column<string>(
                    type: "character varying(2)",
                    maxLength: 2,
                    nullable: false
                ),
                CooldownSeconds = table.Column<int>(type: "integer", nullable: false),
                Sensitivity = table.Column<int>(type: "integer", nullable: false),
                LastAutoTriggeredAtUtc = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: true
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VoiceClipSettings", x => x.Id);
            }
        );

        migrationBuilder.CreateIndex(
            name: "IX_VoiceClipHistoryEntries_CreatedAtUtc",
            schema: "twitch",
            table: "VoiceClipHistoryEntries",
            column: "CreatedAtUtc"
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "VoiceClipHistoryEntries", schema: "twitch");

        migrationBuilder.DropTable(name: "VoiceClipSettings", schema: "twitch");
    }
}
