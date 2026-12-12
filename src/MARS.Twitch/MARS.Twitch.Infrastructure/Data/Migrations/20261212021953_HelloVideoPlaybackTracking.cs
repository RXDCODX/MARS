using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.Twitch.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261212021953_HelloVideoPlaybackTracking : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_HelloVideosUsers_TwitchId",
            schema: "twitch",
            table: "HelloVideosUsers"
        );

        migrationBuilder.AddColumn<int>(
            name: "ConsecutiveFailures",
            schema: "twitch",
            table: "HelloVideosUsers",
            type: "integer",
            nullable: false,
            defaultValue: 0
        );

        migrationBuilder.AddColumn<DateTime>(
            name: "CooldownUntil",
            schema: "twitch",
            table: "HelloVideosUsers",
            type: "timestamp with time zone",
            nullable: true
        );

        migrationBuilder.AddColumn<bool>(
            name: "IsEnabled",
            schema: "twitch",
            table: "HelloVideosUsers",
            type: "boolean",
            nullable: false,
            defaultValue: true
        );

        migrationBuilder.AddColumn<DateTime>(
            name: "LastAttemptAt",
            schema: "twitch",
            table: "HelloVideosUsers",
            type: "timestamp with time zone",
            nullable: true
        );

        migrationBuilder.AddColumn<Guid>(
            name: "LastAttemptCorrelationId",
            schema: "twitch",
            table: "HelloVideosUsers",
            type: "uuid",
            nullable: true
        );

        migrationBuilder.AddColumn<string>(
            name: "LastAttemptError",
            schema: "twitch",
            table: "HelloVideosUsers",
            type: "text",
            nullable: true
        );

        migrationBuilder.AddColumn<string>(
            name: "LastAttemptStatus",
            schema: "twitch",
            table: "HelloVideosUsers",
            type: "text",
            nullable: true
        );

        // Уникальный индекс нельзя создать поверх дублей TwitchId: в legacy-
        // данных индекс был неуникальным. Оставляем строку с самым поздним
        // приветствием (при равенстве — с большим Id).
        migrationBuilder.Sql(
            """
            DELETE FROM twitch."HelloVideosUsers" AS a
            USING twitch."HelloVideosUsers" AS b
            WHERE a."TwitchId" = b."TwitchId"
              AND (
                  a."LastTimeNotif" < b."LastTimeNotif"
                  OR (a."LastTimeNotif" = b."LastTimeNotif" AND a."Id" < b."Id")
              );
            """
        );

        migrationBuilder.CreateIndex(
            name: "IX_HelloVideosUsers_TwitchId",
            schema: "twitch",
            table: "HelloVideosUsers",
            column: "TwitchId",
            unique: true
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_HelloVideosUsers_TwitchId",
            schema: "twitch",
            table: "HelloVideosUsers"
        );

        migrationBuilder.DropColumn(
            name: "ConsecutiveFailures",
            schema: "twitch",
            table: "HelloVideosUsers"
        );

        migrationBuilder.DropColumn(
            name: "CooldownUntil",
            schema: "twitch",
            table: "HelloVideosUsers"
        );

        migrationBuilder.DropColumn(name: "IsEnabled", schema: "twitch", table: "HelloVideosUsers");

        migrationBuilder.DropColumn(
            name: "LastAttemptAt",
            schema: "twitch",
            table: "HelloVideosUsers"
        );

        migrationBuilder.DropColumn(
            name: "LastAttemptCorrelationId",
            schema: "twitch",
            table: "HelloVideosUsers"
        );

        migrationBuilder.DropColumn(
            name: "LastAttemptError",
            schema: "twitch",
            table: "HelloVideosUsers"
        );

        migrationBuilder.DropColumn(
            name: "LastAttemptStatus",
            schema: "twitch",
            table: "HelloVideosUsers"
        );

        migrationBuilder.CreateIndex(
            name: "IX_HelloVideosUsers_TwitchId",
            schema: "twitch",
            table: "HelloVideosUsers",
            column: "TwitchId"
        );
    }
}
