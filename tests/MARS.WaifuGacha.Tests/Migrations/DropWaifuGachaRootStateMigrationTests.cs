using MARS.TestKit.Postgres;
using MARS.WaifuGacha.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;

namespace MARS.WaifuGacha.Tests.Migrations;

/// <summary>
/// DropWaifuGachaRootState на живой PostgreSQL: таблица состояния удаляется, а
/// откат создаёт её заново.
/// </summary>
public sealed class DropWaifuGachaRootStateMigrationTests
{
    [Fact]
    public async Task DropsTableReversibly()
    {
        var verification = await RootStateDropMigrationVerifier.VerifyAsync(
            connectionString => new WaifuDbContext(
                new DbContextOptionsBuilder<WaifuDbContext>()
                    .UseNpgsql(
                        connectionString,
                        npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "waifu")
                    )
                    .Options
            ),
            "waifu",
            "WaifuGachaRootState",
            "DropWaifuGachaRootState",
            TestContext.Current.CancellationToken
        );

        Assert.True(verification.TableDropped, "таблица WaifuGachaRootState не удалена");
        Assert.True(verification.TableRestored, "откат не вернул таблицу WaifuGachaRootState");
    }
}
