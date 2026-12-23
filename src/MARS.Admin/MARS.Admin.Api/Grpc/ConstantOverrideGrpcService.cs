using Grpc.Core;
using MARS.Admin.Infrastructure.Postgres.Data;
using MARS.Shared.Contracts.Admin;
using Microsoft.EntityFrameworkCore;

namespace MARS.Admin.Api.Grpc;

/// <summary>
/// Выдача runtime-переопределений констант всем сервисам стенда.
/// </summary>
public sealed class ConstantOverrideGrpcService(IDbContextFactory<AdminDbContext> dbContextFactory)
    : ConstantOverrideService.ConstantOverrideServiceBase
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
}
