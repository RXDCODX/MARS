using MARS.TestKit.Postgres;

namespace MARS.Telegram.Tests.Migrations;

/// <summary>
/// v0.0.3 переименовала <c>chat.RootState</c> в <c>chat.TelegramRootState</c>
/// правкой уже применённых миграций, поэтому существующие базы остались со старой
/// таблицей, а история миграций считала схему актуальной.
/// </summary>
public sealed class RootStateRenameMigrationTests : IDisposable
{
    private readonly ChatTestDbContextFactory _factory = new();

    [Fact]
    public async Task LegacyRootStateTableIsRenamedIdempotently()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var context = await _factory.CreateDbContextAsync(cancellationToken);

        var result = await RootStateRenameMigrationVerifier.VerifyAsync(
            context,
            "chat",
            "RootState",
            "TelegramRootState",
            cancellationToken
        );

        Assert.True(result.FreshMigrationWasNoOp, "свежая база не должна меняться");
        Assert.True(result.LegacyTableWasRenamed, "старая таблица не переименована");
        Assert.True(result.RowSurvivedRename, "данные таблицы потерялись");
        Assert.True(result.RepeatedMigrationWasNoOp, "повторный запуск изменил схему");
        Assert.True(result.DownRestoredLegacyTable, "откат не вернул старое имя");
    }

    public void Dispose() => _factory.Dispose();
}
