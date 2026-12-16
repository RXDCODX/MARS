using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.Commands.Infrastructure.Postgres.Data.Migrations;

/// <inheritdoc />
public partial class _20261216091738_AddTekkenFrameData : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "TekkenCharacters",
            schema: "commands",
            columns: table => new
            {
                Slug = table.Column<string>(
                    type: "character varying(64)",
                    maxLength: 64,
                    nullable: false
                ),
                Name = table.Column<string>(
                    type: "character varying(128)",
                    maxLength: 128,
                    nullable: false
                ),
                PageUrl = table.Column<string>(
                    type: "character varying(512)",
                    maxLength: 512,
                    nullable: true
                ),
                ImageUrl = table.Column<string>(
                    type: "character varying(512)",
                    maxLength: 512,
                    nullable: true
                ),
                LastSyncedAtUtc = table.Column<DateTimeOffset>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TekkenCharacters", x => x.Slug);
            }
        );

        migrationBuilder.CreateTable(
            name: "TekkenMoves",
            schema: "commands",
            columns: table => new
            {
                CharacterSlug = table.Column<string>(
                    type: "character varying(64)",
                    maxLength: 64,
                    nullable: false
                ),
                Command = table.Column<string>(
                    type: "character varying(128)",
                    maxLength: 128,
                    nullable: false
                ),
                Name = table.Column<string>(
                    type: "character varying(256)",
                    maxLength: 256,
                    nullable: true
                ),
                HitLevel = table.Column<string>(
                    type: "character varying(64)",
                    maxLength: 64,
                    nullable: true
                ),
                Damage = table.Column<string>(
                    type: "character varying(128)",
                    maxLength: 128,
                    nullable: true
                ),
                StartUpFrame = table.Column<string>(
                    type: "character varying(128)",
                    maxLength: 128,
                    nullable: true
                ),
                BlockFrame = table.Column<string>(
                    type: "character varying(128)",
                    maxLength: 128,
                    nullable: true
                ),
                HitFrame = table.Column<string>(
                    type: "character varying(128)",
                    maxLength: 128,
                    nullable: true
                ),
                CounterHitFrame = table.Column<string>(
                    type: "character varying(128)",
                    maxLength: 128,
                    nullable: true
                ),
                Recovery = table.Column<string>(
                    type: "character varying(128)",
                    maxLength: 128,
                    nullable: true
                ),
                VideoUrl = table.Column<string>(
                    type: "character varying(1024)",
                    maxLength: 1024,
                    nullable: true
                ),
                Notes = table.Column<string[]>(type: "text[]", nullable: true),
                StanceCode = table.Column<string>(
                    type: "character varying(16)",
                    maxLength: 16,
                    nullable: true
                ),
                StanceName = table.Column<string>(
                    type: "character varying(128)",
                    maxLength: 128,
                    nullable: true
                ),
                HeatEngage = table.Column<bool>(type: "boolean", nullable: false),
                HeatSmash = table.Column<bool>(type: "boolean", nullable: false),
                PowerCrush = table.Column<bool>(type: "boolean", nullable: false),
                Throw = table.Column<bool>(type: "boolean", nullable: false),
                Homing = table.Column<bool>(type: "boolean", nullable: false),
                Tornado = table.Column<bool>(type: "boolean", nullable: false),
                HeatBurst = table.Column<bool>(type: "boolean", nullable: false),
                RequiresHeat = table.Column<bool>(type: "boolean", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TekkenMoves", x => new { x.CharacterSlug, x.Command });
                table.ForeignKey(
                    name: "FK_TekkenMoves_TekkenCharacters_CharacterSlug",
                    column: x => x.CharacterSlug,
                    principalSchema: "commands",
                    principalTable: "TekkenCharacters",
                    principalColumn: "Slug",
                    onDelete: ReferentialAction.Cascade
                );
            }
        );

        migrationBuilder.CreateIndex(
            name: "IX_TekkenCharacters_Name",
            schema: "commands",
            table: "TekkenCharacters",
            column: "Name",
            unique: true
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "TekkenMoves", schema: "commands");

        migrationBuilder.DropTable(name: "TekkenCharacters", schema: "commands");
    }
}
