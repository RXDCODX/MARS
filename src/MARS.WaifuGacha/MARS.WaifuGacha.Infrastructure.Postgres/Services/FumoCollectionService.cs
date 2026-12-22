using MARS.Shared.Contracts.Clients;
using MARS.Shared.Contracts.Models;
using MARS.Shared.Kernel;
using MARS.Shared.Kernel.Observability;
using MARS.WaifuGacha.Domain.Entities;
using MARS.WaifuGacha.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MARS.WaifuGacha.Infrastructure.Postgres.Services;

public class FumoCollectionService(
    IDbContextFactory<WaifuDbContext> factory,
    IBusinessActivityLogger businessActivity,
    ILogger<FumoCollectionService>? logger = null
)
{
    private const int SameItemGuaranteeThreshold = 5;
    private const int UniqueItemGuaranteeThreshold = 20;

    public async Task<FumoCollectionStats> RecordRollAsync(string twitchUserId, int fumoMfcId)
    {
        try
        {
            await using var dbContext = await factory.CreateDbContextAsync();

            var existing = await dbContext.UserFumoCollections.FirstOrDefaultAsync(c =>
                c.TwitchUserId == twitchUserId && c.FumoMfcId == fumoMfcId
            );

            var isNew = existing is null;

            if (existing is not null)
            {
                existing.Count++;
                existing.LastObtained = DateTime.Now;
                dbContext.UserFumoCollections.Update(existing);
            }
            else
            {
                dbContext.UserFumoCollections.Add(
                    new UserFumoCollection
                    {
                        TwitchUserId = twitchUserId,
                        FumoMfcId = fumoMfcId,
                        Count = 1,
                        FirstObtained = DateTime.Now,
                        LastObtained = DateTime.Now,
                    }
                );
            }

            await dbContext.SaveChangesAsync();

            var collectedCount = await dbContext
                .UserFumoCollections.Where(c => c.TwitchUserId == twitchUserId)
                .Select(c => c.FumoMfcId)
                .Distinct()
                .CountAsync();

            var totalCount = await dbContext.Fumos.CountAsync();

            // existing уже увеличен на единицу выше, поэтому прибавлять ещё раз
            // нельзя: счётчик предметов уезжал бы на единицу и гарантия срабатывала
            // бы на пятом ролле вместо пятого предмета.
            var thisItemCount = existing?.Count ?? 1;

            var guaranteeTriggered = false;
            int? guaranteedItemId = null;

            if (
                thisItemCount >= SameItemGuaranteeThreshold
                && thisItemCount % SameItemGuaranteeThreshold == 0
            )
            {
                guaranteedItemId = await FindNewFumoAsync(dbContext, twitchUserId);
                guaranteeTriggered = guaranteedItemId is not null;
            }
            else if (
                collectedCount >= UniqueItemGuaranteeThreshold
                && collectedCount % UniqueItemGuaranteeThreshold == 0
            )
            {
                guaranteedItemId = await FindNewFumoAsync(dbContext, twitchUserId);
                guaranteeTriggered = guaranteedItemId is not null;
            }

            if (isNew)
            {
                businessActivity.Log(
                    new BusinessActivity
                    {
                        Category = "waifu",
                        Action = "collection-item-obtained",
                        Outcome = BusinessActivityOutcome.Succeeded,
                        ActorType = "user",
                        ActorId = twitchUserId,
                        Platform = "Twitch",
                        SubjectType = "fumo",
                        SubjectId = fumoMfcId.ToString(),
                        Summary = $"получил новый фумо в коллекцию (id {fumoMfcId})",
                        Metadata = new Dictionary<string, string?> { ["collection"] = "fumo" },
                    }
                );
            }

            if (guaranteeTriggered)
            {
                businessActivity.Log(
                    new BusinessActivity
                    {
                        Category = "waifu",
                        Action = "collection-guarantee-triggered",
                        Outcome = BusinessActivityOutcome.Succeeded,
                        ActorType = "user",
                        ActorId = twitchUserId,
                        Platform = "Twitch",
                        SubjectType = "fumo",
                        SubjectId = guaranteedItemId?.ToString(),
                        Summary =
                            $"сработала гарантия коллекции фумо: выдан предмет #{guaranteedItemId}",
                        Metadata = new Dictionary<string, string?> { ["collection"] = "fumo" },
                    }
                );
            }

            return new FumoCollectionStats
            {
                CollectedCount = collectedCount,
                TotalCount = totalCount,
                ThisItemCount = thisItemCount,
                IsNew = isNew,
                GuaranteeTriggered = guaranteeTriggered,
                GuaranteedItemId = guaranteedItemId,
            };
        }
        catch (Exception ex)
        {
            // Деградация записи коллекции: возвращаем пустую статистику, но не теряем исключение.
            logger?.LogWarning(
                ex,
                "Не удалось записать ролл фумо в коллекцию пользователя {TwitchUserId}",
                twitchUserId
            );
            return new FumoCollectionStats
            {
                CollectedCount = 0,
                TotalCount = 0,
                ThisItemCount = 0,
                IsNew = false,
                GuaranteeTriggered = false,
                GuaranteedItemId = null,
            };
        }
    }

    public async Task<(int collected, int total)> GetUserFumoCollectionStatsAsync(
        string twitchUserId
    )
    {
        try
        {
            await using var dbContext = await factory.CreateDbContextAsync();

            var collected = await dbContext
                .UserFumoCollections.Where(c => c.TwitchUserId == twitchUserId)
                .Select(c => c.FumoMfcId)
                .Distinct()
                .CountAsync();

            var total = await dbContext.Fumos.CountAsync();

            return (collected, total);
        }
        catch (Exception ex)
        {
            // Деградация чтения статистики коллекции: возвращаем нули.
            logger?.LogWarning(
                ex,
                "Не удалось прочитать статистику коллекции фумо пользователя {TwitchUserId}",
                twitchUserId
            );
            return (0, 0);
        }
    }

    /// <summary>
    /// Инвентарь пользователя: сколько разных фумо собрано, сколько есть всего
    /// и что именно собрано. Список отсортирован по количеству убыванию —
    /// так он читается как «что чаще всего выпадало».
    /// </summary>
    public async Task<OperationResult<CollectionInventory>> GetInventoryAsync(
        string twitchUserId,
        CancellationToken cancellationToken = default
    )
    {
        var result = OperationResult<CollectionInventory>.Fail("Стартовая ошибка чтения инвентаря");

        if (!string.IsNullOrWhiteSpace(twitchUserId))
        {
            try
            {
                await using var dbContext = await factory.CreateDbContextAsync(cancellationToken);

                var owned = await dbContext
                    .UserFumoCollections.AsNoTracking()
                    .Where(collection => collection.TwitchUserId == twitchUserId)
                    .Join(
                        dbContext.Fumos.AsNoTracking(),
                        collection => collection.FumoMfcId,
                        fumo => fumo.MfcId,
                        (collection, fumo) => new { fumo.Name, collection.Count }
                    )
                    .OrderByDescending(item => item.Count)
                    .ThenBy(item => item.Name)
                    .ToListAsync(cancellationToken);

                var total = await dbContext.Fumos.CountAsync(cancellationToken);

                var inventory = new CollectionInventory(
                    owned.Count,
                    total,
                    [.. owned.Select(item => new CollectionItem(item.Name, item.Count))]
                );

                result = OperationResult<CollectionInventory>.Ok(inventory);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger?.LogError(
                    ex,
                    "Не удалось прочитать инвентарь фумо пользователя {TwitchUserId}",
                    twitchUserId
                );
                result = OperationResult<CollectionInventory>.Fail(
                    $"Не удалось прочитать инвентарь: {ex.Message}"
                );
            }
        }
        else
        {
            result = OperationResult<CollectionInventory>.Fail("Twitch ID не передан");
        }

        return result;
    }

    private static async Task<int?> FindNewFumoAsync(WaifuDbContext dbContext, string twitchUserId)
    {
        var ownedIds = (
            await dbContext
                .UserFumoCollections.AsNoTracking()
                .Where(c => c.TwitchUserId == twitchUserId)
                .Select(c => c.FumoMfcId)
                .Distinct()
                .ToListAsync()
        ).ToHashSet();

        var newFumo = await dbContext
            .Fumos.AsNoTracking()
            .Where(f => !ownedIds.Contains(f.MfcId))
            .OrderBy(f => f.LastOrder)
            .FirstOrDefaultAsync();

        return newFumo?.MfcId;
    }
}
