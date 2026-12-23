using MARS.TestKit.Postgres;
using MARS.Twitch.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace MARS.Twitch.Tests.Migrations;

/// <summary>
/// DropTwitchRootState на живой PostgreSQL: таблица состояния удаляется, а
/// откат создаёт её заново.
/// </summary>
public sealed class DropTwitchRootStateMigrationTests
{
    [Fact]
    public async Task DropsTableReversibly()
    {
        var verification = await RootStateDropMigrationVerifier.VerifyAsync(
            connectionString => new TwitchDbContext(
                new DbContextOptionsBuilder<TwitchDbContext>()
                    .UseNpgsql(
                        connectionString,
                        npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "twitch")
                    )
                    .Options
            ),
            "twitch",
            "TwitchRootState",
            "DropTwitchRootState",
            TestContext.Current.CancellationToken
        );

        Assert.True(verification.TableDropped, "таблица TwitchRootState не удалена");
        Assert.True(verification.TableRestored, "откат не вернул таблицу TwitchRootState");
    }
}
