using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.Twitch.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261222045910_AddTwitchAccountTokens : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "AccountDisplayName",
            schema: "twitch",
            table: "TwitchToken",
            type: "text",
            nullable: true
        );

        migrationBuilder.AddColumn<string>(
            name: "AccountId",
            schema: "twitch",
            table: "TwitchToken",
            type: "text",
            nullable: true
        );

        migrationBuilder.AddColumn<int>(
            name: "AccountKind",
            schema: "twitch",
            table: "TwitchToken",
            type: "integer",
            nullable: false,
            defaultValue: 0
        );

        migrationBuilder.AddColumn<string>(
            name: "AccountLogin",
            schema: "twitch",
            table: "TwitchToken",
            type: "text",
            nullable: true
        );

        migrationBuilder.AddColumn<DateTime>(
            name: "NeedsReauthAt",
            schema: "twitch",
            table: "TwitchToken",
            type: "timestamp with time zone",
            nullable: true
        );

        migrationBuilder.CreateIndex(
            name: "IX_TwitchToken_AccountKind",
            schema: "twitch",
            table: "TwitchToken",
            column: "AccountKind",
            unique: true
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_TwitchToken_AccountKind",
            schema: "twitch",
            table: "TwitchToken"
        );

        migrationBuilder.DropColumn(
            name: "AccountDisplayName",
            schema: "twitch",
            table: "TwitchToken"
        );

        migrationBuilder.DropColumn(name: "AccountId", schema: "twitch", table: "TwitchToken");

        migrationBuilder.DropColumn(name: "AccountKind", schema: "twitch", table: "TwitchToken");

        migrationBuilder.DropColumn(name: "AccountLogin", schema: "twitch", table: "TwitchToken");

        migrationBuilder.DropColumn(name: "NeedsReauthAt", schema: "twitch", table: "TwitchToken");
    }
}
