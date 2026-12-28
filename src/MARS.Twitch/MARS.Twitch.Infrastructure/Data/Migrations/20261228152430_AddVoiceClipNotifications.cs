using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.Twitch.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261228152430_AddVoiceClipNotifications : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "NotifyTelegram",
            schema: "twitch",
            table: "VoiceClipSettings",
            type: "boolean",
            nullable: false,
            defaultValue: false
        );

        migrationBuilder.AddColumn<bool>(
            name: "NotifyTwitchChat",
            schema: "twitch",
            table: "VoiceClipSettings",
            type: "boolean",
            nullable: false,
            defaultValue: false
        );

        migrationBuilder.AddColumn<string>(
            name: "TelegramNotificationTemplate",
            schema: "twitch",
            table: "VoiceClipSettings",
            type: "text",
            nullable: false,
            defaultValue: "<b>Клип Twitch готов</b>\n\nФраза: «{phrase}»\n<a href=\"{clipUrl}\">Открыть клип</a>"
        );

        migrationBuilder.AddColumn<string>(
            name: "TwitchNotificationTemplate",
            schema: "twitch",
            table: "VoiceClipSettings",
            type: "text",
            nullable: false,
            defaultValue: "🔔 Создан клип по фразе «{phrase}»: {clipUrl}"
        );

        migrationBuilder.AddColumn<DateTime>(
            name: "NotificationProcessedAtUtc",
            schema: "twitch",
            table: "VoiceClipHistoryEntries",
            type: "timestamp with time zone",
            nullable: true
        );

        migrationBuilder.CreateIndex(
            name: "IX_VoiceClipHistoryEntries_NotificationProcessedAtUtc_CreatedA~",
            schema: "twitch",
            table: "VoiceClipHistoryEntries",
            columns: new[] { "NotificationProcessedAtUtc", "CreatedAtUtc" }
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_VoiceClipHistoryEntries_NotificationProcessedAtUtc_CreatedA~",
            schema: "twitch",
            table: "VoiceClipHistoryEntries"
        );

        migrationBuilder.DropColumn(
            name: "NotifyTelegram",
            schema: "twitch",
            table: "VoiceClipSettings"
        );

        migrationBuilder.DropColumn(
            name: "NotifyTwitchChat",
            schema: "twitch",
            table: "VoiceClipSettings"
        );

        migrationBuilder.DropColumn(
            name: "TelegramNotificationTemplate",
            schema: "twitch",
            table: "VoiceClipSettings"
        );

        migrationBuilder.DropColumn(
            name: "TwitchNotificationTemplate",
            schema: "twitch",
            table: "VoiceClipSettings"
        );

        migrationBuilder.DropColumn(
            name: "NotificationProcessedAtUtc",
            schema: "twitch",
            table: "VoiceClipHistoryEntries"
        );
    }
}
