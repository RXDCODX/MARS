using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.Settings.Infrastructure.Postgres.Data.Migrations;

/// <inheritdoc />
public partial class _20261215061157_SeedLinkRewriteRules : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.InsertData(
            schema: "settings",
            table: "LinkRules",
            columns: new[]
            {
                "Id",
                "Action",
                "ChatScope",
                "CreatedAtUtc",
                "IgnoreBots",
                "IsEnabled",
                "Name",
                "Order",
                "Pattern",
                "Platforms",
                "Replacement",
                "UpdatedAtUtc",
            },
            values: new object[,]
            {
                {
                    new Guid("6a1e7c10-0000-4000-8000-000000000010"),
                    1,
                    0,
                    new DateTime(2026, 12, 15, 0, 0, 0, 0, DateTimeKind.Utc),
                    true,
                    true,
                    "Twitter → FixupX",
                    10,
                    "(?is)^(?:<@!?\\d+> : )?(.*?)https?://(?:[A-Za-z0-9-]+\\.)?(?:twitter\\.com|x\\.com)/([A-Za-z0-9_]+/status/\\d+)(?:\\?[^\\s<>()]*)?(.*)$",
                    2,
                    "{userMention} : $1[Twitter](https://fixupx.com/$2)$3",
                    new DateTime(2026, 12, 15, 0, 0, 0, 0, DateTimeKind.Utc),
                },
                {
                    new Guid("6a1e7c20-0000-4000-8000-000000000020"),
                    1,
                    0,
                    new DateTime(2026, 12, 15, 0, 0, 0, 0, DateTimeKind.Utc),
                    true,
                    true,
                    "TikTok → Tnktok",
                    20,
                    "(?is)^(?:<@!?\\d+> : )?(.*?)https?://([A-Za-z0-9-]+\\.)?tiktok\\.com/([^\\s<>()]*)(.*)$",
                    2,
                    "{userMention} : $1[Tiktok](https://$2tnktok.com/$3)$4",
                    new DateTime(2026, 12, 15, 0, 0, 0, 0, DateTimeKind.Utc),
                },
                {
                    new Guid("6a1e7c30-0000-4000-8000-000000000030"),
                    1,
                    0,
                    new DateTime(2026, 12, 15, 0, 0, 0, 0, DateTimeKind.Utc),
                    true,
                    true,
                    "Instagram → OGInstagram",
                    30,
                    "(?is)^(?:<@!?\\d+> : )?(.*?)https?://(?:[A-Za-z0-9-]+\\.)?(?:instagram\\.com|instagr\\.am)/(?:[A-Za-z0-9_.]+/)?((?:reels|reel|p|tv)/[A-Za-z0-9_-]+/?)(?:\\?[^\\s<>()]*)?(.*)$",
                    2,
                    "{userMention} : $1[Instagram](https://g.oginstagram.com/$2)$3",
                    new DateTime(2026, 12, 15, 0, 0, 0, 0, DateTimeKind.Utc),
                },
            }
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DeleteData(
            schema: "settings",
            table: "LinkRules",
            keyColumn: "Id",
            keyValue: new Guid("6a1e7c10-0000-4000-8000-000000000010")
        );

        migrationBuilder.DeleteData(
            schema: "settings",
            table: "LinkRules",
            keyColumn: "Id",
            keyValue: new Guid("6a1e7c20-0000-4000-8000-000000000020")
        );

        migrationBuilder.DeleteData(
            schema: "settings",
            table: "LinkRules",
            keyColumn: "Id",
            keyValue: new Guid("6a1e7c30-0000-4000-8000-000000000030")
        );
    }
}
