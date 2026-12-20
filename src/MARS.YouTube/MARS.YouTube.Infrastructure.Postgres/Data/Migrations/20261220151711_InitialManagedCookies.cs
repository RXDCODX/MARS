using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.YouTube.Infrastructure.Postgres.Data.Migrations;

/// <inheritdoc />
public partial class _20261220151711_InitialManagedCookies : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(name: "youtube");

        migrationBuilder.CreateTable(
            name: "cookie_jars",
            schema: "youtube",
            columns: table => new
            {
                Provider = table.Column<string>(
                    type: "character varying(32)",
                    maxLength: 32,
                    nullable: false
                ),
                ProtectedPayload = table.Column<string>(type: "text", nullable: false),
                Revision = table.Column<int>(type: "integer", nullable: false),
                CookieCount = table.Column<int>(type: "integer", nullable: false),
                DomainsSummary = table.Column<string>(
                    type: "character varying(2000)",
                    maxLength: 2000,
                    nullable: false
                ),
                UpdatedAtUtc = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
                VerifiedAtUtc = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: true
                ),
                VerificationStatus = table.Column<string>(
                    type: "character varying(32)",
                    maxLength: 32,
                    nullable: false
                ),
                VerificationMessage = table.Column<string>(
                    type: "character varying(1000)",
                    maxLength: 1000,
                    nullable: true
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_cookie_jars", x => x.Provider);
            }
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "cookie_jars", schema: "youtube");
    }
}
