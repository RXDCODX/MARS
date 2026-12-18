using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace MARS.Telegram.Infrastructure.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261217225520_DropTelegramDiscordBridgeTables : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "TelegramDiscordChannelBindings", schema: "chat");

        migrationBuilder.DropTable(name: "TelegramDiscordChannelStates", schema: "chat");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "TelegramDiscordChannelBindings",
            schema: "chat",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
                DiscordChannelId = table.Column<string>(
                    type: "character varying(64)",
                    nullable: false
                ),
                IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                LastError = table.Column<string>(
                    type: "character varying(500)",
                    maxLength: 500,
                    nullable: true
                ),
                TelegramChannelId = table.Column<long>(type: "bigint", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TelegramDiscordChannelBindings", x => x.Id);
            }
        );

        migrationBuilder.CreateTable(
            name: "TelegramDiscordChannelStates",
            schema: "chat",
            columns: table => new
            {
                TelegramChannelId = table
                    .Column<long>(type: "bigint", nullable: false)
                    .Annotation(
                        "Npgsql:ValueGenerationStrategy",
                        NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                    ),
                LastProcessedMessageId = table.Column<int>(type: "integer", nullable: false),
                LastUpdatedUtc = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TelegramDiscordChannelStates", x => x.TelegramChannelId);
            }
        );

        migrationBuilder.CreateIndex(
            name: "IX_TelegramDiscordChannelBindings_TelegramChannelId_DiscordCha~",
            schema: "chat",
            table: "TelegramDiscordChannelBindings",
            columns: new[] { "TelegramChannelId", "DiscordChannelId" },
            unique: true
        );
    }
}
