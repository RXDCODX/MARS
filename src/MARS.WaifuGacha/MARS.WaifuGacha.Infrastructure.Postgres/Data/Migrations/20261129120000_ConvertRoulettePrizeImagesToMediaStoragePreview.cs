using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.WaifuGacha.Infrastructure.Postgres.Data.Migrations;

/// <inheritdoc />
public partial class ConvertRoulettePrizeImagesToMediaStoragePreview : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            UPDATE waifu."MikuModules"
            SET "ThumbnailUrl" = '/api/MediaStorage/preview?path=' || replace(substring("ThumbnailUrl" from 2), ' ', '%20')
            WHERE "ThumbnailUrl" LIKE '/miku_monday/%'
              AND "ThumbnailUrl" NOT LIKE '/api/MediaStorage/preview?path=%';

            UPDATE waifu."Fumos"
            SET "ThumbnailUrl" = '/api/MediaStorage/preview?path=' || replace(substring("ThumbnailUrl" from 2), ' ', '%20')
            WHERE "ThumbnailUrl" LIKE '/fumos/%'
              AND "ThumbnailUrl" NOT LIKE '/api/MediaStorage/preview?path=%';

            UPDATE waifu."Frogs"
            SET "ThumbnailUrl" = '/api/MediaStorage/preview?path=' || replace(substring("ThumbnailUrl" from 2), ' ', '%20')
            WHERE "ThumbnailUrl" LIKE '/frogs/%'
              AND "ThumbnailUrl" NOT LIKE '/api/MediaStorage/preview?path=%';
            """
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            UPDATE waifu."MikuModules"
            SET "ThumbnailUrl" = '/' || replace(substring("ThumbnailUrl" from length('/api/MediaStorage/preview?path=') + 1), '%20', ' ')
            WHERE "ThumbnailUrl" LIKE '/api/MediaStorage/preview?path=/miku_monday/%';

            UPDATE waifu."Fumos"
            SET "ThumbnailUrl" = '/' || replace(substring("ThumbnailUrl" from length('/api/MediaStorage/preview?path=') + 1), '%20', ' ')
            WHERE "ThumbnailUrl" LIKE '/api/MediaStorage/preview?path=/fumos/%';

            UPDATE waifu."Frogs"
            SET "ThumbnailUrl" = '/' || replace(substring("ThumbnailUrl" from length('/api/MediaStorage/preview?path=') + 1), '%20', ' ')
            WHERE "ThumbnailUrl" LIKE '/api/MediaStorage/preview?path=/frogs/%';
            """
        );
    }
}
