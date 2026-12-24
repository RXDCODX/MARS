using MARS.Shared.Contracts.Models;
using MARS.Shared.Kernel;
using MARS.WaifuGacha.Domain.Entities;
using MARS.WaifuGacha.Infrastructure.Postgres.Configuration;
using MARS.WaifuGacha.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MARS.WaifuGacha.Infrastructure.Postgres.Services;

public class WaifuPrizesService(
    IDbContextFactory<WaifuDbContext> factory,
    IOptionsMonitor<ShikimoriSiteOptions> shikimoriSiteOptions,
    ILogger<WaifuPrizesService> logger
)
{
    private string ShikimoriSite =>
        shikimoriSiteOptions.CurrentValue.ShikimoriSite.EndsWith('/')
            ? shikimoriSiteOptions.CurrentValue.ShikimoriSite[..^1]
            : shikimoriSiteOptions.CurrentValue.ShikimoriSite;

    public async Task<OperationResult<ICollection<PrizeType>>> GetWaifuPrizesAsync(
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            await using var dbContext = await factory.CreateDbContextAsync(cancellationToken);
            var prizes = new List<PrizeType>();

            const int batchSize = 50;
            var offset = 0;

            while (true)
            {
                var waifusBatch = await dbContext
                    .Waifus.AsNoTracking()
                    .OrderBy(e => e.ShikiId)
                    .Skip(offset)
                    .Take(batchSize)
                    .ToListAsync(cancellationToken);

                if (waifusBatch.Count == 0)
                {
                    break;
                }

                foreach (var waifu in waifusBatch)
                {
                    var imageUrl = waifu.ImageUrl.StartsWith('/')
                        ? waifu.ImageUrl
                        : "/" + waifu.ImageUrl;

                    prizes.Add(
                        new PrizeType
                        {
                            Id = waifu.ShikiId,
                            Image = ShikimoriSite + imageUrl,
                            Text = waifu.Name,
                        }
                    );
                }

                offset += batchSize;
            }

            return OperationResult<ICollection<PrizeType>>.Ok(prizes);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error getting waifu prizes");
            return OperationResult<ICollection<PrizeType>>.Fail(
                $"Ошибка при получении призов вайфу: {ex.Message}"
            );
        }
    }
}
