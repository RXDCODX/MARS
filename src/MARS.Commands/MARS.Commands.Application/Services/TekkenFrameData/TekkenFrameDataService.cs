using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using MARS.Commands.Domain.Entities;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.Commands.Application.Services.TekkenFrameData;

/// <summary>
/// Ищет удары и отдаёт данные для UI по синхронизированной фреймдате.
/// Список персонажей и мувлист лениво догружаются из Okizeme по персонажу,
/// хранятся в PostgreSQL, а поверх БД лежит короткий снимок в памяти.
/// </summary>
public sealed class TekkenFrameDataService(
    IServiceScopeFactory scopeFactory,
    ITekkenFrameDataSource source,
    ITekkenRedisCache redisCache,
    IOptions<TekkenFrameDataOptions> options,
    IOptions<TekkenRedisOptions> redisOptions,
    IBusinessActivityLogger businessActivity,
    ILogger<TekkenFrameDataService> logger
) : ITekkenFrameDataService
{
    private const int SearchDefaultLimit = 100;
    private const int SearchMaxLimit = 200;

    private readonly SemaphoreSlim _rosterLock = new(1, 1);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _characterLocks = new(
        StringComparer.OrdinalIgnoreCase
    );
    private readonly object _cacheGate = new();
    private RosterCache? _rosterCache;
    private AliasesCache? _aliasesCache;
    private readonly Dictionary<string, MovesCache> _movesCache = new(
        StringComparer.OrdinalIgnoreCase
    );

    public async Task<TekkenFrameDataLookupResult> FindMoveAsync(
        string query,
        CancellationToken cancellationToken
    )
    {
        var tokens = query.Split(
            (char[]?)null,
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
        );

        if (tokens.Length < 2)
        {
            return new TekkenFrameDataLookupResult
            {
                Status = TekkenFrameDataLookupStatus.BadArguments,
            };
        }

        IReadOnlyList<TekkenCharacter> roster;
        AliasesCache aliases;

        try
        {
            roster = await GetRosterWithBootstrapAsync(cancellationToken);
            aliases = await GetAliasesDataAsync(cancellationToken);
        }
        catch (Exception ex) when (!IsCancellation(ex, cancellationToken))
        {
            logger.LogWarning(ex, "Не удалось получить список персонажей Tekken 8");
            return new TekkenFrameDataLookupResult
            {
                Status = TekkenFrameDataLookupStatus.SourceUnavailable,
            };
        }

        if (
            !TryResolveCharacter(
                roster,
                aliases.Index,
                tokens,
                allowEmptyMove: false,
                out var character,
                out var moveQuery
            )
        )
        {
            return new TekkenFrameDataLookupResult
            {
                Status = TekkenFrameDataLookupStatus.CharacterNotFound,
            };
        }

        IReadOnlyList<TekkenMove>? moves;

        try
        {
            moves = await GetMovesAsync(character!, cancellationToken);
        }
        catch (Exception ex) when (!IsCancellation(ex, cancellationToken))
        {
            logger.LogWarning(
                ex,
                "Не удалось получить мувлист Tekken 8 для {CharacterSlug}",
                character!.Slug
            );
            return new TekkenFrameDataLookupResult
            {
                Status = TekkenFrameDataLookupStatus.SourceUnavailable,
            };
        }

        if (moves is null)
        {
            return new TekkenFrameDataLookupResult
            {
                Status = TekkenFrameDataLookupStatus.SourceUnavailable,
                Character = character,
            };
        }

        var normalizedQuery = TekkenAliases.ReplaceCommandCharacters(moveQuery);
        var move = normalizedQuery.Length == 0 ? null : FindMove(moves, normalizedQuery);

        return move is null
            ? new TekkenFrameDataLookupResult
            {
                Status = TekkenFrameDataLookupStatus.MoveNotFound,
                Character = character,
            }
            : new TekkenFrameDataLookupResult
            {
                Status = TekkenFrameDataLookupStatus.Found,
                Character = character,
                Move = move,
            };
    }

    public async Task RefreshRosterAsync(CancellationToken cancellationToken)
    {
        await _rosterLock.WaitAsync(cancellationToken);

        try
        {
            try
            {
                var sourceCharacters = await source.GetCharactersAsync(cancellationToken);
                var rosterSlugs = sourceCharacters
                    .Select(character => character.Slug.Trim().ToLowerInvariant())
                    .Where(slug => slug.Length > 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                TekkenFrameMetadata metadata;

                try
                {
                    metadata = await source.GetMetadataAsync(rosterSlugs, cancellationToken);
                }
                catch (Exception ex) when (!IsCancellation(ex, cancellationToken))
                {
                    logger.LogWarning(ex, "Не удалось загрузить метаданные Okizeme");
                    metadata = new TekkenFrameMetadata();
                }

                var incoming = sourceCharacters
                    .Select(character =>
                        TekkenFrameDataConverter.ToCharacter(
                            character,
                            metadata.DisplayNames.GetValueOrDefault(character.Slug)
                        )
                    )
                    .Where(character => character.Slug.Length > 0)
                    .GroupBy(character => character.Slug, StringComparer.OrdinalIgnoreCase)
                    .Select(group => group.First())
                    .ToList();

                IReadOnlyList<TekkenCharacter> roster;

                using (var scope = scopeFactory.CreateScope())
                {
                    var repository =
                        scope.ServiceProvider.GetRequiredService<ITekkenFrameDataRepository>();
                    await repository.ReplaceRosterAsync(incoming, cancellationToken);
                    roster = await repository.GetRosterAsync(cancellationToken);

                    try
                    {
                        await SyncImagesAsync(repository, roster, cancellationToken);
                    }
                    catch (Exception ex) when (!IsCancellation(ex, cancellationToken))
                    {
                        logger.LogWarning(ex, "Не удалось синхронизировать изображения персонажей");
                    }
                }

                lock (_cacheGate)
                {
                    _rosterCache = new RosterCache(roster, DateTimeOffset.UtcNow);
                    _aliasesCache = null;
                    _movesCache.Clear();
                }

                businessActivity.Log(
                    new BusinessActivity
                    {
                        Category = "tekken-framedata",
                        Action = "roster-synced",
                        Outcome = BusinessActivityOutcome.Succeeded,
                        ActorType = "system",
                        SubjectType = "roster",
                        SubjectId = "tekken8",
                        Summary = $"список персонажей Tekken 8 обновлён: {roster.Count}",
                        Metadata = new Dictionary<string, string?>
                        {
                            ["characters"] = roster.Count.ToString(),
                        },
                    }
                );
            }
            catch (Exception ex) when (!IsCancellation(ex, cancellationToken))
            {
                businessActivity.Log(
                    new BusinessActivity
                    {
                        Category = "tekken-framedata",
                        Action = "roster-synced",
                        Outcome = BusinessActivityOutcome.Failed,
                        ActorType = "system",
                        SubjectType = "roster",
                        SubjectId = "tekken8",
                        Summary = "не удалось обновить список персонажей Tekken 8",
                        Level = BusinessActivityLevel.Error,
                    },
                    ex
                );
                throw;
            }
        }
        finally
        {
            _rosterLock.Release();
        }
    }

    public async Task<IReadOnlyList<TekkenCharacterSummaryDto>> GetCharactersAsync(
        CancellationToken cancellationToken
    )
    {
        var roster = await GetRosterWithBootstrapAsync(cancellationToken);
        var aliases = await GetAliasesDataAsync(cancellationToken);
        IReadOnlyDictionary<string, int> moveCounts;
        IReadOnlyDictionary<string, string> imageSources;

        using (var scope = scopeFactory.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<ITekkenFrameDataRepository>();
            moveCounts = await repository.GetMoveCountsAsync(cancellationToken);
            imageSources = await repository.GetImageSourceUrlsAsync(cancellationToken);
        }

        return
        [
            .. roster.Select(character => new TekkenCharacterSummaryDto
            {
                Slug = character.Slug,
                Name = character.Name,
                Aliases = [.. aliases.BySlug.GetValueOrDefault(character.Slug) ?? []],
                MoveCount = moveCounts.GetValueOrDefault(character.Slug),
                HasImage = imageSources.ContainsKey(character.Slug),
                ImageUrl = ImageEndpoint(character.Slug),
            }),
        ];
    }

    public async Task<TekkenCharacterDetailDto?> GetCharacterAsync(
        string slug,
        CancellationToken cancellationToken
    )
    {
        var normalizedSlug = slug.Trim().ToLowerInvariant();
        var roster = await GetRosterWithBootstrapAsync(cancellationToken);
        var character = roster.FirstOrDefault(item =>
            item.Slug.Equals(normalizedSlug, StringComparison.OrdinalIgnoreCase)
        );

        if (character is null)
        {
            return null;
        }

        var moves = await GetMovesAsync(character, cancellationToken) ?? [];
        var aliases = await GetAliasesDataAsync(cancellationToken);
        bool hasImage;

        using (var scope = scopeFactory.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<ITekkenFrameDataRepository>();
            var imageSources = await repository.GetImageSourceUrlsAsync(cancellationToken);
            hasImage = imageSources.ContainsKey(character.Slug);
        }

        return new TekkenCharacterDetailDto
        {
            Slug = character.Slug,
            Name = character.Name,
            Aliases = [.. aliases.BySlug.GetValueOrDefault(character.Slug) ?? []],
            HasImage = hasImage,
            ImageUrl = ImageEndpoint(character.Slug),
            Moves = [.. moves.Select(ToMoveDto)],
        };
    }

    public async Task<TekkenSearchResponseDto> SearchAsync(
        string query,
        int limit,
        int offset,
        CancellationToken cancellationToken
    )
    {
        query = query?.Trim() ?? string.Empty;
        var effectiveLimit = limit <= 0 ? SearchDefaultLimit : Math.Min(limit, SearchMaxLimit);
        var effectiveOffset = Math.Max(offset, 0);
        var response = new TekkenSearchResponseDto
        {
            Query = query,
            Limit = effectiveLimit,
            Offset = effectiveOffset,
        };

        if (query.Length == 0)
        {
            return response;
        }

        var tokens = query.Split(
            (char[]?)null,
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
        );
        var roster = await GetRosterWithBootstrapAsync(cancellationToken);
        var aliases = await GetAliasesDataAsync(cancellationToken);
        TekkenCharacter? matchedCharacter = null;
        string normalizedMoveQuery;

        if (
            tokens.Length > 0
            && TryResolveCharacter(
                roster,
                aliases.Index,
                tokens,
                allowEmptyMove: true,
                out var resolved,
                out var remaining
            )
        )
        {
            matchedCharacter = resolved;
            normalizedMoveQuery = TekkenAliases.ReplaceCommandCharacters(remaining);
        }
        else
        {
            normalizedMoveQuery = TekkenAliases.ReplaceCommandCharacters(query);
        }

        var results = new List<(int Rank, TekkenCharacter Character, TekkenMove Move)>();

        if (matchedCharacter is not null)
        {
            response.CharacterSlug = matchedCharacter.Slug;
            response.CharacterName = matchedCharacter.Name;
            var moves = await GetMovesAsync(matchedCharacter, cancellationToken) ?? [];

            foreach (var move in moves)
            {
                var rank =
                    normalizedMoveQuery.Length == 0 ? 3 : MatchRank(move, normalizedMoveQuery);

                if (rank >= 0)
                {
                    results.Add((rank, matchedCharacter, move));
                }
            }
        }
        else
        {
            if (normalizedMoveQuery.Length == 0)
            {
                return response;
            }

            var gate = new SemaphoreSlim(4, 4);

            try
            {
                var tasks = roster.Select(async character =>
                {
                    await gate.WaitAsync(cancellationToken);

                    try
                    {
                        var moves = await GetMovesAsync(character, cancellationToken) ?? [];
                        return (Character: character, Moves: moves);
                    }
                    catch (Exception ex) when (!IsCancellation(ex, cancellationToken))
                    {
                        logger.LogWarning(
                            ex,
                            "Поиск пропустил персонажа {CharacterSlug}: не удалось получить мувы",
                            character.Slug
                        );
                        return (Character: character, Moves: (IReadOnlyList<TekkenMove>)[]);
                    }
                    finally
                    {
                        gate.Release();
                    }
                });

                var all = await Task.WhenAll(tasks);

                foreach (var (character, moves) in all)
                {
                    foreach (var move in moves)
                    {
                        var rank = MatchRank(move, normalizedMoveQuery);

                        if (rank >= 0)
                        {
                            results.Add((rank, character, move));
                        }
                    }
                }
            }
            finally
            {
                gate.Dispose();
            }
        }

        var ordered = results
            .OrderBy(item => item.Rank)
            .ThenBy(item => item.Character.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Move.Command, StringComparer.Ordinal)
            .ToList();
        response.Total = ordered.Count;
        response.Items =
        [
            .. ordered
                .Skip(effectiveOffset)
                .Take(effectiveLimit)
                .Select(item => new TekkenSearchItemDto
                {
                    CharacterSlug = item.Character.Slug,
                    CharacterName = item.Character.Name,
                    Move = ToMoveDto(item.Move),
                }),
        ];

        return response;
    }

    public async Task<IReadOnlyList<string>> AddAliasAsync(
        string slug,
        string alias,
        CancellationToken cancellationToken
    )
    {
        var roster = await GetRosterWithBootstrapAsync(cancellationToken);
        var character =
            FindCharacter(roster, slug)
            ?? throw new ArgumentException($"Персонаж '{slug}' не найден.", nameof(slug));
        var normalizedAlias = TekkenAliases.NormalizeName(alias ?? string.Empty);

        if (normalizedAlias.Length == 0)
        {
            throw new ArgumentException("Алиас не может быть пустым.", nameof(alias));
        }

        if (normalizedAlias.Length > 64)
        {
            throw new ArgumentException("Алиас не должен быть длиннее 64 символов.", nameof(alias));
        }

        var aliases = await GetAliasesDataAsync(cancellationToken);

        if (aliases.Index.TryGetValue(normalizedAlias, out var ownerSlug))
        {
            var existing = FindCharacter(roster, ownerSlug);

            if (ownerSlug.Equals(character.Slug, StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException(
                    $"Алиас '{normalizedAlias}' уже есть у персонажа {existing?.Name ?? ownerSlug}.",
                    nameof(alias)
                );
            }

            throw new ArgumentException(
                $"Алиас '{normalizedAlias}' уже занят персонажем {existing?.Name ?? ownerSlug}.",
                nameof(alias)
            );
        }

        var updated = (aliases.BySlug.GetValueOrDefault(character.Slug) ?? [])
            .Append(normalizedAlias)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();

        using (var scope = scopeFactory.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<ITekkenFrameDataRepository>();
            await repository.ReplaceAliasesAsync(character.Slug, updated, cancellationToken);
        }

        InvalidateAliasesCache();
        logger.LogInformation(
            "Добавлен алиас {Alias} для персонажа {CharacterSlug}",
            normalizedAlias,
            character.Slug
        );
        businessActivity.Log(
            new BusinessActivity
            {
                Category = "tekken-framedata",
                Action = "alias-added",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "admin",
                SubjectType = "character",
                SubjectId = character.Slug,
                Summary = $"добавлен алиас персонажа {character.Name}",
            }
        );
        return updated;
    }

    public async Task<IReadOnlyList<string>> RemoveAliasAsync(
        string slug,
        string alias,
        CancellationToken cancellationToken
    )
    {
        var roster = await GetRosterWithBootstrapAsync(cancellationToken);
        var character =
            FindCharacter(roster, slug)
            ?? throw new ArgumentException($"Персонаж '{slug}' не найден.", nameof(slug));
        var normalizedAlias = TekkenAliases.NormalizeName(alias ?? string.Empty);
        var aliases = await GetAliasesDataAsync(cancellationToken);
        var current = aliases.BySlug.GetValueOrDefault(character.Slug) ?? [];

        if (!current.Contains(normalizedAlias, StringComparer.OrdinalIgnoreCase))
        {
            throw new ArgumentException($"Алиас '{alias}' не найден у персонажа.", nameof(alias));
        }

        var updated = current
            .Where(item => !item.Equals(normalizedAlias, StringComparison.OrdinalIgnoreCase))
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();

        using (var scope = scopeFactory.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<ITekkenFrameDataRepository>();
            await repository.ReplaceAliasesAsync(character.Slug, updated, cancellationToken);
        }

        InvalidateAliasesCache();
        logger.LogInformation(
            "Удалён алиас {Alias} у персонажа {CharacterSlug}",
            normalizedAlias,
            character.Slug
        );
        businessActivity.Log(
            new BusinessActivity
            {
                Category = "tekken-framedata",
                Action = "alias-removed",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "admin",
                SubjectType = "character",
                SubjectId = character.Slug,
                Summary = $"удалён алиас персонажа {character.Name}",
            }
        );
        return updated;
    }

    public async Task<TekkenCharacterImageData?> GetCharacterImageAsync(
        string slug,
        CancellationToken cancellationToken
    )
    {
        var normalizedSlug = slug.Trim().ToLowerInvariant();
        var roster = await GetRosterAsync(cancellationToken);
        var character = FindCharacter(roster, normalizedSlug);

        if (character is null)
        {
            return null;
        }

        var cacheKey = ImageCacheKey(character.Slug);
        var cached = await redisCache.GetBytesAsync(cacheKey, cancellationToken);

        if (cached is not null && DecodeImageData(cached) is { } cachedImage)
        {
            return cachedImage;
        }

        TekkenCharacterImage? image;

        using (var scope = scopeFactory.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<ITekkenFrameDataRepository>();
            image = await repository.GetImageAsync(character.Slug, cancellationToken);

            if (image is null && !string.IsNullOrWhiteSpace(character.ImageUrl))
            {
                try
                {
                    var downloaded = await source.GetImageAsync(
                        character.ImageUrl,
                        cancellationToken
                    );

                    if (downloaded is { Bytes.Length: > 0 })
                    {
                        image = new TekkenCharacterImage
                        {
                            CharacterSlug = character.Slug,
                            Bytes = downloaded.Bytes,
                            ContentType = downloaded.ContentType,
                            SourceUrl = character.ImageUrl,
                            ETag = ComputeETag(downloaded.Bytes),
                            UpdatedAtUtc = DateTimeOffset.UtcNow,
                        };
                        await repository.SaveImageAsync(image, cancellationToken);
                        await redisCache.RemoveAsync(cacheKey, cancellationToken);
                    }
                }
                catch (Exception ex) when (!IsCancellation(ex, cancellationToken))
                {
                    logger.LogWarning(
                        ex,
                        "Не удалось докачать изображение персонажа {CharacterSlug}",
                        character.Slug
                    );
                }
            }
        }

        if (image is null || image.Bytes.Length == 0)
        {
            return null;
        }

        var data = new TekkenCharacterImageData
        {
            Bytes = image.Bytes,
            ContentType = string.IsNullOrWhiteSpace(image.ContentType)
                ? "image/png"
                : image.ContentType,
            ETag = string.IsNullOrWhiteSpace(image.ETag) ? ComputeETag(image.Bytes) : image.ETag,
        };
        await redisCache.SetBytesAsync(
            cacheKey,
            EncodeImageData(data),
            redisOptions.Value.ImageTtl,
            cancellationToken
        );

        return data;
    }

    private async Task SyncImagesAsync(
        ITekkenFrameDataRepository repository,
        IReadOnlyList<TekkenCharacter> roster,
        CancellationToken cancellationToken
    )
    {
        var existing = await repository.GetImageSourceUrlsAsync(cancellationToken);

        foreach (var character in roster)
        {
            if (string.IsNullOrWhiteSpace(character.ImageUrl))
            {
                continue;
            }

            if (
                existing.TryGetValue(character.Slug, out var existingUrl)
                && string.Equals(existingUrl, character.ImageUrl, StringComparison.Ordinal)
            )
            {
                continue;
            }

            try
            {
                var downloaded = await source.GetImageAsync(character.ImageUrl, cancellationToken);

                if (downloaded is not { Bytes.Length: > 0 })
                {
                    continue;
                }

                var image = new TekkenCharacterImage
                {
                    CharacterSlug = character.Slug,
                    Bytes = downloaded.Bytes,
                    ContentType = downloaded.ContentType,
                    SourceUrl = character.ImageUrl,
                    ETag = ComputeETag(downloaded.Bytes),
                    UpdatedAtUtc = DateTimeOffset.UtcNow,
                };
                await repository.SaveImageAsync(image, cancellationToken);
                await redisCache.RemoveAsync(ImageCacheKey(character.Slug), cancellationToken);
                logger.LogInformation(
                    "Изображение персонажа {CharacterSlug} сохранено в БД",
                    character.Slug
                );
            }
            catch (Exception ex) when (!IsCancellation(ex, cancellationToken))
            {
                logger.LogWarning(
                    ex,
                    "Не удалось скачать изображение персонажа {CharacterSlug}",
                    character.Slug
                );
            }
        }
    }

    private async Task<IReadOnlyList<TekkenCharacter>> GetRosterWithBootstrapAsync(
        CancellationToken cancellationToken
    )
    {
        var roster = await GetRosterAsync(cancellationToken);

        if (roster.Count == 0)
        {
            await RefreshRosterAsync(cancellationToken);
            roster = await GetRosterAsync(cancellationToken);
        }

        return roster;
    }

    private async Task<IReadOnlyList<TekkenCharacter>> GetRosterAsync(
        CancellationToken cancellationToken
    )
    {
        var now = DateTimeOffset.UtcNow;
        lock (_cacheGate)
        {
            if (_rosterCache is { } cached && now - cached.LoadedAtUtc <= CacheDuration)
            {
                return cached.Characters;
            }
        }

        IReadOnlyList<TekkenCharacter> roster;
        using (var scope = scopeFactory.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<ITekkenFrameDataRepository>();
            roster = await repository.GetRosterAsync(cancellationToken);
        }

        lock (_cacheGate)
        {
            _rosterCache = new RosterCache(roster, DateTimeOffset.UtcNow);
        }

        return roster;
    }

    private async Task<AliasesCache> GetAliasesDataAsync(CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        lock (_cacheGate)
        {
            if (_aliasesCache is { } cached && now - cached.LoadedAtUtc <= CacheDuration)
            {
                return cached;
            }
        }

        IReadOnlyList<TekkenCharacterAlias> rows;
        using (var scope = scopeFactory.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<ITekkenFrameDataRepository>();
            rows = await repository.GetAliasesAsync(cancellationToken);
        }

        var bySlug = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var index = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var row in rows)
        {
            var alias = TekkenAliases.NormalizeName(row.Alias);

            if (alias.Length == 0)
            {
                continue;
            }

            if (!bySlug.TryGetValue(row.CharacterSlug, out var list))
            {
                list = [];
                bySlug[row.CharacterSlug] = list;
            }

            if (!list.Contains(alias, StringComparer.OrdinalIgnoreCase))
            {
                list.Add(alias);
            }

            index.TryAdd(alias, row.CharacterSlug);
        }

        foreach (var list in bySlug.Values)
        {
            list.Sort(StringComparer.OrdinalIgnoreCase);
        }

        var cache = new AliasesCache(bySlug, index, DateTimeOffset.UtcNow);
        lock (_cacheGate)
        {
            _aliasesCache = cache;
        }

        return cache;
    }

    private void InvalidateAliasesCache()
    {
        lock (_cacheGate)
        {
            _aliasesCache = null;
        }
    }

    private async Task<IReadOnlyList<TekkenMove>?> GetMovesAsync(
        TekkenCharacter character,
        CancellationToken cancellationToken
    )
    {
        var now = DateTimeOffset.UtcNow;
        var refreshInterval = Options.CharacterRefreshInterval;
        var isStale =
            character.LastSyncedAtUtc == default
            || now - character.LastSyncedAtUtc > refreshInterval;

        if (!isStale)
        {
            var cached = GetCachedMoves(character.Slug, now);

            if (cached is not null)
            {
                return cached;
            }

            return await LoadMovesFromDatabaseAsync(character.Slug, cancellationToken);
        }

        var gate = _characterLocks.GetOrAdd(character.Slug, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);

        try
        {
            var cachedAfterWait = GetCachedMovesForRecentAttempt(character.Slug, now);

            if (cachedAfterWait is not null)
            {
                return cachedAfterWait;
            }

            try
            {
                var sourceMoves = await source.GetMovesAsync(character.Slug, cancellationToken);
                TekkenFrameMetadata metadata;

                try
                {
                    metadata = await source.GetMetadataAsync([character.Slug], cancellationToken);
                }
                catch (Exception ex) when (!IsCancellation(ex, cancellationToken))
                {
                    logger.LogWarning(
                        ex,
                        "Не удалось получить стойки Okizeme для {CharacterSlug}",
                        character.Slug
                    );
                    metadata = new TekkenFrameMetadata();
                }

                var stances = metadata.Stances.GetValueOrDefault(character.Slug) ?? [];
                var converted = TekkenFrameDataConverter.ToMoves(
                    character.Slug,
                    character.PageUrl,
                    sourceMoves,
                    stances
                );
                var syncedAtUtc = DateTimeOffset.UtcNow;

                using (var scope = scopeFactory.CreateScope())
                {
                    var repository =
                        scope.ServiceProvider.GetRequiredService<ITekkenFrameDataRepository>();
                    await repository.ReplaceMovesAsync(
                        character.Slug,
                        converted,
                        syncedAtUtc,
                        cancellationToken
                    );
                }

                lock (_cacheGate)
                {
                    character.LastSyncedAtUtc = syncedAtUtc;
                    _movesCache[character.Slug] = new MovesCache(
                        converted,
                        DateTimeOffset.UtcNow,
                        syncedAtUtc
                    );
                }

                return converted;
            }
            catch (Exception ex) when (!IsCancellation(ex, cancellationToken))
            {
                logger.LogWarning(
                    ex,
                    "Не удалось обновить мувлист Tekken 8 для {CharacterSlug}; используются сохранённые данные",
                    character.Slug
                );

                var stale = await GetStaleMovesAsync(character.Slug, cancellationToken);
                return stale is { Count: > 0 } ? stale : null;
            }
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<IReadOnlyList<TekkenMove>> GetStaleMovesAsync(
        string characterSlug,
        CancellationToken cancellationToken
    )
    {
        lock (_cacheGate)
        {
            if (_movesCache.TryGetValue(characterSlug, out var cached) && cached.Moves.Count > 0)
            {
                _movesCache[characterSlug] = cached with
                {
                    LastAttemptAtUtc = DateTimeOffset.UtcNow,
                };
                return cached.Moves;
            }
        }

        var loaded = await LoadMovesFromDatabaseAsync(characterSlug, cancellationToken);

        if (loaded.Count > 0)
        {
            lock (_cacheGate)
            {
                _movesCache[characterSlug] = new MovesCache(
                    loaded,
                    DateTimeOffset.UtcNow,
                    DateTimeOffset.UtcNow
                );
            }
        }

        return loaded;
    }

    private async Task<IReadOnlyList<TekkenMove>> LoadMovesFromDatabaseAsync(
        string characterSlug,
        CancellationToken cancellationToken
    )
    {
        IReadOnlyList<TekkenMove> moves;
        using (var scope = scopeFactory.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<ITekkenFrameDataRepository>();
            moves = await repository.GetMovesAsync(characterSlug, cancellationToken);
        }

        lock (_cacheGate)
        {
            _movesCache[characterSlug] = new MovesCache(
                moves,
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow
            );
        }

        return moves;
    }

    private IReadOnlyList<TekkenMove>? GetCachedMoves(string characterSlug, DateTimeOffset now)
    {
        lock (_cacheGate)
        {
            if (
                _movesCache.TryGetValue(characterSlug, out var cached)
                && now - cached.LoadedAtUtc <= CacheDuration
            )
            {
                return cached.Moves;
            }
        }

        return null;
    }

    private IReadOnlyList<TekkenMove>? GetCachedMovesForRecentAttempt(
        string characterSlug,
        DateTimeOffset now
    )
    {
        lock (_cacheGate)
        {
            if (
                _movesCache.TryGetValue(characterSlug, out var cached)
                && cached.Moves.Count > 0
                && now - cached.LastAttemptAtUtc <= CacheDuration
            )
            {
                return cached.Moves;
            }
        }

        return null;
    }

    private TimeSpan CacheDuration =>
        Options.CacheDuration > TimeSpan.Zero ? Options.CacheDuration : TimeSpan.FromMinutes(5);

    private TekkenFrameDataOptions Options => options.Value;

    private static TekkenCharacter? FindCharacter(
        IReadOnlyList<TekkenCharacter> roster,
        string slugOrName
    )
    {
        var normalizedSlug = slugOrName.Trim().ToLowerInvariant();

        return roster.FirstOrDefault(character =>
                character.Slug.Equals(normalizedSlug, StringComparison.OrdinalIgnoreCase)
            )
            ?? roster.FirstOrDefault(character =>
                TekkenAliases
                    .NormalizeName(character.Name)
                    .Equals(
                        TekkenAliases.NormalizeName(slugOrName),
                        StringComparison.OrdinalIgnoreCase
                    )
            );
    }

    private static bool TryResolveCharacter(
        IReadOnlyList<TekkenCharacter> roster,
        IReadOnlyDictionary<string, string> aliasIndex,
        string[] tokens,
        bool allowEmptyMove,
        out TekkenCharacter? character,
        out string moveQuery
    )
    {
        character = null;
        moveQuery = string.Empty;

        var byKey = new Dictionary<string, TekkenCharacter>(StringComparer.OrdinalIgnoreCase);
        var bySlug = new Dictionary<string, TekkenCharacter>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in roster)
        {
            bySlug[item.Slug] = item;
            AddLookup(byKey, item.Name, item);
            AddLookup(byKey, item.Slug, item);
        }

        var maxCount = allowEmptyMove ? tokens.Length : tokens.Length - 1;

        for (var count = maxCount; count >= 1; count--)
        {
            var candidate = TekkenAliases.NormalizeName(string.Join(' ', tokens.Take(count)));

            if (byKey.TryGetValue(candidate, out var direct))
            {
                character = direct;
                moveQuery = string.Join(' ', tokens.Skip(count));
                return true;
            }

            if (
                aliasIndex.TryGetValue(candidate, out var slug)
                && bySlug.TryGetValue(slug, out var aliased)
            )
            {
                character = aliased;
                moveQuery = string.Join(' ', tokens.Skip(count));
                return true;
            }
        }

        return false;
    }

    private static void AddLookup(
        Dictionary<string, TekkenCharacter> index,
        string value,
        TekkenCharacter character
    )
    {
        var key = TekkenAliases.NormalizeName(value);

        if (key.Length > 0)
        {
            index.TryAdd(key, character);
        }
    }

    private static TekkenMove? FindMove(IReadOnlyList<TekkenMove> moves, string normalizedQuery)
    {
        var exact = moves.FirstOrDefault(move => MatchRank(move, normalizedQuery) == 0);

        if (exact is not null)
        {
            return exact;
        }

        var prefix = moves.FirstOrDefault(move => MatchRank(move, normalizedQuery) == 1);

        return prefix ?? moves.FirstOrDefault(move => MatchRank(move, normalizedQuery) == 2);
    }

    private static int MatchRank(TekkenMove move, string normalizedQuery)
    {
        var command = TekkenAliases.ReplaceCommandCharacters(move.Command);

        if (command.Equals(normalizedQuery, StringComparison.Ordinal))
        {
            return 0;
        }

        if (command.StartsWith(normalizedQuery, StringComparison.Ordinal))
        {
            return 1;
        }

        return command.Contains(normalizedQuery, StringComparison.Ordinal) ? 2 : -1;
    }

    private static TekkenMoveDto ToMoveDto(TekkenMove move) =>
        new()
        {
            Command = move.Command,
            Name = move.Name,
            HitLevel = move.HitLevel,
            Damage = move.Damage,
            StartUpFrame = move.StartUpFrame,
            BlockFrame = move.BlockFrame,
            HitFrame = move.HitFrame,
            CounterHitFrame = move.CounterHitFrame,
            Recovery = move.Recovery,
            VideoUrl = move.VideoUrl,
            Notes = move.Notes,
            StanceCode = move.StanceCode,
            StanceName = move.StanceName,
            HeatEngage = move.HeatEngage,
            HeatSmash = move.HeatSmash,
            PowerCrush = move.PowerCrush,
            Throw = move.Throw,
            Homing = move.Homing,
            Tornado = move.Tornado,
            HeatBurst = move.HeatBurst,
            RequiresHeat = move.RequiresHeat,
        };

    private static string ImageEndpoint(string slug) =>
        $"/api/Framedata/characters/{Uri.EscapeDataString(slug)}/image";

    private static string ImageCacheKey(string slug) => $"tekken:image:{slug}";

    private static string ComputeETag(byte[] bytes) =>
        "\"" + Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant() + "\"";

    private static byte[] EncodeImageData(TekkenCharacterImageData data)
    {
        var contentType = Encoding.UTF8.GetBytes(data.ContentType);
        var etag = Encoding.UTF8.GetBytes(data.ETag);
        using var stream = new MemoryStream();
        stream.WriteByte(1);
        stream.WriteByte((byte)Math.Min(contentType.Length, byte.MaxValue));
        stream.Write(contentType, 0, Math.Min(contentType.Length, byte.MaxValue));
        stream.WriteByte((byte)Math.Min(etag.Length, byte.MaxValue));
        stream.Write(etag, 0, Math.Min(etag.Length, byte.MaxValue));
        stream.Write(data.Bytes, 0, data.Bytes.Length);
        return stream.ToArray();
    }

    private static TekkenCharacterImageData? DecodeImageData(byte[] payload)
    {
        if (payload.Length < 3 || payload[0] != 1)
        {
            return null;
        }

        var contentLength = payload[1];
        var index = 2;

        if (index + contentLength >= payload.Length)
        {
            return null;
        }

        var contentType = Encoding.UTF8.GetString(payload, index, contentLength);
        index += contentLength;
        var etagLength = payload[index++];

        if (index + etagLength > payload.Length)
        {
            return null;
        }

        var etag = Encoding.UTF8.GetString(payload, index, etagLength);
        index += etagLength;
        var bytes = new byte[payload.Length - index];
        Buffer.BlockCopy(payload, index, bytes, 0, bytes.Length);

        return new TekkenCharacterImageData
        {
            Bytes = bytes,
            ContentType = contentType,
            ETag = etag,
        };
    }

    private static bool IsCancellation(Exception exception, CancellationToken cancellationToken) =>
        exception is OperationCanceledException && cancellationToken.IsCancellationRequested;

    private sealed record RosterCache(
        IReadOnlyList<TekkenCharacter> Characters,
        DateTimeOffset LoadedAtUtc
    );

    private sealed record AliasesCache(
        Dictionary<string, List<string>> BySlug,
        Dictionary<string, string> Index,
        DateTimeOffset LoadedAtUtc
    );

    private sealed record MovesCache(
        IReadOnlyList<TekkenMove> Moves,
        DateTimeOffset LoadedAtUtc,
        DateTimeOffset LastAttemptAtUtc
    );
}
