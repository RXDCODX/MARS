using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using MARS.Commands.Application.Services;
using MARS.Commands.Domain.Entities;
using MARS.Commands.Infrastructure.Postgres.Data;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Shared.Kernel.Observability;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MARS.Commands.Host.Services;

[ExcludeFromCodeCoverage]
public sealed class MediaDownloadReconciliationWorker(
    IServiceScopeFactory scopeFactory,
    IMarsGrpcClient grpcClient,
    MediaDownloadJobFinalizer finalizer,
    IBusinessActivityLogger businessActivity,
    ILogger<MediaDownloadReconciliationWorker> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var repository =
                    scope.ServiceProvider.GetRequiredService<ICommandExecutionRepository>();

                var stale = await repository.GetStaleRunningAsync(
                    TimeSpan.FromMinutes(1),
                    20,
                    stoppingToken
                );
                foreach (var execution in stale)
                {
                    if (string.IsNullOrWhiteSpace(execution.JobId))
                    {
                        continue;
                    }

                    if (!Guid.TryParse(execution.JobId, out var jobId))
                    {
                        continue;
                    }

                    try
                    {
                        var job = await grpcClient.MediaStorage.GetDownloadJobAsync(
                            new MARS.Shared.Contracts.MediaStorage.GetDownloadJobRequest
                            {
                                JobId = execution.JobId,
                            },
                            stoppingToken
                        );

                        if (job.Status is 2 or 3 or 4)
                        {
                            await finalizer.FinalizeFromJobAsync(jobId, job, stoppingToken);
                            businessActivity.Log(
                                new BusinessActivity
                                {
                                    Category = "media-download",
                                    Action = "job-reconciled",
                                    Outcome = BusinessActivityOutcome.Succeeded,
                                    ActorType = "system",
                                    Platform = execution.Platform,
                                    SubjectType = "media-download",
                                    SubjectId = execution.JobId,
                                    CorrelationId = execution.Id.ToString(),
                                    Summary = "зависшая задача загрузки завершена при сверке",
                                    Metadata = new Dictionary<string, string?>
                                    {
                                        ["reason"] = "stale-running",
                                        ["status"] = job.Status.ToString(),
                                    },
                                }
                            );
                        }
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(
                            ex,
                            "Reconciliation failed for execution {ExecutionId}",
                            execution.Id
                        );
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Media download reconciliation cycle failed");
            }

            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        }
    }
}
