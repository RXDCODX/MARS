using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.Twitch.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261218000134_AddEmoteCatalog : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "EmoteProviderStates",
            schema: "twitch",
            columns: table => new
            {
                Provider = table.Column<string>(
                    type: "character varying(32)",
                    maxLength: 32,
                    nullable: false
                ),
                LastSyncedAt = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: true
                ),
                LastAttemptAt = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: true
                ),
                LastError = table.Column<string>(
                    type: "character varying(1000)",
                    maxLength: 1000,
                    nullable: true
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EmoteProviderStates", x => x.Provider);
            }
        );

        migrationBuilder.CreateTable(
            name: "Emotes",
            schema: "twitch",
            columns: table => new
            {
                Provider = table.Column<string>(
                    type: "character varying(32)",
                    maxLength: 32,
                    nullable: false
                ),
                Scope = table.Column<string>(
                    type: "character varying(16)",
                    maxLength: 16,
                    nullable: false
                ),
                EmoteId = table.Column<string>(
                    type: "character varying(128)",
                    maxLength: 128,
                    nullable: false
                ),
                Name = table.Column<string>(
                    type: "character varying(128)",
                    maxLength: 128,
                    nullable: false
                ),
                Flags = table.Column<int>(type: "integer", nullable: false),
                Animated = table.Column<bool>(type: "boolean", nullable: false),
                ZeroWidth = table.Column<bool>(type: "boolean", nullable: false),
                Width = table.Column<int>(type: "integer", nullable: true),
                Height = table.Column<int>(type: "integer", nullable: true),
                ContentType = table.Column<string>(
                    type: "character varying(64)",
                    maxLength: 64,
                    nullable: false
                ),
                ImageBytes = table.Column<byte[]>(type: "bytea", nullable: false),
                UpdatedAt = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey(
                    "PK_Emotes",
                    x => new
                    {
                        x.Provider,
                        x.Scope,
                        x.EmoteId,
                    }
                );
            }
        );

        migrationBuilder.CreateIndex(
            name: "IX_Emotes_Provider_Name",
            schema: "twitch",
            table: "Emotes",
            columns: new[] { "Provider", "Name" }
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "EmoteProviderStates", schema: "twitch");

        migrationBuilder.DropTable(name: "Emotes", schema: "twitch");
    }
}
