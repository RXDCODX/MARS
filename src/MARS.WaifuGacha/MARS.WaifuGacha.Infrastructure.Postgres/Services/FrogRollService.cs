using MARS.Shared.Contracts.Models;
using MARS.Shared.Kernel;
using MARS.Shared.Kernel.Observability;
using MARS.WaifuGacha.Domain.Entities;
using MARS.WaifuGacha.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;

namespace MARS.WaifuGacha.Infrastructure.Postgres.Services;

public class FrogRollService(
    IDbContextFactory<WaifuDbContext> factory,
    IBusinessActivityLogger businessActivity,
    ILogger<FrogRollService>? logger = null
)
{
    public async Task<Frog?> RollTheFrog()
    {
        Frog? result = null;

        try
        {
            await using var dbContext = await factory.CreateDbContextAsync();

            var frog = await dbContext.Frogs.OrderBy(e => e.LastOrder).FirstOrDefaultAsync();

            if (frog != null)
            {
                frog.OrderCount++;
                frog.LastOrder = DateTime.Now;

                dbContext.Frogs.Update(frog);
                await dbContext.SaveChangesAsync();

                result = frog;

                businessActivity.Log(
                    new BusinessActivity
                    {
                        Category = "waifu",
                        Action = "frog-rolled",
                        Outcome = BusinessActivityOutcome.Succeeded,
                        ActorType = "system",
                        ActorDisplayName = "MARS.WaifuGacha",
                        Platform = "Twitch",
                        SubjectType = "frog",
                        SubjectId = frog.Pid.ToString(),
                        Summary = $"выпала лягушка \"{frog.CommonName}\"",
                        Metadata = new Dictionary<string, string?>
                        {
                            ["orderCount"] = frog.OrderCount.ToString(),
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
                    Action = "frog-rolled",
                    Outcome = BusinessActivityOutcome.Failed,
                    ActorType = "system",
                    ActorDisplayName = "MARS.WaifuGacha",
                    Platform = "Twitch",
                    SubjectType = "frog",
                    Summary = "не удалось выполнить ролл лягушки",
                    Level = BusinessActivityLevel.Error,
                },
                ex
            );
        }

        return result;
    }

    public async Task<OperationResult<ICollection<FrogPrizeType>>> GetFrogPrizesAsync(
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            await using var dbContext = await factory.CreateDbContextAsync(cancellationToken);
            var prizes = new List<FrogPrizeType>();

            var frogs = await dbContext
                .Frogs.AsNoTracking()
                .OrderBy(e => e.Pid)
                .ToListAsync(cancellationToken);

            foreach (var frog in frogs)
            {
                prizes.Add(
                    new FrogPrizeType
                    {
                        Id = frog.Pid.ToString(),
                        Image = frog.ThumbnailUrl,
                        Text = frog.RussianName ?? frog.CommonName,
                    }
                );
            }

            return OperationResult<ICollection<FrogPrizeType>>.Ok(prizes);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Ошибка при получении призов Frog");
            return OperationResult<ICollection<FrogPrizeType>>.Fail(
                $"Ошибка при получении призов Frog: {ex.Message}"
            );
        }
    }
}
