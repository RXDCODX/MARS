using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using MARS.Admin.Domain.Entities;
using MARS.Admin.Infrastructure.Postgres.Data;
using MARS.Shared.Kernel.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MARS.Admin.Infrastructure.Postgres.Configuration;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class ConfigurationKeysBootstrapHostedService(
    IDbContextFactory<AdminDbContext> dbContextFactory,
    ILogger<ConfigurationKeysBootstrapHostedService> logger
) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var dbContext = await dbContextFactory.CreateDbContextAsync(
                cancellationToken
            );

            await EnsureEnvironmentVariableKeysAsync(dbContext, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при автоинициализации ключей конфигурации");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        var result = Task.CompletedTask;
        return result;
    }

    private async Task EnsureEnvironmentVariableKeysAsync(
        AdminDbContext dbContext,
        CancellationToken cancellationToken
    )
    {
        var existingKeys = await dbContext
            .EnvironmentVariables.AsNoTracking()
            .Select(e => e.Key)
            .ToListAsync(cancellationToken);
        var existingKeysHash = existingKeys.ToHashSet(StringComparer.Ordinal);

        var allVariables = Environment
            .GetEnvironmentVariables()
            .Cast<DictionaryEntry>()
            .Select(entry => new KeyValuePair<string, string?>(
                entry.Key?.ToString() ?? string.Empty,
                entry.Value?.ToString()
            ))
            .ToList();

        // Секреты намеренно не копируются в БД: таблица читается
        // неаутентифицированным GET /api/EnvironmentVariable (блокер №6).
        var environmentVariables = SecretValueFilter.Filter(allVariables);
        var skippedSecretCount = allVariables.Count - environmentVariables.Count();
        var missingVariables = new List<EnvironmentVariable>();

        foreach (var environmentVariable in environmentVariables)
        {
            var key = environmentVariable.Key;
            var value = environmentVariable.Value;

            if (string.IsNullOrWhiteSpace(key) || existingKeysHash.Contains(key))
            {
                continue;
            }

            missingVariables.Add(
                new EnvironmentVariable
                {
                    Key = key,
                    Value = value,
                    Description = "Автосоздано из переменных окружения",
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now,
                }
            );

            existingKeysHash.Add(key);
        }

        if (skippedSecretCount > 0)
        {
            logger.LogInformation(
                "Пропущено {Count} секретных переменных окружения при автозаполнении БД",
                skippedSecretCount
            );
        }

        if (missingVariables.Count > 0)
        {
            await dbContext.EnvironmentVariables.AddRangeAsync(missingVariables, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}
