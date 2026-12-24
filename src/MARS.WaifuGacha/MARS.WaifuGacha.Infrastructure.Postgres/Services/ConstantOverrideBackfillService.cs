using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MARS.Platform.Infrastructure.Grpc.Admin;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;
using MARS.WaifuGacha.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MARS.WaifuGacha.Infrastructure.Postgres.Services;

/// <summary>
/// Переносит значения WaifuGachaRootState в переопределения MARS.Admin и
/// удаляет строки очереди только после успешной записи: при недоступности
/// Admin строки остаются до следующего запуска.
/// </summary>
public sealed class ConstantOverrideBackfillService(
    IDbContextFactory<WaifuDbContext> dbContextFactory,
    IAdminConstantOverrideApi adminOverrides,
    ILogger<ConstantOverrideBackfillService> logger,
    IConstantsOverrideApplier? overrideApplier = null
) : BackgroundService
{
    private const string ChangeKind = "updated";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            List<string> pendingKeys;
            Dictionary<string, string> pendingValues = new(StringComparer.Ordinal);

            await using (var dbContext = await dbContextFactory.CreateDbContextAsync(stoppingToken))
            {
                var rows = await dbContext
                    .ConstantOverrideBackfill.AsNoTracking()
                    .OrderBy(row => row.Key)
                    .ToListAsync(stoppingToken);

                pendingKeys = rows.Where(row =>
                        !string.IsNullOrWhiteSpace(row.Key) && !string.IsNullOrWhiteSpace(row.Value)
                    )
                    .Select(row => row.Key)
                    .ToList();

                foreach (
                    var row in rows.Where(row =>
                        !string.IsNullOrWhiteSpace(row.Key) && !string.IsNullOrWhiteSpace(row.Value)
                    )
                )
                {
                    pendingValues[row.Key] = row.Value;
                }
            }

            if (pendingKeys.Count == 0)
            {
                return;
            }

            var migratedKeys = new List<string>();

            foreach (var key in pendingKeys)
            {
                var value = pendingValues[key];

                try
                {
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(
                        stoppingToken
                    );
                    timeout.CancelAfter(TimeSpan.FromSeconds(5));
                    await adminOverrides.SetOverrideAsync(key, value, null, timeout.Token);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception)
                {
                    logger.LogWarning(
                        "Не удалось перенести переопределение константы {Key} в MARS.Admin ({ExceptionType}); строка остаётся до следующего запуска.",
                        key,
                        exception.GetType().Name
                    );
                    continue;
                }

                try
                {
                    overrideApplier?.Apply(key, value, ChangeKind);
                }
                catch (Exception exception)
                {
                    logger.LogWarning(
                        "Не удалось локально применить перенесённое переопределение {Key} ({ExceptionType}); значение сохранено в MARS.Admin.",
                        key,
                        exception.GetType().Name
                    );
                }

                migratedKeys.Add(key);
            }

            if (migratedKeys.Count == 0)
            {
                return;
            }

            await using var cleanupContext = await dbContextFactory.CreateDbContextAsync(
                stoppingToken
            );
            await cleanupContext
                .ConstantOverrideBackfill.Where(row => migratedKeys.Contains(row.Key))
                .ExecuteDeleteAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Штатная остановка хоста.
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                "Не удалось обработать очередь переноса переопределений констант ({ExceptionType}); строки остаются до следующего запуска.",
                exception.GetType().Name
            );
        }
    }
}
