using Microsoft.EntityFrameworkCore;

namespace MARS.WaifuGacha.Tests.Migrations;

/// <summary>
/// Строка 22052 приехала из легаси-дампа с названием фильма вместо основного
/// TV-сезона; миграция исправляет только это значение.
/// </summary>
public sealed class FixHachikujiAnimeTitleMigrationTests : IDisposable
{
    private readonly WaifuTestDbContextFactory _factory = new();

    [Fact]
    public async Task MigrationFixesHachikujiAnimeTitle()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var context = await _factory.CreateDbContextAsync(cancellationToken);

        var waifu = await context
            .Waifus.AsNoTracking()
            .SingleOrDefaultAsync(w => w.ShikiId == "22052", cancellationToken);

        Assert.NotNull(waifu);
        Assert.Equal("Истории монстров", waifu.Anime);
    }

    public void Dispose() => _factory.Dispose();
}
