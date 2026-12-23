using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.Admin.Infrastructure.Postgres.Data.Migrations;

/// <inheritdoc />
public partial class _20261223105609_AddConstantOverrides : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ConstantOverrides",
            schema: "admin",
            columns: table => new
            {
                Key = table.Column<string>(
                    type: "character varying(200)",
                    maxLength: 200,
                    nullable: false
                ),
                Value = table.Column<string>(
                    type: "character varying(4000)",
                    maxLength: 4000,
                    nullable: true
                ),
                Description = table.Column<string>(type: "text", nullable: true),
                UpdatedAt = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ConstantOverrides", x => x.Key);
            }
        );

        // Действующие значения RootState переезжают в новую таблицу; сама
        // RootState остаётся до отдельной задачи. Пустые значения не копируются:
        // это «не задано», а не переопределение.
        migrationBuilder.Sql(
            """
            INSERT INTO admin."ConstantOverrides" ("Key","Value","Description","UpdatedAt")
            SELECT "Name","Value","Description", now()
            FROM admin."RootState"
            WHERE "Value" IS NOT NULL AND "Value" <> ''
            ON CONFLICT ("Key") DO NOTHING;
            """
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "ConstantOverrides", schema: "admin");
    }
}
