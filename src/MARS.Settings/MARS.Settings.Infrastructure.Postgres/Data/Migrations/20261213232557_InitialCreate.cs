using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.Settings.Infrastructure.Postgres.Data.Migrations;

/// <inheritdoc />
public partial class _20261213232557_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(name: "settings");

        migrationBuilder.CreateTable(
            name: "LinkRuleGlobalStates",
            schema: "settings",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LinkRuleGlobalStates", x => x.Id);
            }
        );

        migrationBuilder.CreateTable(
            name: "LinkRules",
            schema: "settings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(
                    type: "character varying(200)",
                    maxLength: 200,
                    nullable: false
                ),
                Order = table.Column<int>(type: "integer", nullable: false),
                IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                Pattern = table.Column<string>(
                    type: "character varying(2000)",
                    maxLength: 2000,
                    nullable: false
                ),
                Replacement = table.Column<string>(
                    type: "character varying(2000)",
                    maxLength: 2000,
                    nullable: false
                ),
                Action = table.Column<int>(type: "integer", nullable: false),
                Platforms = table.Column<int>(type: "integer", nullable: false),
                ChatScope = table.Column<int>(type: "integer", nullable: false),
                IgnoreBots = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
                UpdatedAtUtc = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LinkRules", x => x.Id);
            }
        );

        migrationBuilder.CreateTable(
            name: "LinkRuleChats",
            schema: "settings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RuleId = table.Column<Guid>(type: "uuid", nullable: false),
                Platform = table.Column<int>(type: "integer", nullable: false),
                ExternalId = table.Column<string>(
                    type: "character varying(64)",
                    maxLength: 64,
                    nullable: false
                ),
                Title = table.Column<string>(
                    type: "character varying(200)",
                    maxLength: 200,
                    nullable: false
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LinkRuleChats", x => x.Id);
                table.ForeignKey(
                    name: "FK_LinkRuleChats_LinkRules_RuleId",
                    column: x => x.RuleId,
                    principalSchema: "settings",
                    principalTable: "LinkRules",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade
                );
            }
        );

        migrationBuilder.InsertData(
            schema: "settings",
            table: "LinkRuleGlobalStates",
            columns: new[] { "Id", "IsEnabled", "UpdatedAtUtc" },
            values: new object[] { 1, true, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) }
        );

        migrationBuilder.CreateIndex(
            name: "IX_LinkRuleChats_RuleId",
            schema: "settings",
            table: "LinkRuleChats",
            column: "RuleId"
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "LinkRuleChats", schema: "settings");

        migrationBuilder.DropTable(name: "LinkRuleGlobalStates", schema: "settings");

        migrationBuilder.DropTable(name: "LinkRules", schema: "settings");
    }
}
