using MARS.Commands.Application.Services.TekkenFrameData;
using MARS.Commands.Domain.Entities;
using MARS.Commands.Infrastructure.Postgres.Repositories;

namespace MARS.Commands.Tests.Commands;

public sealed class TekkenFrameDataRepositoryTests : IDisposable
{
    private readonly CommandsTestDbContextFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task RosterAndMovesRoundTripAndStaleCharactersAreRemoved()
    {
        var ct = TestContext.Current.CancellationToken;
        await using (var db = await _factory.CreateDbContextAsync(ct))
        {
            var repository = new TekkenFrameDataRepository(db);
            var syncedAt = new DateTimeOffset(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);

            await repository.ReplaceRosterAsync(
                [
                    new TekkenCharacter
                    {
                        Slug = "devil-jin",
                        Name = "devil jin",
                        PageUrl = "https://okizeme.gg/database/devil-jin",
                        ImageUrl = "https://okizeme.gg/assets/images/devil-jin-portrait.png",
                    },
                    new TekkenCharacter
                    {
                        Slug = "jin",
                        Name = "jin",
                        PageUrl = "https://okizeme.gg/database/jin",
                    },
                ],
                ct
            );

            await repository.ReplaceMovesAsync(
                "devil-jin",
                [
                    new TekkenMove
                    {
                        CharacterSlug = "devil-jin",
                        Command = "2+3",
                        Name = "Heat Burst",
                        HitLevel = "m",
                        StartUpFrame = "i16",
                        BlockFrame = "+1",
                        Notes = ["heat burst", "power crush"],
                        HeatBurst = true,
                        PowerCrush = true,
                        VideoUrl = "https://okizeme.gg/database/devil-jin#2%2B3",
                    },
                ],
                syncedAt,
                ct
            );

            var roster = await repository.GetRosterAsync(ct);
            var devilJin = Assert.Single(roster, character => character.Slug == "devil-jin");
            Assert.Equal("devil jin", devilJin.Name);
            Assert.Equal(syncedAt, devilJin.LastSyncedAtUtc);
            Assert.Equal(2, roster.Count);

            var moves = await repository.GetMovesAsync("devil-jin", ct);
            var move = Assert.Single(moves);
            Assert.Equal("2+3", move.Command);
            Assert.True(move.HeatBurst);
            Assert.True(move.PowerCrush);
            Assert.Equal(["heat burst", "power crush"], move.Notes ?? []);

            var seededAliases = await repository.GetAliasesAsync(ct);
            Assert.Contains(seededAliases, alias => alias.Alias == "dj");

            await repository.ReplaceAliasesAsync("jin", ["j", "kazama"], ct);
            Assert.Equal(
                ["j", "kazama"],
                (await repository.GetAliasesAsync(ct))
                    .Where(alias => alias.CharacterSlug == "jin")
                    .Select(alias => alias.Alias)
                    .Order()
            );

            await repository.SaveImageAsync(
                new TekkenCharacterImage
                {
                    CharacterSlug = "devil-jin",
                    Bytes = [7, 8, 9],
                    ContentType = "image/png",
                    SourceUrl = "https://okizeme.gg/assets/images/devil-jin-portrait.png",
                    ETag = "\"etag\"",
                    UpdatedAtUtc = syncedAt,
                },
                ct
            );
            var savedImage = await repository.GetImageAsync("devil-jin", ct);
            Assert.NotNull(savedImage);
            Assert.Equal(new byte[] { 7, 8, 9 }, savedImage.Bytes);

            await repository.ReplaceRosterAsync(
                [
                    new TekkenCharacter
                    {
                        Slug = "devil-jin",
                        Name = "Devil Jin",
                        PageUrl = "https://okizeme.gg/database/devil-jin",
                    },
                ],
                ct
            );

            roster = await repository.GetRosterAsync(ct);
            var only = Assert.Single(roster);
            Assert.Equal(syncedAt, only.LastSyncedAtUtc);
            Assert.Empty(await repository.GetMovesAsync("jin", ct));
            Assert.Single(await repository.GetMovesAsync("devil-jin", ct));
            Assert.All(
                await repository.GetAliasesAsync(ct),
                alias => Assert.Equal("devil-jin", alias.CharacterSlug)
            );

            await repository.ReplaceMovesAsync(
                "devil-jin",
                [
                    new TekkenMove
                    {
                        CharacterSlug = "devil-jin",
                        Command = "2+3",
                        BlockFrame = "+2",
                        HeatBurst = true,
                    },
                ],
                syncedAt.AddHours(1),
                ct
            );
            var replaced = Assert.Single(await repository.GetMovesAsync("devil-jin", ct));
            Assert.Equal("+2", replaced.BlockFrame);
            Assert.Equal(
                syncedAt.AddHours(1),
                (await repository.GetRosterAsync(ct)).Single().LastSyncedAtUtc
            );

            await repository.ReplaceMovesAsync("devil-jin", [], syncedAt.AddHours(2), ct);
            Assert.Empty(await repository.GetMovesAsync("devil-jin", ct));
        }
    }
}
