using Microsoft.EntityFrameworkCore;

namespace MARS.WaifuGacha.Tests.Migrations;

/// <summary>
/// Largo не биологическая жаба, а гость из Dota 2, поэтому появляется только
/// миграцией: картинка лежит в random-memes по пути из <c>ThumbnailUrl</c>.
/// </summary>
public sealed class AddLargoFrogMigrationTests : IDisposable
{
    private readonly WaifuTestDbContextFactory _factory = new();

    [Fact]
    public async Task MigrationSeedsLargoFrog()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var context = await _factory.CreateDbContextAsync(cancellationToken);

        var largo = await context
            .Frogs.AsNoTracking()
            .SingleOrDefaultAsync(f => f.CommonName == "Largo", cancellationToken);

        Assert.NotNull(largo);
        Assert.Equal("Ларго", largo.RussianName);
        Assert.Equal("/frogs/largo.jpg", largo.ThumbnailUrl);
        Assert.Equal(0, largo.OrderCount);
    }

    public void Dispose() => _factory.Dispose();
}
