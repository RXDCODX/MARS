using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Grpc.Net.ClientFactory;
using MARS.Shared.Contracts.Admin;

namespace MARS.Platform.Infrastructure.Grpc.Admin;

[ExcludeFromCodeCoverage]
internal sealed class AdminConstantOverrideApi(GrpcClientFactory clientFactory)
    : IAdminConstantOverrideApi
{
    public async Task<IReadOnlyDictionary<string, string>> GetOverridesAsync(
        CancellationToken cancellationToken = default
    )
    {
        var reply = await clientFactory
            .CreateClient<ConstantOverrideService.ConstantOverrideServiceClient>("Admin")
            .GetOverridesAsync(
                new GetConstantOverridesRequest(),
                cancellationToken: cancellationToken
            )
            .ResponseAsync;

        var values = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var entry in reply.Overrides)
        {
            values[entry.Key] = entry.Value;
        }

        return values;
    }

    public async Task SetOverrideAsync(
        string key,
        string value,
        string? description,
        CancellationToken cancellationToken = default
    )
    {
        await clientFactory
            .CreateClient<ConstantOverrideService.ConstantOverrideServiceClient>("Admin")
            .SetOverrideAsync(
                new SetConstantOverrideRequest
                {
                    Key = key,
                    Value = value,
                    Description = description ?? string.Empty,
                },
                cancellationToken: cancellationToken
            )
            .ResponseAsync;
    }
}
