using MARS.Modules.Alerts.Application.Adhd;
using MARS.Modules.Alerts.Infrastructure.Postgres.Data;
using MARS.Modules.Alerts.Infrastructure.Postgres.Entities;
using MARS.Shared.Contracts.Models;
using MARS.Shared.Kernel;
using MARS.Shared.Kernel.Observability;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MARS.Modules.Alerts.Infrastructure.Postgres.Services;

/// <summary>
/// Настройка раскладки ADHD-экрана: единственная строка, задающая состав
/// декоративных виджетов.
/// </summary>
/// <remarks>
/// Пустая таблица — не ошибка, а «показать всё»: оверлей сразу после старта
/// получает полный набор виджетов и не мигает пустым экраном. Отличие от
/// монолита — результат возвращается, а не бросается, потому что вызывающая
/// сторона (хаб оверлея) отвечает панели признаком записи.
/// </remarks>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class AdhdLayoutService(
    IDbContextFactory<AlertsDbContext> factory,
    IBusinessActivityLogger businessActivity,
    ILogger<AdhdLayoutService>? logger = null
) : IAdhdLayoutService
{
    /// <summary>Ключ единственной строки настройки.</summary>
    private const int SingletonConfigId = 1;

    public async Task<OperationResult<AdhdLayoutConfigDto>> GetAsync(
        CancellationToken cancellationToken
    )
    {
        var result = OperationResult<AdhdLayoutConfigDto>.Fail("Стартовая ошибка чтения настройки");

        try
        {
            await using var context = await factory.CreateDbContextAsync(cancellationToken);

            var stored = await context
                .AdhdLayoutConfig.AsNoTracking()
                .SingleOrDefaultAsync(cancellationToken);

            result = stored is null
                ? OperationResult<AdhdLayoutConfigDto>.Ok(new AdhdLayoutConfigDto())
                : OperationResult<AdhdLayoutConfigDto>.Ok(ToDto(stored));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Failed to read ADHD layout config");
            result = OperationResult<AdhdLayoutConfigDto>.Fail(
                $"Не удалось прочитать настройку: {ex.Message}"
            );
        }

        return result;
    }

    public async Task<OperationResult<AdhdLayoutConfigDto>> UpdateAsync(
        AdhdLayoutConfigDto config,
        CancellationToken cancellationToken
    )
    {
        var result = OperationResult<AdhdLayoutConfigDto>.Fail("Стартовая ошибка записи настройки");

        if (config is not null)
        {
            try
            {
                await using var context = await factory.CreateDbContextAsync(cancellationToken);

                var stored = await context.AdhdLayoutConfig.SingleOrDefaultAsync(cancellationToken);

                if (stored is null)
                {
                    stored = new AdhdLayoutConfig
                    {
                        Id = SingletonConfigId,
                        CreatedAt = DateTime.UtcNow,
                    };
                    context.AdhdLayoutConfig.Add(stored);
                }

                Apply(config, stored);
                stored.UpdatedAt = DateTime.UtcNow;

                await context.SaveChangesAsync(cancellationToken);

                businessActivity.Log(
                    new BusinessActivity
                    {
                        Category = "adhd-layout",
                        Action = "updated",
                        Outcome = BusinessActivityOutcome.Succeeded,
                        ActorType = "admin",
                        SubjectType = "adhd-layout",
                        SubjectId = SingletonConfigId.ToString(),
                        Summary = "раскладка ADHD-экрана обновлена",
                    }
                );

                result = OperationResult<AdhdLayoutConfigDto>.Ok(config);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Failed to save ADHD layout config");
                result = OperationResult<AdhdLayoutConfigDto>.Fail(
                    $"Не удалось сохранить настройку: {ex.Message}"
                );
            }
        }
        else
        {
            result = OperationResult<AdhdLayoutConfigDto>.Fail("Настройка не задана");
        }

        return result;
    }

    private static AdhdLayoutConfigDto ToDto(AdhdLayoutConfig entity)
    {
        var result = new AdhdLayoutConfigDto
        {
            ShowRainEffect = entity.ShowRainEffect,
            ShowDVDLogos = entity.ShowDVDLogos,
            ShowBreakingNews = entity.ShowBreakingNews,
            ShowStreamerVideo = entity.ShowStreamerVideo,
            ShowFitnessVideo = entity.ShowFitnessVideo,
            ShowGTAVideo = entity.ShowGTAVideo,
            ShowHydraulicMobileVideo = entity.ShowHydraulicMobileVideo,
            ShowSlimeVideo = entity.ShowSlimeVideo,
            ShowMukbangVideo = entity.ShowMukbangVideo,
            ShowQuiz = entity.ShowQuiz,
            ShowSurfer = entity.ShowSurfer,
            ShowLOFIGirl = entity.ShowLOFIGirl,
            ShowCatisa = entity.ShowCatisa,
            ShowNotifications = entity.ShowNotifications,
            ShowTimer = entity.ShowTimer,
            DvdLogosCount = entity.DvdLogosCount,
        };

        return result;
    }

    private static void Apply(AdhdLayoutConfigDto dto, AdhdLayoutConfig entity)
    {
        entity.ShowRainEffect = dto.ShowRainEffect;
        entity.ShowDVDLogos = dto.ShowDVDLogos;
        entity.ShowBreakingNews = dto.ShowBreakingNews;
        entity.ShowStreamerVideo = dto.ShowStreamerVideo;
        entity.ShowFitnessVideo = dto.ShowFitnessVideo;
        entity.ShowGTAVideo = dto.ShowGTAVideo;
        entity.ShowHydraulicMobileVideo = dto.ShowHydraulicMobileVideo;
        entity.ShowSlimeVideo = dto.ShowSlimeVideo;
        entity.ShowMukbangVideo = dto.ShowMukbangVideo;
        entity.ShowQuiz = dto.ShowQuiz;
        entity.ShowSurfer = dto.ShowSurfer;
        entity.ShowLOFIGirl = dto.ShowLOFIGirl;
        entity.ShowCatisa = dto.ShowCatisa;
        entity.ShowNotifications = dto.ShowNotifications;
        entity.ShowTimer = dto.ShowTimer;
        entity.DvdLogosCount = dto.DvdLogosCount;
    }
}
