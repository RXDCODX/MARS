using MARS.Shared.Contracts.Models;
using MARS.Shared.Kernel;
using MARS.Shared.Kernel.Observability;
using MARS.WaifuGacha.Domain.Entities;
using MARS.WaifuGacha.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;

namespace MARS.WaifuGacha.Infrastructure.Postgres.Services;

public class FumoRollService(
    IDbContextFactory<WaifuDbContext> factory,
    IBusinessActivityLogger businessActivity,
    ILogger<FumoRollService>? logger = null
)
{
    public async Task<Fumo?> RollTheFumo()
    {
        Fumo? result = null;

        try
        {
            await using var dbContext = await factory.CreateDbContextAsync();

            var fumo = await dbContext.Fumos.OrderBy(e => e.LastOrder).FirstOrDefaultAsync();

            if (fumo != null)
            {
                fumo.OrderCount++;
                fumo.LastOrder = DateTime.Now;

                if (string.IsNullOrWhiteSpace(fumo.CharacterTranslit))
                {
                    fumo.CharacterTranslit = TransliterateToRussian(fumo.Character);
                }

                dbContext.Fumos.Update(fumo);
                await dbContext.SaveChangesAsync();

                result = fumo;

                businessActivity.Log(
                    new BusinessActivity
                    {
                        Category = "waifu",
                        Action = "fumo-rolled",
                        Outcome = BusinessActivityOutcome.Succeeded,
                        ActorType = "system",
                        ActorDisplayName = "MARS.WaifuGacha",
                        Platform = "Twitch",
                        SubjectType = "fumo",
                        SubjectId = fumo.MfcId.ToString(),
                        Summary = $"выпал фумо \"{fumo.Name}\"",
                        Metadata = new Dictionary<string, string?>
                        {
                            ["orderCount"] = fumo.OrderCount.ToString(),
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
                    Action = "fumo-rolled",
                    Outcome = BusinessActivityOutcome.Failed,
                    ActorType = "system",
                    ActorDisplayName = "MARS.WaifuGacha",
                    Platform = "Twitch",
                    SubjectType = "fumo",
                    Summary = "не удалось выполнить ролл фумо",
                    Level = BusinessActivityLevel.Error,
                },
                ex
            );
        }

        return result;
    }

    public async Task<OperationResult<ICollection<FumoPrizeType>>> GetFumoPrizesAsync(
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            await using var dbContext = await factory.CreateDbContextAsync(cancellationToken);
            var prizes = new List<FumoPrizeType>();

            var fumos = await dbContext
                .Fumos.AsNoTracking()
                .OrderBy(e => e.MfcId)
                .ToListAsync(cancellationToken);

            foreach (var fumo in fumos)
            {
                if (string.IsNullOrWhiteSpace(fumo.CharacterTranslit))
                {
                    fumo.CharacterTranslit = TransliterateToRussian(fumo.Character);
                }

                prizes.Add(
                    new FumoPrizeType
                    {
                        Id = fumo.MfcId.ToString(),
                        Image = fumo.ThumbnailUrl,
                        Text = fumo.CharacterTranslit ?? fumo.Name,
                    }
                );
            }

            return OperationResult<ICollection<FumoPrizeType>>.Ok(prizes);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Ошибка при получении призов Fumo");
            return OperationResult<ICollection<FumoPrizeType>>.Fail(
                $"Ошибка при получении призов Fumo: {ex.Message}"
            );
        }
    }

    private static string TransliterateToRussian(string input)
    {
        var map = new Dictionary<char, string>
        {
            { 'a', "а" },
            { 'b', "б" },
            { 'v', "в" },
            { 'g', "г" },
            { 'd', "д" },
            { 'e', "е" },
            { 'ё', "ё" },
            { 'z', "з" },
            { 'i', "и" },
            { 'y', "й" },
            { 'k', "к" },
            { 'l', "л" },
            { 'm', "м" },
            { 'n', "н" },
            { 'o', "о" },
            { 'p', "п" },
            { 'r', "р" },
            { 's', "с" },
            { 't', "т" },
            { 'u', "у" },
            { 'f', "ф" },
            { 'h', "х" },
            { 'c', "ц" },
            { 'j', "ж" },
            { 'x', "кс" },
            { 'w', "в" },
            { 'q', "к" },
        };

        var result = new System.Text.StringBuilder(input.Length * 2);
        foreach (var c in input.ToLowerInvariant())
        {
            result.Append(map.TryGetValue(c, out var ru) ? ru : c.ToString());
        }

        return result.ToString();
    }
}
