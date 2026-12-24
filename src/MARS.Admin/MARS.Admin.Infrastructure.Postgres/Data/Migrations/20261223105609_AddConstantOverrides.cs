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

        // Таблица создаётся пустой: перенос действующих значений RootState под
        // канонические ключи .constants принадлежит следующей миграции
        // DropAdminRootState, чтобы здесь не копировать технические строки.
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "ConstantOverrides", schema: "admin");
    }
}
