using MARS.Admin.Api.Contracts;
using MARS.Admin.Domain.Entities;
using MARS.Admin.Infrastructure.Postgres.Data;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;
using MARS.Platform.Infrastructure.Web.AspNetCore.Extensions;
using MARS.Shared.Constants.Platform;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Kernel.Observability;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Wolverine;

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
    IBusinessActivityLogger businessActivity,
    IOptions<ConstantsOptions> constantsOptions,
    ILogger<ConstantOverrideController> logger,
    IMessageBus? messageBus = null
) : ControllerBase
{
    private const int MaxKeyLength = 200;
    private const int MaxValueLength = 4000;

    private string ConstantsFileName => constantsOptions.Value.FileName;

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
            var overrides = await dbContext
                .ConstantOverrides.AsNoTracking()
                .OrderBy(entry => entry.Key)
                .ToListAsync(cancellationToken);
            result = AdminOperationResult<List<ConstantOverride>>.Ok(
                "Переопределения получены",
                overrides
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
            var fileConstants = ReadFileConstants();
            await using var dbContext = await dbContextFactory.CreateDbContextAsync(
                cancellationToken
            );
            var overrides = (
                await dbContext.ConstantOverrides.AsNoTracking().ToListAsync(cancellationToken)
            ).ToDictionary(entry => entry.Key, StringComparer.Ordinal);

            var entries = new List<ConstantCatalogEntry>(fileConstants.Count + overrides.Count);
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
                        OverrideValue = overrides.GetValueOrDefault(constant.Key)?.Value,
                    }
                );
            }

            foreach (
                var orphan in overrides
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
                    var fileConstant = ReadFileConstants()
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
        var key = request.Key?.Trim() ?? string.Empty;

        if (key.Length == 0)
        {
            result = AdminOperationResult<ConstantOverride>.Bad(
                "Ключ константы не может быть пустым"
            );
        }
        else if (key.Length > MaxKeyLength)
        {
            result = AdminOperationResult<ConstantOverride>.Bad(
                $"Ключ константы длиннее {MaxKeyLength} символов"
            );
        }
        else if (string.IsNullOrWhiteSpace(request.Value))
        {
            result = AdminOperationResult<ConstantOverride>.Bad(
                "Значение константы не может быть пустым"
            );
        }
        else if ((request.Value?.Length ?? 0) > MaxValueLength)
        {
            result = AdminOperationResult<ConstantOverride>.Bad(
                $"Значение константы длиннее {MaxValueLength} символов"
            );
        }
        else
        {
            try
            {
                await using var dbContext = await dbContextFactory.CreateDbContextAsync(
                    cancellationToken
                );
                var existing = await dbContext.ConstantOverrides.SingleOrDefaultAsync(
                    row => row.Key == key,
                    cancellationToken
                );

                // Новый ключ вне .constants завёл бы переопределение, которое
                // никто не прочитает. Существующая legacy-строка правится.
                if (existing is null && !IsKnownConstant(key))
                {
                    result = AdminOperationResult<ConstantOverride>.Bad(
                        $"Ключ '{key}' отсутствует в {ConstantsFileName}"
                    );
                }
                else
                {
                    var entry = existing ?? new ConstantOverride { Key = key };
                    entry.Value = request.Value;
                    entry.Description = request.Description;
                    entry.UpdatedAt = DateTime.UtcNow;

                    if (existing is null)
                    {
                        await dbContext.ConstantOverrides.AddAsync(entry, cancellationToken);
                    }
                    else
                    {
                        dbContext.ConstantOverrides.Update(entry);
                    }

                    await dbContext.SaveChangesAsync(cancellationToken);
                    await PublishChangedAsync(key, entry.Value ?? string.Empty, "updated");

                    businessActivity.Log(
                        new BusinessActivity
                        {
                            Category = "admin-constant-override",
                            Action = "upserted",
                            Outcome = BusinessActivityOutcome.Succeeded,
                            ActorType = "admin",
                            ActorDisplayName = "MARS.Admin",
                            Platform = "Admin",
                            SubjectType = "constant-override",
                            SubjectId = key,
                            Summary = existing is null
                                ? $"создано переопределение константы {key}"
                                : $"обновлено переопределение константы {key}",
                            Metadata = new Dictionary<string, string?>
                            {
                                ["operation"] = existing is null ? "created" : "updated",
                            },
                        }
                    );

                    result = AdminOperationResult<ConstantOverride>.Ok(
                        existing is null
                            ? $"Переопределение '{key}' создано"
                            : $"Переопределение '{key}' обновлено",
                        entry
                    );
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                logger.LogDebug("Сохранение переопределения {Key} отменено клиентом.", key);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Ошибка при сохранении переопределения {Key}", key);
                result = AdminOperationResult<ConstantOverride>.Bad(
                    $"Ошибка при сохранении переопределения: {ex.Message}"
                );
            }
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

        if (string.IsNullOrWhiteSpace(key))
        {
            result = AdminOperationResult<ConstantOverride>.Bad(
                "Ключ константы не может быть пустым"
            );
        }
        else if (string.IsNullOrWhiteSpace(request.Value))
        {
            result = AdminOperationResult<ConstantOverride>.Bad(
                "Значение константы не может быть пустым"
            );
        }
        else if ((request.Value?.Length ?? 0) > MaxValueLength)
        {
            result = AdminOperationResult<ConstantOverride>.Bad(
                $"Значение константы длиннее {MaxValueLength} символов"
            );
        }
        else
        {
            try
            {
                await using var dbContext = await dbContextFactory.CreateDbContextAsync(
                    cancellationToken
                );
                var entry = await dbContext.ConstantOverrides.SingleOrDefaultAsync(
                    row => row.Key == key,
                    cancellationToken
                );

                if (entry is null && !IsKnownConstant(key))
                {
                    result = AdminOperationResult<ConstantOverride>.Bad(
                        $"Ключ '{key}' отсутствует в {ConstantsFileName}"
                    );
                }
                else
                {
                    var created = entry is null;
                    entry ??= new ConstantOverride { Key = key };
                    entry.Value = request.Value;
                    entry.UpdatedAt = DateTime.UtcNow;

                    if (created)
                    {
                        await dbContext.ConstantOverrides.AddAsync(entry, cancellationToken);
                    }
                    else
                    {
                        dbContext.ConstantOverrides.Update(entry);
                    }

                    await dbContext.SaveChangesAsync(cancellationToken);
                    await PublishChangedAsync(key, entry.Value ?? string.Empty, "updated");

                    businessActivity.Log(
                        new BusinessActivity
                        {
                            Category = "admin-constant-override",
                            Action = "value-updated",
                            Outcome = BusinessActivityOutcome.Succeeded,
                            ActorType = "admin",
                            ActorDisplayName = "MARS.Admin",
                            Platform = "Admin",
                            SubjectType = "constant-override",
                            SubjectId = key,
                            Summary = $"обновлено значение переопределения {key}",
                        }
                    );

                    result = AdminOperationResult<ConstantOverride>.Ok(
                        $"Значение переопределения '{key}' обновлено",
                        entry
                    );
                }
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

        if (string.IsNullOrWhiteSpace(key))
        {
            result = AdminOperationResult.Bad("Ключ константы не может быть пустым");
        }
        else
        {
            try
            {
                await using var dbContext = await dbContextFactory.CreateDbContextAsync(
                    cancellationToken
                );
                var entry = await dbContext.ConstantOverrides.SingleOrDefaultAsync(
                    row => row.Key == key,
                    cancellationToken
                );

                if (entry is null)
                {
                    result = AdminOperationResult.Bad(
                        $"Переопределение для ключа '{key}' не найдено"
                    );
                }
                else
                {
                    dbContext.ConstantOverrides.Remove(entry);
                    await dbContext.SaveChangesAsync(cancellationToken);
                    await PublishChangedAsync(key, string.Empty, "deleted");

                    businessActivity.Log(
                        new BusinessActivity
                        {
                            Category = "admin-constant-override",
                            Action = "deleted",
                            Outcome = BusinessActivityOutcome.Succeeded,
                            ActorType = "admin",
                            ActorDisplayName = "MARS.Admin",
                            Platform = "Admin",
                            SubjectType = "constant-override",
                            SubjectId = key,
                            Summary = $"удалено переопределение константы {key}",
                        }
                    );

                    result = AdminOperationResult.Ok($"Переопределение '{key}' удалено");
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                logger.LogDebug("Удаление переопределения {Key} отменено клиентом.", key);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Ошибка при удалении переопределения {Key}", key);
                result = AdminOperationResult.Bad(
                    $"Ошибка при удалении переопределения: {ex.Message}"
                );
            }
        }

        return Ok(result);
    }

    /// <summary>
    /// Публикация не должна ронять уже сохранённую правку: брокер может быть
    /// недоступен, а значение к этому моменту закоммичено в базу.
    /// </summary>
    private async Task PublishChangedAsync(string key, string value, string changeKind)
    {
        if (messageBus is null)
        {
            return;
        }

        try
        {
            await messageBus.PublishAsync(
                new ConstantOverrideChangedEvent
                {
                    Key = key,
                    Value = value,
                    ChangeKind = changeKind,
                }
            );
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Не удалось опубликовать изменение переопределения константы {Key}",
                key
            );
        }
    }

    private bool IsKnownConstant(string key) =>
        ReadFileConstants()
            .Any(constant => string.Equals(constant.Key, key, StringComparison.Ordinal));

    private IReadOnlyList<FileConstant> ReadFileConstants()
    {
        var path = ResolveConstantsFile();

        if (path is null)
        {
            logger.LogWarning("Файл констант {FileName} не найден.", ConstantsFileName);
            return [];
        }

        try
        {
            return ParseConstants(System.IO.File.ReadAllLines(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(
                "Не удалось прочитать файл констант {Path} ({ExceptionType}).",
                path,
                ex.GetType().Name
            );
            return [];
        }
    }

    private string? ResolveConstantsFile()
    {
        var fileName = ConstantsFileName;

        if (!string.IsNullOrWhiteSpace(fileName))
        {
            var configuredPath = Path.IsPathRooted(fileName)
                ? fileName
                : Path.GetFullPath(fileName);

            if (System.IO.File.Exists(configuredPath))
            {
                return configuredPath;
            }

            logger.LogWarning("Файл констант {Path} из Constants:FileName не найден.", fileName);
        }

        return FindUpward(AppContext.BaseDirectory, fileName)
            ?? FindUpward(Directory.GetCurrentDirectory(), fileName);
    }

    private static string? FindUpward(string startPath, string fileName)
    {
        if (string.IsNullOrWhiteSpace(startPath))
        {
            return null;
        }

        var directory = new DirectoryInfo(startPath);

        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, fileName);

            if (System.IO.File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        return null;
    }

    /// <summary>
    /// Разбор тем же форматом, что и MSBuild-валидатор: <c>KEY=VALUE</c>,
    /// комментарии и пустые строки пропускаются, дубликат ключа не
    /// перезаписывает первый. Две строки комментария перед ключом дают
    /// описание и ссылку на C#.
    /// </summary>
    private static List<FileConstant> ParseConstants(IEnumerable<string> lines)
    {
        var result = new List<FileConstant>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var description = string.Empty;
        var csharpReference = string.Empty;

        foreach (var raw in lines)
        {
            var line = raw.Trim();

            if (line.Length == 0)
            {
                description = string.Empty;
                csharpReference = string.Empty;
                continue;
            }

            if (line.StartsWith('#'))
            {
                var comment = line.TrimStart('#').Trim();

                if (comment.StartsWith("Где в C#:", StringComparison.Ordinal))
                {
                    csharpReference = comment["Где в C#:".Length..].Trim();
                }
                else
                {
                    description = comment;
                }

                continue;
            }

            var separator = line.IndexOf('=');

            if (separator > 0)
            {
                var key = line[..separator].Trim();
                var value = line[(separator + 1)..].Trim();

                if (key.Length > 0 && value.Length > 0 && seen.Add(key))
                {
                    result.Add(new FileConstant(key, value, description, csharpReference));
                }
            }

            description = string.Empty;
            csharpReference = string.Empty;
        }

        return result;
    }

    private sealed record FileConstant(
        string Key,
        string Value,
        string Description,
        string CsharpReference
    );
}
