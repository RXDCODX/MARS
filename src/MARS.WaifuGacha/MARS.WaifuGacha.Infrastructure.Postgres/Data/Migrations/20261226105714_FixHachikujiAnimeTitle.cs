using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.WaifuGacha.Infrastructure.Postgres.Data.Migrations;

/// <inheritdoc />
public partial class FixHachikujiAnimeTitle : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            UPDATE waifu."Waifus"
            SET "Anime" = 'Истории монстров'
            WHERE "ShikiId" = '22052'
              AND "Anime" = 'Девочка-волшебница Мадока★Волшебный фильм 3: История восстания — Спецвыпуски';
            """
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            UPDATE waifu."Waifus"
            SET "Anime" = 'Девочка-волшебница Мадока★Волшебный фильм 3: История восстания — Спецвыпуски'
            WHERE "ShikiId" = '22052'
              AND "Anime" = 'Истории монстров';
            """
        );
    }
}
