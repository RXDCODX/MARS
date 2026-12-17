using MARS.Commands.Application.Services.TekkenFrameData;
using MARS.Commands.Domain.Entities;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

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
        var (service, repository) = CreateService(source);
        repository.Aliases.AddRange([
            new TekkenCharacterAlias { CharacterSlug = "devil-jin", Alias = "dvj" },
            new TekkenCharacterAlias { CharacterSlug = "devil-jin", Alias = "dj" },
            new TekkenCharacterAlias { CharacterSlug = "jack-8", Alias = "j8" },
        ]);

        Assert.Equal(
            TekkenFrameDataLookupStatus.Found,
            (await service.FindMoveAsync("devil jin 2+3", ct)).Status
        );
        var alias = await service.FindMoveAsync("dvj 2+3", ct);
        Assert.Equal(TekkenFrameDataLookupStatus.Found, alias.Status);
        Assert.Equal("Devil Jin", alias.Character?.Name);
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
            Metadata = new TekkenFrameMetadata
            {
                Stances =
                {
                    ["lili"] =
                    [
                        new TekkenStanceDefinition { Abbr = "MCR", Name = "Mourning Crow" },
                    ],
                },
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
        Assert.Equal("mcr", move.StanceCode?.ToLowerInvariant());
        Assert.Equal("Mourning Crow", move.StanceName);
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
    public async Task SearchAliasesImagesAndLazyCacheWorkEndToEnd()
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
                    PageUrl = "https://o/d/lili",
                    ImageUrl = "https://okizeme.gg/assets/images/lili-portrait.png",
                },
                new()
                {
                    Slug = "jin",
                    Name = "jin",
                    PageUrl = "https://o/d/jin",
                    ImageUrl = "https://okizeme.gg/assets/images/jin-portrait.png",
                },
            ],
            Moves =
            {
                ["lili"] = [new() { Command = "12" }, new() { Command = "1234" }],
                ["jin"] = [new() { Command = "1" }],
            },
            Metadata = new TekkenFrameMetadata
            {
                DisplayNames = { ["lili"] = "Lili", ["jin"] = "Jin Kazama" },
            },
            Images =
            {
                ["https://okizeme.gg/assets/images/lili-portrait.png"] = new()
                {
                    Bytes = [1, 2, 3],
                    ContentType = "image/png",
                },
                ["https://okizeme.gg/assets/images/jin-portrait.png"] = new()
                {
                    Bytes = [4, 5],
                    ContentType = "image/png",
                },
            },
        };
        var (service, repository) = CreateService(source);

        await service.RefreshRosterAsync(ct);
        Assert.Equal(2, repository.Images.Count);
        Assert.Equal(
            "Jin Kazama",
            (await service.GetCharactersAsync(ct)).Single(c => c.Slug == "jin").Name
        );

        var added = await service.AddAliasAsync("lili", "lil", ct);
        Assert.Equal(["lil"], added);
        var liliMatch = await service.GetCharacterAsync("lili", ct);
        Assert.NotNull(liliMatch);
        Assert.Contains("lil", liliMatch.Aliases);

        var duplicate = await Assert.ThrowsAsync<ArgumentException>(() =>
            service.AddAliasAsync("jin", "lil", ct)
        );
        Assert.Contains("занят", duplicate.Message);

        var foundByAlias = await service.FindMoveAsync("lil 12", ct);
        Assert.Equal(TekkenFrameDataLookupStatus.Found, foundByAlias.Status);
        Assert.Equal("Lili", foundByAlias.Character?.Name);

        var globalSearch = await service.SearchAsync("123", 100, 0, ct);
        Assert.True(globalSearch.Total >= 1);
        Assert.Contains(globalSearch.Items, item => item.Move.Command == "1234");

        var image = await service.GetCharacterImageAsync("lili", ct);
        Assert.NotNull(image);
        Assert.Equal(new byte[] { 1, 2, 3 }, image.Bytes);

        var removed = await service.RemoveAliasAsync("lili", "lil", ct);
        Assert.Empty(removed);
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

    [Fact]
    public async Task RefreshRosterAndAliasesLogBusinessActivity()
    {
        var ct = TestContext.Current.CancellationToken;
        var source = new FakeFrameDataSource
        {
            Characters = [new() { Slug = "jin", Name = "jin" }],
        };
        var activity = new Mock<IBusinessActivityLogger>();
        var (service, _) = CreateService(source, activity: activity.Object);

        await service.RefreshRosterAsync(ct);
        await service.AddAliasAsync("jin", "j", ct);
        await service.RemoveAliasAsync("jin", "j", ct);

        activity.Verify(log =>
            log.Log(
                It.Is<BusinessActivity>(entry =>
                    entry.Category == "tekken-framedata"
                    && entry.Action == "roster-synced"
                    && entry.Outcome == BusinessActivityOutcome.Succeeded
                )
            )
        );
        activity.Verify(log =>
            log.Log(
                It.Is<BusinessActivity>(entry =>
                    entry.Category == "tekken-framedata" && entry.Action == "alias-added"
                )
            )
        );
        activity.Verify(log =>
            log.Log(
                It.Is<BusinessActivity>(entry =>
                    entry.Category == "tekken-framedata" && entry.Action == "alias-removed"
                )
            )
        );
    }

    private static (
        TekkenFrameDataService Service,
        InMemoryFrameDataRepository Repository
    ) CreateService(
        ITekkenFrameDataSource source,
        TekkenFrameDataOptions? options = null,
        IBusinessActivityLogger? activity = null
    )
    {
        var repository = new InMemoryFrameDataRepository();
        var services = new ServiceCollection();
        services.AddSingleton<ITekkenFrameDataRepository>(repository);
        var provider = services.BuildServiceProvider();

        return (
            new TekkenFrameDataService(
                provider.GetRequiredService<IServiceScopeFactory>(),
                source,
                new InMemoryRedisCache(),
                Options.Create(options ?? new TekkenFrameDataOptions()),
                Options.Create(new TekkenRedisOptions()),
                activity ?? Mock.Of<IBusinessActivityLogger>(),
                NullLogger<TekkenFrameDataService>.Instance
            ),
            repository
        );
    }

    private sealed class InMemoryRedisCache : ITekkenRedisCache
    {
        private readonly Dictionary<string, byte[]> _bytes = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _strings = new(StringComparer.Ordinal);

        public Task<string?> GetStringAsync(string key, CancellationToken cancellationToken) =>
            Task.FromResult(_strings.GetValueOrDefault(key));

        public Task SetStringAsync(
            string key,
            string value,
            TimeSpan ttl,
            CancellationToken cancellationToken
        )
        {
            _strings[key] = value;
            return Task.CompletedTask;
        }

        public Task<byte[]?> GetBytesAsync(string key, CancellationToken cancellationToken) =>
            Task.FromResult(_bytes.TryGetValue(key, out var value) ? value : null);

        public Task SetBytesAsync(
            string key,
            byte[] value,
            TimeSpan ttl,
            CancellationToken cancellationToken
        )
        {
            _bytes[key] = value;
            return Task.CompletedTask;
        }

        public Task RemoveAsync(string key, CancellationToken cancellationToken)
        {
            _bytes.Remove(key);
            _strings.Remove(key);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeFrameDataSource : ITekkenFrameDataSource
    {
        public List<TekkenFrameSourceCharacter> Characters { get; set; } = [];
        public Dictionary<string, List<TekkenFrameSourceMove>> Moves { get; } =
            new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, int> MoveCalls { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, TekkenFrameSourceImage> Images { get; } =
            new(StringComparer.OrdinalIgnoreCase);
        public TekkenFrameMetadata Metadata { get; set; } = new();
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

        public Task<TekkenFrameMetadata> GetMetadataAsync(
            IReadOnlyCollection<string> rosterSlugs,
            CancellationToken cancellationToken
        ) => Task.FromResult(Metadata);

        public Task<TekkenFrameSourceImage?> GetImageAsync(
            string imageUrl,
            CancellationToken cancellationToken
        ) => Task.FromResult(Images.GetValueOrDefault(imageUrl));
    }

    private sealed class InMemoryFrameDataRepository : ITekkenFrameDataRepository
    {
        public List<TekkenCharacter> Roster { get; } = [];
        public Dictionary<string, List<TekkenMove>> Moves { get; } =
            new(StringComparer.OrdinalIgnoreCase);
        public List<TekkenCharacterAlias> Aliases { get; } = [];
        public Dictionary<string, TekkenCharacterImage> Images { get; } =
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

        public Task<IReadOnlyDictionary<string, int>> GetMoveCountsAsync(
            CancellationToken cancellationToken
        ) =>
            Task.FromResult<IReadOnlyDictionary<string, int>>(
                Moves.ToDictionary(pair => pair.Key, pair => pair.Value.Count)
            );

        public Task<IReadOnlyList<TekkenCharacterAlias>> GetAliasesAsync(
            CancellationToken cancellationToken
        ) =>
            Task.FromResult<IReadOnlyList<TekkenCharacterAlias>>(
                Aliases
                    .Select(alias => new TekkenCharacterAlias
                    {
                        CharacterSlug = alias.CharacterSlug,
                        Alias = alias.Alias,
                    })
                    .ToList()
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

        public Task ReplaceAliasesAsync(
            string characterSlug,
            IReadOnlyList<string> aliases,
            CancellationToken cancellationToken
        )
        {
            Aliases.RemoveAll(alias => alias.CharacterSlug == characterSlug);

            foreach (var alias in aliases.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                Aliases.Add(
                    new TekkenCharacterAlias { CharacterSlug = characterSlug, Alias = alias }
                );
            }

            return Task.CompletedTask;
        }

        public Task<IReadOnlyDictionary<string, string>> GetImageSourceUrlsAsync(
            CancellationToken cancellationToken
        ) =>
            Task.FromResult<IReadOnlyDictionary<string, string>>(
                Images.ToDictionary(pair => pair.Key, pair => pair.Value.SourceUrl)
            );

        public Task<TekkenCharacterImage?> GetImageAsync(
            string characterSlug,
            CancellationToken cancellationToken
        ) => Task.FromResult(Images.TryGetValue(characterSlug, out var image) ? image : null);

        public Task SaveImageAsync(TekkenCharacterImage image, CancellationToken cancellationToken)
        {
            Images[image.CharacterSlug] = image;
            return Task.CompletedTask;
        }
    }
}
