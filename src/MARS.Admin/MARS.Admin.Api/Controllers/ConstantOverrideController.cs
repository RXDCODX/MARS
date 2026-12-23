using MARS.Admin.Api.Contracts;
using MARS.Admin.Api.Services;
using MARS.Admin.Domain.Entities;
using MARS.Admin.Infrastructure.Postgres.Data;
using MARS.Platform.Infrastructure.Web.AspNetCore.Extensions;
using MARS.Shared.Constants.Platform;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MARS.Admin.Api.Controllers;

/// <summary>
/// Runtime-переопределения констант: REST для панели и точка записи в базу.
/// Читают их все сервисы через gRPC (<c>ConstantOverrideService</c>).
/// </summary>
[ApiController]
[Authorize(Policy = ServiceAuthExtensionsConstants.PolicyName)]
[Route("api/[controller]")]
public class ConstantOverrideController(
    IDbContextFactory<AdminDbContext> dbContextFactory,
    ConstantOverrideAdminService overrides,
    ILogger<ConstantOverrideController> logger
) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<AdminOperationResult<List<ConstantOverride>>>> GetAll(
        CancellationToken cancellationToken = default
    )
    {
        var result = AdminOperationResult<List<ConstantOverride>>.Bad(
            "Ошибка при получении переопределений",
            []
        );

        try
        {
            await using var dbContext = await dbContextFactory.CreateDbContextAsync(
                cancellationToken
            );
            var stored = await dbContext
                .ConstantOverrides.AsNoTracking()
                .OrderBy(entry => entry.Key)
                .ToListAsync(cancellationToken);
            result = AdminOperationResult<List<ConstantOverride>>.Ok(
                "Переопределения получены",
                stored
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogDebug("Запрос переопределений констант отменён клиентом.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при получении переопределений констант");
            result = AdminOperationResult<List<ConstantOverride>>.Bad(
                $"Ошибка при получении переопределений: {ex.Message}",
                []
            );
        }

        return Ok(result);
    }

    [HttpGet("catalog")]
    public async Task<ActionResult<AdminOperationResult<List<ConstantCatalogEntry>>>> GetCatalog(
        CancellationToken cancellationToken = default
    )
    {
        var result = AdminOperationResult<List<ConstantCatalogEntry>>.Bad(
            "Ошибка при получении каталога констант",
            []
        );

        try
        {
            var fileConstants = overrides.ReadFileConstants();
            await using var dbContext = await dbContextFactory.CreateDbContextAsync(
                cancellationToken
            );
            var stored = (
                await dbContext.ConstantOverrides.AsNoTracking().ToListAsync(cancellationToken)
            ).ToDictionary(entry => entry.Key, StringComparer.Ordinal);

            var entries = new List<ConstantCatalogEntry>(fileConstants.Count + stored.Count);
            var catalogKeys = new HashSet<string>(StringComparer.Ordinal);

            foreach (var constant in fileConstants)
            {
                catalogKeys.Add(constant.Key);
                entries.Add(
                    new ConstantCatalogEntry
                    {
                        Key = constant.Key,
                        Value = constant.Value,
                        Description = constant.Description,
                        CsharpReference = constant.CsharpReference,
                        OverrideValue = stored.GetValueOrDefault(constant.Key)?.Value,
                    }
                );
            }

            foreach (
                var orphan in stored
                    .Values.Where(entry => !catalogKeys.Contains(entry.Key))
                    .OrderBy(entry => entry.Key, StringComparer.Ordinal)
            )
            {
                entries.Add(
                    new ConstantCatalogEntry
                    {
                        Key = orphan.Key,
                        Description = orphan.Description,
                        OverrideValue = orphan.Value,
                        Orphan = true,
                    }
                );
            }

            result = AdminOperationResult<List<ConstantCatalogEntry>>.Ok(
                "Каталог констант получен",
                entries
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogDebug("Запрос каталога констант отменён клиентом.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при получении каталога констант");
            result = AdminOperationResult<List<ConstantCatalogEntry>>.Bad(
                $"Ошибка при получении каталога: {ex.Message}",
                []
            );
        }

        return Ok(result);
    }

    [HttpGet("{key}")]
    public async Task<ActionResult<AdminOperationResult<ConstantOverride?>>> Get(
        [FromRoute] string key,
        CancellationToken cancellationToken = default
    )
    {
        var result = AdminOperationResult<ConstantOverride?>.Bad(
            "Ошибка при получении переопределения",
            null
        );

        if (string.IsNullOrWhiteSpace(key))
        {
            result = AdminOperationResult<ConstantOverride?>.Bad(
                "Ключ константы не может быть пустым",
                null
            );
        }
        else
        {
            try
            {
                await using var dbContext = await dbContextFactory.CreateDbContextAsync(
                    cancellationToken
                );
                var entry = await dbContext
                    .ConstantOverrides.AsNoTracking()
                    .SingleOrDefaultAsync(row => row.Key == key, cancellationToken);

                if (entry is not null)
                {
                    result = AdminOperationResult<ConstantOverride?>.Ok(
                        "Переопределение найдено",
                        entry
                    );
                }
                else
                {
                    // Переопределения нет, но ключ из .constants известен: отдаём
                    // действующее значение файла, иначе UI не видит дефолт.
                    var fileConstant = overrides
                        .ReadFileConstants()
                        .FirstOrDefault(constant =>
                            string.Equals(constant.Key, key, StringComparison.Ordinal)
                        );

                    result = fileConstant is null
                        ? AdminOperationResult<ConstantOverride?>.Bad(
                            $"Переопределение для ключа '{key}' не найдено",
                            null
                        )
                        : AdminOperationResult<ConstantOverride?>.Ok(
                            "Значение по умолчанию из .constants",
                            new ConstantOverride
                            {
                                Key = key,
                                Value = fileConstant.Value,
                                Description = "Значение по умолчанию из .constants",
                            }
                        );
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                logger.LogDebug("Запрос переопределения {Key} отменён клиентом.", key);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Ошибка при получении переопределения {Key}", key);
                result = AdminOperationResult<ConstantOverride?>.Bad(
                    $"Ошибка при получении переопределения: {ex.Message}",
                    null
                );
            }
        }

        return Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<AdminOperationResult<ConstantOverride>>> Upsert(
        [FromBody] UpsertConstantOverrideRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var result = AdminOperationResult<ConstantOverride>.Bad(
            "Ошибка при сохранении переопределения"
        );

        try
        {
            var outcome = await overrides.UpsertAsync(
                request.Key,
                request.Value,
                request.Description,
                cancellationToken
            );
            result = AdminOperationResult<ConstantOverride>.Ok(
                outcome.Created
                    ? $"Переопределение '{outcome.Override.Key}' создано"
                    : $"Переопределение '{outcome.Override.Key}' обновлено",
                outcome.Override
            );
        }
        catch (ConstantOverrideValidationException ex)
        {
            result = AdminOperationResult<ConstantOverride>.Bad(ex.Message);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogDebug("Сохранение переопределения {Key} отменено клиентом.", request.Key);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при сохранении переопределения {Key}", request.Key);
            result = AdminOperationResult<ConstantOverride>.Bad(
                $"Ошибка при сохранении переопределения: {ex.Message}"
            );
        }

        return Ok(result);
    }

    [HttpPatch("{key}/value")]
    public async Task<ActionResult<AdminOperationResult<ConstantOverride>>> UpdateValue(
        [FromRoute] string key,
        [FromBody] UpdateValueRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var result = AdminOperationResult<ConstantOverride>.Bad("Ошибка при обновлении значения");

        try
        {
            var entry = await overrides.UpdateValueAsync(key, request.Value, cancellationToken);
            result = AdminOperationResult<ConstantOverride>.Ok(
                $"Значение переопределения '{key}' обновлено",
                entry
            );
        }
        catch (ConstantOverrideValidationException ex)
        {
            result = AdminOperationResult<ConstantOverride>.Bad(ex.Message);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogDebug("Обновление значения переопределения {Key} отменено.", key);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при обновлении значения переопределения {Key}", key);
            result = AdminOperationResult<ConstantOverride>.Bad(
                $"Ошибка при обновлении значения: {ex.Message}"
            );
        }

        return Ok(result);
    }

    [HttpDelete("{key}")]
    public async Task<ActionResult<AdminOperationResult>> Delete(
        [FromRoute] string key,
        CancellationToken cancellationToken = default
    )
    {
        var result = AdminOperationResult.Bad("Ошибка при удалении переопределения");

        try
        {
            await overrides.DeleteAsync(key, cancellationToken);
            result = AdminOperationResult.Ok($"Переопределение '{key}' удалено");
        }
        catch (ConstantOverrideValidationException ex)
        {
            result = AdminOperationResult.Bad(ex.Message);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogDebug("Удаление переопределения {Key} отменено клиентом.", key);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при удалении переопределения {Key}", key);
            result = AdminOperationResult.Bad($"Ошибка при удалении переопределения: {ex.Message}");
        }

        return Ok(result);
    }
}
