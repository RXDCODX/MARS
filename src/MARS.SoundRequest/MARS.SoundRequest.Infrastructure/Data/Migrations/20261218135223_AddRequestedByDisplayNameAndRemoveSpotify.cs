using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.SoundRequest.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261218135223_AddRequestedByDisplayNameAndRemoveSpotify : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "RequestedByDisplayName",
            schema: "media",
            table: "QueueItems",
            type: "character varying(256)",
            maxLength: 256,
            nullable: false,
            defaultValue: ""
        );

        migrationBuilder.Sql(
            """
            DELETE FROM media."SoundRequestRootState"
            WHERE "Name" = 'SoundRequestProvider'
               OR "Name" LIKE 'SoundRequestSpotify%';

            DELETE FROM media."QueueItems"
            WHERE "TrackId" IN (
                SELECT "Id"
                FROM media."Tracks"
                WHERE COALESCE("VideoId", '') ILIKE 'spotify:%'
                   OR "Url" ILIKE 'spotify:%'
                   OR "Url" ILIKE '%open.spotify.com%'
            );

            DELETE FROM media."Tracks" AS t
            WHERE (
                    COALESCE(t."VideoId", '') ILIKE 'spotify:%'
                    OR t."Url" ILIKE 'spotify:%'
                    OR t."Url" ILIKE '%open.spotify.com%'
                )
              AND NOT EXISTS (
                  SELECT 1 FROM media."QueueItems" AS qi WHERE qi."TrackId" = t."Id"
              );
            """
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "RequestedByDisplayName",
            schema: "media",
            table: "QueueItems"
        );
    }
}
