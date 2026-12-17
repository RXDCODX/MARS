using System.Collections.Concurrent;
using MARS.Shared.Contracts.Models;
using MARS.Shared.Kernel;
using MARS.Shared.Kernel.Observability;
using MARS.WaifuGacha.Domain.Entities;
using MARS.WaifuGacha.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;

namespace MARS.WaifuGacha.Infrastructure.Postgres.Services;

public class MergeWaifuService(
    IDbContextFactory<WaifuDbContext> factory,
    WaifuRollService waifuRollService,
    WaifuRollEnsurenceService waifuDbHelper,
    IBusinessActivityLogger businessActivity
) : IMergeWaifuService
{
    private class SemaphoreWrapper
    {
        public SemaphoreSlim Semaphore { get; } = new(1, 1);
        public int UseCount;
    }

    private readonly ConcurrentDictionary<string, SemaphoreWrapper> _hostSemaphores = new();

    private SemaphoreSlim GetOrCreateSemaphore(string userId)
    {
        var wrapper = _hostSemaphores.GetOrAdd(userId, _ => new SemaphoreWrapper());
        Interlocked.Increment(ref wrapper.UseCount);
        return wrapper.Semaphore;
    }

    private void ReleaseSemaphore(string userId, SemaphoreSlim semaphore)
    {
        semaphore.Release();

        if (_hostSemaphores.TryGetValue(userId, out var wrapper))
        {
            var count = Interlocked.Decrement(ref wrapper.UseCount);

            if (count == 0)
            {
                if (_hostSemaphores.TryRemove(userId, out var removedWrapper))
                {
                    removedWrapper.Semaphore.Dispose();
                }
            }
        }
    }

    public async Task<OperationResult<MergeWaifuResult>> MergeWaifuAsync(string userId)
    {
        var semaphore = GetOrCreateSemaphore(userId);
        await semaphore.WaitAsync();

        try
        {
            await using var dbContext = await factory.CreateDbContextAsync();

            var host = await dbContext
                .Husbands.AsNoTracking()
                .Include(h => h.HusbandCoolDown)
                .FirstOrDefaultAsync(h => h.TwitchId == userId);

            if (host is null)
            {
                host = new Husband
                {
                    TwitchId = userId,
                    HusbandCoolDown = new HusbandCoolDown { HusbandId = userId },
                    HusbandGreetings = new HusbandAutoHello { HusbandId = userId },
                };

                dbContext.Husbands.Add(host);
                await dbContext.SaveChangesAsync();

                return OperationResult<MergeWaifuResult>.Fail("Ты новенький, тебе пока нельзя!");
            }

            if (!host.IsPrivated)
            {
                var waifu = await dbContext.Waifus.FindAsync(host.WaifuRollId);
                if (waifu is { IsPrivated: false })
                {
                    var isMerged = await waifuRollService.MergeTheWaifu(host, waifu);

                    if (isMerged)
                    {
                        if (string.IsNullOrWhiteSpace(waifu.ImageUrl))
                        {
                            waifu = await waifuDbHelper.EnsureWaifuHaveImageIrl(waifu);
                        }

                        waifu = await waifuDbHelper.EnsureMangaAndAnimeTitleExists(waifu);

                        waifu.IsMerged = true;
                        dbContext.Waifus.Update(waifu);
                        await dbContext.SaveChangesAsync();

                        // Ссылка на картинку приходит абсолютной из MARS.Shikimori: склеивать её с

                        businessActivity.Log(
                            new BusinessActivity
                            {
                                Category = "waifu",
                                Action = "waifu-married",
                                Outcome = BusinessActivityOutcome.Succeeded,
                                ActorType = "user",
                                ActorId = userId,
                                Platform = "Twitch",
                                SubjectType = "waifu",
                                SubjectId = waifu.ShikiId,
                                Summary = $"женился на вайфу \"{waifu.Name}\"",
                            }
                        );

                        return OperationResult<MergeWaifuResult>.Ok(
                            new MergeWaifuResult
                            {
                                Waifu = waifu,
                                Host = host,
                                IsNewMarriage = true,
                            }
                        );
                    }
                }
                else if (waifu is { IsPrivated: true })
                {
                    businessActivity.Log(
                        new BusinessActivity
                        {
                            Category = "waifu",
                            Action = "waifu-married",
                            Outcome = BusinessActivityOutcome.Rejected,
                            ActorType = "user",
                            ActorId = userId,
                            Platform = "Twitch",
                            SubjectType = "waifu",
                            SubjectId = waifu.ShikiId,
                            Summary = "попытался жениться на уже занятой вайфу",
                        }
                    );
                    return OperationResult<MergeWaifuResult>.Fail("Твоя любовь уже занята :-(");
                }
                else
                {
                    return OperationResult<MergeWaifuResult>.Fail(
                        "Не удалось найти твою любовь в бд :-("
                    );
                }
            }
            else
            {
                var waifu = await dbContext.Waifus.FindAsync(host.WaifuBrideId);

                if (waifu is { IsPrivated: true })
                {
                    if (string.IsNullOrWhiteSpace(waifu.ImageUrl))
                    {
                        waifu = await waifuDbHelper.EnsureWaifuHaveImageIrl(waifu);
                    }

                    waifu = await waifuDbHelper.EnsureMangaAndAnimeTitleExists(waifu);

                    dbContext.Waifus.Update(waifu);
                    await dbContext.SaveChangesAsync();

                    // Ссылка на картинку приходит абсолютной из MARS.Shikimori: склеивать её с

                    return OperationResult<MergeWaifuResult>.Ok(
                        new MergeWaifuResult
                        {
                            Waifu = waifu,
                            Host = host,
                            IsNewMarriage = false,
                        }
                    );
                }

                return OperationResult<MergeWaifuResult>.Fail(
                    "Неправильный айдишник у женатого мужика: " + host.TwitchId
                );
            }

            return OperationResult<MergeWaifuResult>.Fail("Не удалось обработать запрос");
        }
        finally
        {
            ReleaseSemaphore(userId, semaphore);
        }
    }

    public async Task<OperationResult<UnmergeResult>> UnmergeAsync(string nickname)
    {
        await using var dbContext = await factory.CreateDbContextAsync();
        var twitchId = await dbContext
            .Husbands.Where(e =>
                e.TwitchId != null && EF.Functions.ILike(e.TwitchId, $"%{nickname}%")
            )
            .Select(e => e.TwitchId)
            .FirstOrDefaultAsync();

        if (string.IsNullOrWhiteSpace(twitchId))
        {
            return OperationResult<UnmergeResult>.Fail("Муж не найден или не в браке");
        }

        return await UnmergeByTwitchIdAsync(twitchId);
    }

    public Task<OperationResult<UnmergeResult>> UnmergeByIdAsync(int id) =>
        UnmergeByTwitchIdAsync(id.ToString());

    /// <summary>
    /// Единственная точка развода: освобождает вайфу и мужа и пишет бизнес-активность.
    /// </summary>
    public async Task<OperationResult<UnmergeResult>> UnmergeByTwitchIdAsync(string twitchId)
    {
        await using var dbContext = await factory.CreateDbContextAsync();

        var host = await dbContext
            .Husbands.Include(e => e.HusbandCoolDown)
            .FirstOrDefaultAsync(e => e.TwitchId == twitchId);

        if (host is { IsPrivated: true })
        {
            var waifu = await dbContext.Waifus.SingleOrDefaultAsync(e =>
                e.ShikiId == host.WaifuBrideId
            );

            if (waifu is { IsPrivated: true })
            {
                waifu.IsPrivated = false;
                host.WaifuBrideId = null;
                host.IsPrivated = false;
                host.WhenPrivated = null;

                dbContext.Waifus.Update(waifu);
                dbContext.Husbands.Update(host);
                await dbContext.SaveChangesAsync();

                businessActivity.Log(
                    new BusinessActivity
                    {
                        Category = "waifu",
                        Action = "waifu-divorced",
                        Outcome = BusinessActivityOutcome.Succeeded,
                        ActorType = "user",
                        ActorId = host.TwitchId,
                        Platform = "Twitch",
                        SubjectType = "waifu",
                        SubjectId = waifu.ShikiId,
                        Summary = $"развёлся с вайфу \"{waifu.Name}\"",
                    }
                );

                return OperationResult<UnmergeResult>.Ok(
                    new UnmergeResult { Waifu = waifu, Host = host }
                );
            }

            return OperationResult<UnmergeResult>.Fail("Вайфу не найдена или не в браке");
        }

        return OperationResult<UnmergeResult>.Fail("Муж не найден или не в браке");
    }

    public void Dispose()
    {
        foreach (var wrapper in _hostSemaphores.Values)
        {
            wrapper?.Semaphore.Dispose();
        }
        _hostSemaphores.Clear();
    }
}
