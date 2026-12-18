using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.Admin.Infrastructure.Postgres.Data.Migrations;

/// <inheritdoc />
public partial class _20261218135325_RemoveSpotifyRootStateKeys : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DELETE FROM admin."RootState"
            WHERE "Name" = 'SoundRequestProvider'
               OR "Name" LIKE 'SoundRequestSpotify%';
            """
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder) { }
}
