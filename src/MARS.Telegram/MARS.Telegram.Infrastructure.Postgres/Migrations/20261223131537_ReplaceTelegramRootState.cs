using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.Telegram.Infrastructure.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261223131537_ReplaceTelegramRootState : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "GooglePhotosAuthState",
            schema: "chat",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                AccessToken = table.Column<string>(type: "text", nullable: false),
                RefreshToken = table.Column<string>(type: "text", nullable: false),
                AccessTokenExpiresAtUtc = table.Column<string>(type: "text", nullable: false),
                OAuthState = table.Column<string>(type: "text", nullable: false),
                IsAuthorized = table.Column<bool>(type: "boolean", nullable: false),
                UpdatedAt = table.Column<DateTime>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_GooglePhotosAuthState", x => x.Id);
            }
        );

        migrationBuilder.CreateTable(
            name: "TelegramBotState",
            schema: "chat",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                BotUpdatesState = table.Column<string>(type: "text", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TelegramBotState", x => x.Id);
            }
        );

        migrationBuilder.CreateTable(
            name: "TelegramProxyState",
            schema: "chat",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                ProxyUrl = table.Column<string>(type: "text", nullable: false),
                MtProxyUrl = table.Column<string>(type: "text", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TelegramProxyState", x => x.Id);
            }
        );

        // Перенос по ключам legacy-таблицы. Строка создаётся только для групп
        // ключей, которые реально были: на свежей базе таблицы остаются пустыми,
        // и сервис создаёт одиночную строку при первой записи.
        migrationBuilder.Sql(
            """
            INSERT INTO chat."GooglePhotosAuthState"
                ("Id","AccessToken","RefreshToken","AccessTokenExpiresAtUtc","OAuthState","IsAuthorized","UpdatedAt")
            SELECT 1,
                COALESCE(MAX("Value") FILTER (WHERE "Name" = 'GooglePhotosAccessToken'), ''),
                COALESCE(MAX("Value") FILTER (WHERE "Name" = 'GooglePhotosRefreshToken'), ''),
                COALESCE(MAX("Value") FILTER (WHERE "Name" = 'GooglePhotosAccessTokenExpiresAtUtc'), ''),
                COALESCE(MAX("Value") FILTER (WHERE "Name" = 'GooglePhotosOAuthState'), ''),
                COALESCE(bool_or("Name" = 'GooglePhotosIsAuthorized' AND lower("Value") = 'true'), false),
                now()
            FROM chat."TelegramRootState"
            HAVING COUNT(*) FILTER (WHERE "Name" LIKE 'GooglePhotos%') > 0;

            INSERT INTO chat."TelegramBotState" ("Id","BotUpdatesState")
            SELECT 1, "Value"
            FROM chat."TelegramRootState"
            WHERE "Name" = 'WTelegramBotUpdatesState';

            INSERT INTO chat."TelegramProxyState" ("Id","ProxyUrl","MtProxyUrl")
            SELECT 1,
                COALESCE(MAX("Value") FILTER (WHERE "Name" = 'WTelegramProxyUrl'), ''),
                COALESCE(MAX("Value") FILTER (WHERE "Name" = 'WTelegramMtProxyUrl'), '')
            FROM chat."TelegramRootState"
            HAVING COUNT(*) FILTER (WHERE "Name" IN ('WTelegramProxyUrl','WTelegramMtProxyUrl')) > 0;
            """
        );

        migrationBuilder.DropTable(name: "TelegramRootState", schema: "chat");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Откат восстанавливает пустую legacy-таблицу и по возможности копирует
        // в неё известные ключи: исходные строки, удалённые в Up, не вернуть.
        migrationBuilder.CreateTable(
            name: "TelegramRootState",
            schema: "chat",
            columns: table => new
            {
                Name = table.Column<string>(type: "text", nullable: false),
                Description = table.Column<string>(type: "text", nullable: false),
                TypeDescription = table.Column<string>(type: "text", nullable: false),
                Value = table.Column<string>(type: "text", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TelegramRootState", x => x.Name);
            }
        );

        migrationBuilder.Sql(
            """
            INSERT INTO chat."TelegramRootState" ("Name","Value","Description","TypeDescription")
            SELECT 'GooglePhotosAccessToken', "AccessToken", '', 'string'
            FROM chat."GooglePhotosAuthState" WHERE "Id" = 1
            UNION ALL
            SELECT 'GooglePhotosRefreshToken', "RefreshToken", '', 'string'
            FROM chat."GooglePhotosAuthState" WHERE "Id" = 1
            UNION ALL
            SELECT 'GooglePhotosAccessTokenExpiresAtUtc', "AccessTokenExpiresAtUtc", '', 'string'
            FROM chat."GooglePhotosAuthState" WHERE "Id" = 1
            UNION ALL
            SELECT 'GooglePhotosOAuthState', "OAuthState", '', 'string'
            FROM chat."GooglePhotosAuthState" WHERE "Id" = 1
            UNION ALL
            SELECT 'GooglePhotosIsAuthorized',
                CASE WHEN "IsAuthorized" THEN 'true' ELSE 'false' END, '', 'string'
            FROM chat."GooglePhotosAuthState" WHERE "Id" = 1
            UNION ALL
            SELECT 'WTelegramBotUpdatesState', "BotUpdatesState", '', 'string'
            FROM chat."TelegramBotState" WHERE "Id" = 1
            UNION ALL
            SELECT 'WTelegramProxyUrl', "ProxyUrl", '', 'string'
            FROM chat."TelegramProxyState" WHERE "Id" = 1
            UNION ALL
            SELECT 'WTelegramMtProxyUrl', "MtProxyUrl", '', 'string'
            FROM chat."TelegramProxyState" WHERE "Id" = 1
            ON CONFLICT ("Name") DO NOTHING;
            """
        );

        migrationBuilder.DropTable(name: "GooglePhotosAuthState", schema: "chat");

        migrationBuilder.DropTable(name: "TelegramBotState", schema: "chat");

        migrationBuilder.DropTable(name: "TelegramProxyState", schema: "chat");
    }
}
