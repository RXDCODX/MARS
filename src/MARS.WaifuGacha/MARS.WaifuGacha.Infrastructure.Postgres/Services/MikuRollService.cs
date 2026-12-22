using MARS.Shared.Contracts.Models;
using MARS.Shared.Kernel;
using MARS.Shared.Kernel.Observability;
using MARS.WaifuGacha.Domain.Entities;
using MARS.WaifuGacha.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MARS.WaifuGacha.Infrastructure.Postgres.Services;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class MikuRollService(
    IDbContextFactory<WaifuDbContext> factory,
    IBusinessActivityLogger businessActivity,
    ILogger<MikuRollService>? logger = null
)
{
    public async Task<MikuModule?> RollTheMiku()
    {
        MikuModule? result = null;

        try
        {
            await using var dbContext = await factory.CreateDbContextAsync();

            var module = await dbContext
                .MikuModules.OrderBy(e => e.LastOrder)
                .FirstOrDefaultAsync();

            if (module != null)
            {
                module.OrderCount++;
                module.LastOrder = DateTime.Now;

                dbContext.MikuModules.Update(module);
                await dbContext.SaveChangesAsync();

                result = module;

                businessActivity.Log(
                    new BusinessActivity
                    {
                        Category = "waifu",
                        Action = "miku-rolled",
                        Outcome = BusinessActivityOutcome.Succeeded,
                        ActorType = "system",
                        ActorDisplayName = "MARS.WaifuGacha",
                        Platform = "Twitch",
                        SubjectType = "miku-module",
                        SubjectId = module.PageId.ToString(),
                        Summary = $"выпал Miku-модуль \"{module.Title}\"",
                        Metadata = new Dictionary<string, string?>
                        {
                            ["orderCount"] = module.OrderCount.ToString(),
                        },
                    }
                );
            }
        }
        catch (Exception ex)
        {
            // Ошибка при ролле - возвращаем null
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "waifu",
                    Action = "miku-rolled",
                    Outcome = BusinessActivityOutcome.Failed,
                    ActorType = "system",
                    ActorDisplayName = "MARS.WaifuGacha",
                    Platform = "Twitch",
                    SubjectType = "miku-module",
                    Summary = "не удалось выполнить ролл Miku-модуля",
                    Level = BusinessActivityLevel.Error,
                },
                ex
            );
        }

        return result;
    }

    public async Task<MikuModule?> GetNextMikuModuleAsync(
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            await using var dbContext = await factory.CreateDbContextAsync(cancellationToken);

            return await dbContext
                .MikuModules.AsNoTracking()
                .OrderBy(e => e.LastOrder)
                .FirstOrDefaultAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Деградация чтения следующего модуля: возвращаем null.
            logger?.LogWarning(ex, "Не удалось получить следующий модуль Miku");
            return null;
        }
    }

    public async Task<OperationResult<ICollection<MikuPrizeType>>> GetMikuPrizesAsync(
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            await using var dbContext = await factory.CreateDbContextAsync(cancellationToken);
            var prizes = new List<MikuPrizeType>();

            var modules = await dbContext
                .MikuModules.AsNoTracking()
                .OrderBy(e => e.PageId)
                .ToListAsync(cancellationToken);

            foreach (var module in modules)
            {
                prizes.Add(
                    new MikuPrizeType
                    {
                        Id = module.PageId.ToString(),
                        Image = module.ThumbnailUrl,
                        Text = module.JapaneseName ?? module.Title,
                    }
                );
            }

            return OperationResult<ICollection<MikuPrizeType>>.Ok(prizes);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Ошибка при получении призов MikuModule");
            return OperationResult<ICollection<MikuPrizeType>>.Fail(
                $"Ошибка при получении призов MikuModule: {ex.Message}"
            );
        }
    }
}
