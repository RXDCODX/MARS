using MARS.SoundRequest.Tests.Grpc;
using MARS.TestKit.Postgres;

namespace MARS.SoundRequest.Tests.Migrations;

/// <summary>
/// v0.0.3 переименовала <c>media.RootState</c> в <c>media.SoundRequestRootState</c>
/// правкой уже применённых миграций, поэтому существующие базы остались со старой
/// таблицей, а история миграций считала схему актуальной.
/// </summary>
public sealed class RootStateRenameMigrationTests : IDisposable
{
    private readonly TestDbContextFactory _factory = new();

    [Fact]
    public async Task LegacyRootStateTableIsRenamedIdempotently()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var context = await _factory.CreateDbContextAsync(cancellationToken);

        var result = await RootStateRenameMigrationVerifier.VerifyAsync(
            context,
            "media",
            "RootState",
            "SoundRequestRootState",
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
