using System.Collections.Concurrent;
using MARS.Commands.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.Commands.Application.Services.TekkenFrameData;

/// <summary>
/// Ищет удары по синхронизированной фреймдате. Список персонажей и мувлист
/// лениво догружаются из Okizeme по персонажу, хранятся в PostgreSQL, а поверх
/// БД лежит короткий снимок в памяти, чтобы команды не ходили в базу на каждое
/// сообщение.
/// </summary>
public sealed class TekkenFrameDataService(
    IServiceScopeFactory scopeFactory,
    ITekkenFrameDataSource source,
    IOptions<TekkenFrameDataOptions> options,
    ILogger<TekkenFrameDataService> logger
) : ITekkenFrameDataService
{
    private readonly SemaphoreSlim _rosterLock = new(1, 1);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _characterLocks = new(
        StringComparer.OrdinalIgnoreCase
    );
    private readonly object _cacheGate = new();
    private RosterCache? _rosterCache;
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

        try
        {
            roster = await GetRosterAsync(cancellationToken);

            if (roster.Count == 0)
            {
                await RefreshRosterAsync(cancellationToken);
                roster = await GetRosterAsync(cancellationToken);
            }
        }
        catch (Exception ex) when (!IsCancellation(ex, cancellationToken))
        {
            logger.LogWarning(ex, "Не удалось получить список персонажей Tekken 8");
            return new TekkenFrameDataLookupResult
            {
                Status = TekkenFrameDataLookupStatus.SourceUnavailable,
            };
        }

        if (!TryResolveCharacter(roster, tokens, out var character, out var moveQuery))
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
            var sourceCharacters = await source.GetCharactersAsync(cancellationToken);
            var incoming = sourceCharacters
                .Select(TekkenFrameDataConverter.ToCharacter)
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
            }

            lock (_cacheGate)
            {
                _rosterCache = new RosterCache(roster, DateTimeOffset.UtcNow);
                _movesCache.Clear();
            }
        }
        finally
        {
            _rosterLock.Release();
        }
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
                var converted = TekkenFrameDataConverter.ToMoves(
                    character.Slug,
                    character.PageUrl,
                    sourceMoves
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

    private static bool TryResolveCharacter(
        IReadOnlyList<TekkenCharacter> roster,
        string[] tokens,
        out TekkenCharacter? character,
        out string moveQuery
    )
    {
        character = null;
        moveQuery = string.Empty;

        var byName = new Dictionary<string, TekkenCharacter>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in roster)
        {
            var name = TekkenAliases.NormalizeName(item.Name);

            if (name.Length > 0)
            {
                byName[name] = item;
            }
        }

        for (var count = tokens.Length - 1; count >= 1; count--)
        {
            var candidate = TekkenAliases.NormalizeName(string.Join(' ', tokens.Take(count)));

            if (byName.TryGetValue(candidate, out var direct))
            {
                character = direct;
                moveQuery = string.Join(' ', tokens.Skip(count));
                return true;
            }

            if (
                TekkenAliases.TryResolveAlias(candidate, out var canonical)
                && byName.TryGetValue(canonical, out var aliased)
            )
            {
                character = aliased;
                moveQuery = string.Join(' ', tokens.Skip(count));
                return true;
            }
        }

        return false;
    }

    private static TekkenMove? FindMove(IReadOnlyList<TekkenMove> moves, string normalizedQuery)
    {
        var exact = moves.FirstOrDefault(move =>
            NormalizeMove(move.Command).Equals(normalizedQuery, StringComparison.Ordinal)
        );

        if (exact is not null)
        {
            return exact;
        }

        var prefix = moves.FirstOrDefault(move =>
            NormalizeMove(move.Command).StartsWith(normalizedQuery, StringComparison.Ordinal)
        );

        return prefix
            ?? moves.FirstOrDefault(move =>
                NormalizeMove(move.Command).Contains(normalizedQuery, StringComparison.Ordinal)
            );
    }

    private static string NormalizeMove(string command) =>
        TekkenAliases.ReplaceCommandCharacters(command);

    private static bool IsCancellation(Exception exception, CancellationToken cancellationToken) =>
        exception is OperationCanceledException && cancellationToken.IsCancellationRequested;

    private sealed record RosterCache(
        IReadOnlyList<TekkenCharacter> Characters,
        DateTimeOffset LoadedAtUtc
    );

    private sealed record MovesCache(
        IReadOnlyList<TekkenMove> Moves,
        DateTimeOffset LoadedAtUtc,
        DateTimeOffset LastAttemptAtUtc
    );
}
