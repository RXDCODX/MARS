using MARS.Commands.Application.Services.TekkenFrameData;
using MARS.Commands.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MARS.Commands.Tests.Commands;

public sealed class TekkenFrameDataServiceTests
{
    [Fact]
    public async Task FindsCharacterBySourceNameAliasAndMultiWordName()
    {
        var ct = TestContext.Current.CancellationToken;
        var source = new FakeFrameDataSource
        {
            Characters =
            [
                new()
                {
                    Slug = "devil-jin",
                    Name = "devil jin",
                    PageUrl = "https://o/d/j",
                },
                new()
                {
                    Slug = "jack-8",
                    Name = "jack 8",
                    PageUrl = "https://o/d/j8",
                },
                new()
                {
                    Slug = "roger-jr",
                    Name = "roger jr",
                    PageUrl = "https://o/d/rj",
                },
            ],
            Moves =
            {
                ["devil-jin"] =
                [
                    new()
                    {
                        Command = "2+3",
                        Tags = "hb pc7~16",
                        Notes = "* Heat Burst\n* Power crush 7~16",
                    },
                ],
                ["jack-8"] = [new() { Command = "1" }],
                ["roger-jr"] = [new() { Command = "1" }],
                ["miary-zo"] = [new() { Command = "1" }],
            },
        };
        var (service, _) = CreateService(source);

        Assert.Equal(
            TekkenFrameDataLookupStatus.Found,
            (await service.FindMoveAsync("devil jin 2+3", ct)).Status
        );
        var alias = await service.FindMoveAsync("dvj 2+3", ct);
        Assert.Equal(TekkenFrameDataLookupStatus.Found, alias.Status);
        Assert.Equal("devil jin", alias.Character?.Name);
        Assert.True(alias.Move?.HeatBurst);
        Assert.True(alias.Move?.PowerCrush);

        Assert.Equal(
            TekkenFrameDataLookupStatus.Found,
            (await service.FindMoveAsync("j8 1", ct)).Status
        );
        Assert.Equal(
            TekkenFrameDataLookupStatus.Found,
            (await service.FindMoveAsync("roger jr 1", ct)).Status
        );

        // "miary" есть в портированной таблице алиасов, но персонажа нет в ростере Okizeme.
        Assert.Equal(
            TekkenFrameDataLookupStatus.CharacterNotFound,
            (await service.FindMoveAsync("miary 1", ct)).Status
        );
    }

    [Fact]
    public async Task SearchesExactThenPrefixThenContainsAndNormalizesInput()
    {
        var ct = TestContext.Current.CancellationToken;
        var source = new FakeFrameDataSource
        {
            Characters =
            [
                new()
                {
                    Slug = "jin",
                    Name = "jin",
                    PageUrl = "https://o/d/jin",
                },
            ],
            Moves =
            {
                ["jin"] =
                [
                    new() { Command = "x1234" },
                    new() { Command = "12345" },
                    new() { Command = "12" },
                    new() { Command = "f,n,d,d/f+4" },
                ],
            },
        };
        var (service, _) = CreateService(source);

        var exact = await service.FindMoveAsync("jin 12", ct);
        Assert.Equal("12", exact.Move?.Command);

        var prefix = await service.FindMoveAsync("jin 1234", ct);
        Assert.Equal("12345", prefix.Move?.Command);

        var contains = await service.FindMoveAsync("jin 234", ct);
        Assert.Equal("x1234", contains.Move?.Command);

        var normalized = await service.FindMoveAsync("jin cd+4", ct);
        Assert.Equal(TekkenFrameDataLookupStatus.Found, normalized.Status);
        Assert.Equal("f,n,d,d/f+4", normalized.Move?.Command);
    }

    [Fact]
    public async Task ConvertsTagsStanceNotesDuplicatesAndVideoLink()
    {
        var ct = TestContext.Current.CancellationToken;
        var source = new FakeFrameDataSource
        {
            Characters =
            [
                new()
                {
                    Slug = "lili",
                    Name = "lili",
                    PageUrl = "https://okizeme.gg/database/lili",
                },
            ],
            Moves =
            {
                ["lili"] =
                [
                    new()
                    {
                        Command = "MCR.1",
                        Name = "Move",
                        HitLevel = "h!, t",
                        Startup = "i10",
                        Block = "+1",
                        Hit = "+2",
                        Counter = "+5",
                        Recovery = "r20",
                        Notes = "* Heat Engager\n* Low crush",
                        Tags = "he hom trn",
                        Transitions = "MCR",
                    },
                    new()
                    {
                        Command = "MCR.1",
                        Name = "Move dup",
                        Tags = "hb pc",
                        Notes = "* Power crush",
                    },
                    new() { Command = "H.2+3", Tags = "hs" },
                ],
            },
        };
        var (service, _) = CreateService(source);

        var result = await service.FindMoveAsync("lili mcr 1", ct);
        var move = result.Move;

        Assert.Equal(TekkenFrameDataLookupStatus.Found, result.Status);
        Assert.NotNull(move);
        Assert.Equal("mcr 1", move.Command);
        Assert.Equal("Move", move.Name);
        Assert.Equal("h!, t", move.HitLevel);
        Assert.Equal("i10", move.StartUpFrame);
        Assert.Equal("r20", move.Recovery);
        Assert.Equal("mcr", move.StanceCode);
        Assert.Equal("Mourning crow", move.StanceName);
        Assert.True(move.HeatEngage);
        Assert.True(move.Homing);
        Assert.True(move.Tornado);
        Assert.True(move.HeatBurst);
        Assert.True(move.PowerCrush);
        Assert.True(move.Throw);
        Assert.False(move.RequiresHeat);
        Assert.Equal("https://okizeme.gg/database/lili#MCR.1", move.VideoUrl);
        Assert.Contains("heat engager", move.Notes ?? []);
        Assert.Contains("low crush", move.Notes ?? []);
        Assert.Contains("power crush", move.Notes ?? []);
        Assert.Contains("transitions: mcr", move.Notes ?? []);

        var heat = await service.FindMoveAsync("lili h 2+3", ct);
        Assert.True(heat.Move?.HeatSmash);
        Assert.True(heat.Move?.RequiresHeat);
    }

    [Fact]
    public async Task LoadsCharacterMovesLazilyAndCachesThem()
    {
        var ct = TestContext.Current.CancellationToken;
        var source = new FakeFrameDataSource
        {
            Characters =
            [
                new()
                {
                    Slug = "jin",
                    Name = "jin",
                    PageUrl = "https://o/d/jin",
                },
            ],
            Moves = { ["jin"] = [new() { Command = "1" }] },
        };
        var (service, repository) = CreateService(source);

        var first = await service.FindMoveAsync("jin 1", ct);
        var second = await service.FindMoveAsync("jin 1", ct);

        Assert.Equal(TekkenFrameDataLookupStatus.Found, first.Status);
        Assert.Equal(TekkenFrameDataLookupStatus.Found, second.Status);
        Assert.Equal(1, source.MoveCalls["jin"]);
        Assert.NotEqual(default, repository.Roster.Single().LastSyncedAtUtc);
    }

    [Fact]
    public async Task ServesStaleMovesWhenRefreshFailsAndFailsWhenNothingCached()
    {
        var ct = TestContext.Current.CancellationToken;
        var source = new FakeFrameDataSource
        {
            Characters =
            [
                new()
                {
                    Slug = "jin",
                    Name = "jin",
                    PageUrl = "https://o/d/jin",
                },
                new()
                {
                    Slug = "king",
                    Name = "king",
                    PageUrl = "https://o/d/king",
                },
            ],
            Moves = { ["jin"] = [new() { Command = "1" }] },
        };
        var options = new TekkenFrameDataOptions
        {
            CharacterRefreshInterval = TimeSpan.FromMinutes(1),
            CacheDuration = TimeSpan.FromMinutes(5),
        };
        var (service, repository) = CreateService(source, options);
        await service.RefreshRosterAsync(ct);
        repository.Roster.Single(character => character.Slug == "jin").LastSyncedAtUtc =
            DateTimeOffset.UtcNow.AddHours(-2);
        repository.Moves["jin"] = [new TekkenMove { CharacterSlug = "jin", Command = "1" }];

        source.FailMoves = true;
        var stale = await service.FindMoveAsync("jin 1", ct);

        Assert.Equal(TekkenFrameDataLookupStatus.Found, stale.Status);
        Assert.Equal("1", stale.Move?.Command);

        var unavailable = await service.FindMoveAsync("king 1", ct);
        Assert.Equal(TekkenFrameDataLookupStatus.SourceUnavailable, unavailable.Status);
    }

    [Fact]
    public async Task RefreshRosterReplacesRosterFromSource()
    {
        var ct = TestContext.Current.CancellationToken;
        var source = new FakeFrameDataSource
        {
            Characters =
            [
                new() { Slug = "jin", Name = "jin" },
                new() { Slug = "king", Name = "king" },
            ],
        };
        var (service, repository) = CreateService(source);

        await service.RefreshRosterAsync(ct);
        Assert.Equal(
            ["jin", "king"],
            repository.Roster.Select(character => character.Slug).Order()
        );

        source.Characters = [new() { Slug = "jin", Name = "jin" }];
        await service.RefreshRosterAsync(ct);

        var only = Assert.Single(repository.Roster);
        Assert.Equal("jin", only.Slug);
    }

    private static (
        TekkenFrameDataService Service,
        InMemoryFrameDataRepository Repository
    ) CreateService(ITekkenFrameDataSource source, TekkenFrameDataOptions? options = null)
    {
        var repository = new InMemoryFrameDataRepository();
        var services = new ServiceCollection();
        services.AddSingleton<ITekkenFrameDataRepository>(repository);
        var provider = services.BuildServiceProvider();

        return (
            new TekkenFrameDataService(
                provider.GetRequiredService<IServiceScopeFactory>(),
                source,
                Options.Create(options ?? new TekkenFrameDataOptions()),
                NullLogger<TekkenFrameDataService>.Instance
            ),
            repository
        );
    }

    private sealed class FakeFrameDataSource : ITekkenFrameDataSource
    {
        public List<TekkenFrameSourceCharacter> Characters { get; set; } = [];
        public Dictionary<string, List<TekkenFrameSourceMove>> Moves { get; } =
            new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, int> MoveCalls { get; } = new(StringComparer.OrdinalIgnoreCase);
        public bool FailMoves { get; set; }

        public Task<IReadOnlyList<TekkenFrameSourceCharacter>> GetCharactersAsync(
            CancellationToken cancellationToken
        ) => Task.FromResult<IReadOnlyList<TekkenFrameSourceCharacter>>(Characters);

        public Task<IReadOnlyList<TekkenFrameSourceMove>> GetMovesAsync(
            string slug,
            CancellationToken cancellationToken
        )
        {
            MoveCalls[slug] = MoveCalls.GetValueOrDefault(slug) + 1;

            if (FailMoves)
            {
                throw new HttpRequestException("Okizeme unavailable");
            }

            return Task.FromResult<IReadOnlyList<TekkenFrameSourceMove>>(
                Moves.GetValueOrDefault(slug) ?? []
            );
        }
    }

    private sealed class InMemoryFrameDataRepository : ITekkenFrameDataRepository
    {
        public List<TekkenCharacter> Roster { get; } = [];
        public Dictionary<string, List<TekkenMove>> Moves { get; } =
            new(StringComparer.OrdinalIgnoreCase);

        public Task<IReadOnlyList<TekkenCharacter>> GetRosterAsync(
            CancellationToken cancellationToken
        ) => Task.FromResult<IReadOnlyList<TekkenCharacter>>(Roster.ToList());

        public Task<IReadOnlyList<TekkenMove>> GetMovesAsync(
            string characterSlug,
            CancellationToken cancellationToken
        ) =>
            Task.FromResult<IReadOnlyList<TekkenMove>>(
                Moves.GetValueOrDefault(characterSlug)?.ToList() ?? []
            );

        public Task ReplaceRosterAsync(
            IReadOnlyList<TekkenCharacter> characters,
            CancellationToken cancellationToken
        )
        {
            var existing = Roster.ToDictionary(
                character => character.Slug,
                StringComparer.OrdinalIgnoreCase
            );
            Roster.Clear();

            foreach (var incoming in characters)
            {
                if (!existing.TryGetValue(incoming.Slug, out var current))
                {
                    current = incoming;
                    current.LastSyncedAtUtc = default;
                    Moves[incoming.Slug] = [];
                }

                current.Name = incoming.Name;
                current.PageUrl = incoming.PageUrl;
                current.ImageUrl = incoming.ImageUrl;
                Roster.Add(current);
            }

            foreach (
                var removed in existing.Keys.Except(
                    Roster.Select(character => character.Slug),
                    StringComparer.OrdinalIgnoreCase
                )
            )
            {
                Moves.Remove(removed);
            }

            return Task.CompletedTask;
        }

        public Task ReplaceMovesAsync(
            string characterSlug,
            IReadOnlyList<TekkenMove> moves,
            DateTimeOffset syncedAtUtc,
            CancellationToken cancellationToken
        )
        {
            Moves[characterSlug] = [.. moves];
            var character = Roster.FirstOrDefault(item => item.Slug == characterSlug);

            if (character is not null)
            {
                character.LastSyncedAtUtc = syncedAtUtc;
            }

            return Task.CompletedTask;
        }
    }
}
