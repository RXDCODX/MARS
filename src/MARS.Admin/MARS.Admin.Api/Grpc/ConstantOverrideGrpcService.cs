using Grpc.Core;
using MARS.Admin.Api.Services;
using MARS.Admin.Infrastructure.Postgres.Data;
using MARS.Shared.Contracts.Admin;
using Microsoft.EntityFrameworkCore;

namespace MARS.Admin.Api.Grpc;

/// <summary>
/// Выдача и запись runtime-переопределений констант.
/// </summary>
public sealed class ConstantOverrideGrpcService(
    IDbContextFactory<AdminDbContext> dbContextFactory,
    ConstantOverrideAdminService overrides
) : ConstantOverrideService.ConstantOverrideServiceBase
{
    public override async Task<ConstantOverridesReply> GetOverrides(
        GetConstantOverridesRequest request,
        ServerCallContext context
    )
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(
            context.CancellationToken
        );
        var rows = await dbContext
            .ConstantOverrides.AsNoTracking()
            .Where(row => row.Value != null)
            .OrderBy(row => row.Key)
            .ToListAsync(context.CancellationToken);

        var reply = new ConstantOverridesReply();

        foreach (var row in rows)
        {
            reply.Overrides.Add(
                new ConstantOverride { Key = row.Key, Value = row.Value ?? string.Empty }
            );
        }

        return reply;
    }

    public override async Task<ConstantOverride> SetOverride(
        SetConstantOverrideRequest request,
        ServerCallContext context
    )
    {
        try
        {
            var outcome = await overrides.UpsertAsync(
                request.Key,
                request.Value,
                request.Description,
                context.CancellationToken
            );

            return new ConstantOverride
            {
                Key = outcome.Override.Key,
                Value = outcome.Override.Value ?? string.Empty,
            };
        }
        catch (ConstantOverrideValidationException ex)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, ex.Message));
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            throw new RpcException(new Status(StatusCode.Cancelled, "Операция отменена"));
        }
        catch (Exception ex)
        {
            throw new RpcException(
                new Status(
                    StatusCode.Internal,
                    $"Ошибка при сохранении переопределения: {ex.Message}"
                )
            );
        }
    }
}
