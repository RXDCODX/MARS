using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.Twitch.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class SoftDeleteRandomArtReward : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            "UPDATE twitch.\"ChannelRewards\" SET \"IsDeleted\" = TRUE "
                + "WHERE \"RewardCode\" = 'RandomArtHandler' OR \"Title\" = '🎨 Random Art';"
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            "UPDATE twitch.\"ChannelRewards\" SET \"IsDeleted\" = FALSE "
                + "WHERE \"RewardCode\" = 'RandomArtHandler' OR \"Title\" = '🎨 Random Art';"
        );
    }
}
