using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.MediaStorage.Infrastructure.Postgres.Migrations;

/// <summary>
/// Модель получила concurrency token <c>xmin</c>. Это системная колонка
/// PostgreSQL, она уже существует у каждой таблицы, поэтому SQL-изменений нет:
/// миграция только фиксирует изменение модели.
/// </summary>
public partial class _20261211044732_AddYouTubeCacheXminConcurrencyToken : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // xmin создаётся PostgreSQL, добавлять колонку вручную нельзя.
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Системная колонка не удаляется.
    }
}
