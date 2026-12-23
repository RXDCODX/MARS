using MARS.Admin.Domain.Entities;
using MARS.Admin.Infrastructure.Postgres.Data;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Kernel.Observability;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Wolverine;

namespace MARS.Admin.Api.Services;

/// <summary>
/// Чтение каталога констант и запись runtime-переопределений: общая логика
/// REST-контроллера и gRPC-сервиса Admin.
/// </summary>
public sealed class ConstantOverrideAdminService(
    IDbContextFactory<AdminDbContext> dbContextFactory,
    IBusinessActivityLogger businessActivity,
    IOptions<ConstantsOptions> constantsOptions,
    ILogger<ConstantOverrideAdminService> logger,
    IMessageBus? messageBus = null
)
{
    private const int MaxKeyLength = 200;
    private const int MaxValueLength = 4000;

    private string ConstantsFileName => constantsOptions.Value.FileName;

    internal async Task<UpsertOutcome> UpsertAsync(
        string? key,
        string? value,
        string? description,
        CancellationToken cancellationToken
    )
    {
        var normalizedKey = key?.Trim() ?? string.Empty;

        if (normalizedKey.Length == 0)
        {
            throw new ConstantOverrideValidationException("Ключ константы не может быть пустым");
        }

        if (normalizedKey.Length > MaxKeyLength)
        {
            throw new ConstantOverrideValidationException(
                $"Ключ константы длиннее {MaxKeyLength} символов"
            );
        }

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ConstantOverrideValidationException(
                "Значение константы не может быть пустым"
            );
        }

        if ((value?.Length ?? 0) > MaxValueLength)
        {
            throw new ConstantOverrideValidationException(
                $"Значение константы длиннее {MaxValueLength} символов"
            );
        }

        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var existing = await dbContext.ConstantOverrides.SingleOrDefaultAsync(
            row => row.Key == normalizedKey,
            cancellationToken
        );

        // Новый ключ вне .constants завёл бы переопределение, которое
        // никто не прочитает. Существующая legacy-строка правится.
        if (existing is null && !IsKnownConstant(normalizedKey))
        {
            throw new ConstantOverrideValidationException(
                $"Ключ '{normalizedKey}' отсутствует в {ConstantsFileName}"
            );
        }

        var entry = existing ?? new ConstantOverride { Key = normalizedKey };
        entry.Value = value;
        entry.Description = description;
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
        await PublishChangedAsync(normalizedKey, entry.Value ?? string.Empty, "updated");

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
                SubjectId = normalizedKey,
                Summary = existing is null
                    ? $"создано переопределение константы {normalizedKey}"
                    : $"обновлено переопределение константы {normalizedKey}",
                Metadata = new Dictionary<string, string?>
                {
                    ["operation"] = existing is null ? "created" : "updated",
                },
            }
        );

        return new UpsertOutcome(entry, existing is null);
    }

    internal async Task<ConstantOverride> UpdateValueAsync(
        string key,
        string? value,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new ConstantOverrideValidationException("Ключ константы не может быть пустым");
        }

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ConstantOverrideValidationException(
                "Значение константы не может быть пустым"
            );
        }

        if ((value?.Length ?? 0) > MaxValueLength)
        {
            throw new ConstantOverrideValidationException(
                $"Значение константы длиннее {MaxValueLength} символов"
            );
        }

        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var entry = await dbContext.ConstantOverrides.SingleOrDefaultAsync(
            row => row.Key == key,
            cancellationToken
        );

        if (entry is null && !IsKnownConstant(key))
        {
            throw new ConstantOverrideValidationException(
                $"Ключ '{key}' отсутствует в {ConstantsFileName}"
            );
        }

        var created = entry is null;
        entry ??= new ConstantOverride { Key = key };
        entry.Value = value;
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

        return entry;
    }

    internal async Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new ConstantOverrideValidationException("Ключ константы не может быть пустым");
        }

        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var entry = await dbContext.ConstantOverrides.SingleOrDefaultAsync(
            row => row.Key == key,
            cancellationToken
        );

        if (entry is null)
        {
            throw new ConstantOverrideValidationException(
                $"Переопределение для ключа '{key}' не найдено"
            );
        }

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
    }

    internal IReadOnlyList<FileConstant> ReadFileConstants()
    {
        var path = ResolveConstantsFile();

        if (path is null)
        {
            logger.LogWarning("Файл констант {FileName} не найден.", ConstantsFileName);
            return [];
        }

        try
        {
            return ParseConstants(File.ReadAllLines(path));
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

    private string? ResolveConstantsFile()
    {
        var fileName = ConstantsFileName;

        if (!string.IsNullOrWhiteSpace(fileName))
        {
            var configuredPath = Path.IsPathRooted(fileName)
                ? fileName
                : Path.GetFullPath(fileName);

            if (File.Exists(configuredPath))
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

            if (File.Exists(candidate))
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

    internal sealed record UpsertOutcome(ConstantOverride Override, bool Created);

    internal sealed record FileConstant(
        string Key,
        string Value,
        string Description,
        string CsharpReference
    );
}
