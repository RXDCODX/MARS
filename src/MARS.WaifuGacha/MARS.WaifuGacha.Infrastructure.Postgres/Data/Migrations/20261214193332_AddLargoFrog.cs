using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.WaifuGacha.Infrastructure.Postgres.Data.Migrations;

/// <inheritdoc />
public partial class AddLargoFrog : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            INSERT INTO waifu."Frogs" ("CommonName","ScientificName","Family","RussianName","ThumbnailUrl","Size","Status","Category","Habits","WhenAdded","LastOrder","OrderCount")
            VALUES ('Largo','Dota 2',NULL,'Ларго','/frogs/largo.jpg',NULL,NULL,NULL,'Strums music to empower allies and can dispel with a lick','2026-12-14 00:00:00+00','2000-01-01 00:00:00+00','0')
            ON CONFLICT DO NOTHING;
            """
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DELETE FROM waifu."Frogs"
            WHERE "CommonName" = 'Largo' AND "ThumbnailUrl" = '/frogs/largo.jpg';
            """
        );
    }
}
