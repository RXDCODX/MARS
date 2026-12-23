using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MARS.Platform.Infrastructure.Grpc.Admin;

/// <summary>
/// Runtime-переопределения констант из MARS.Admin.
/// </summary>
public interface IAdminConstantOverrideApi
{
    Task<IReadOnlyDictionary<string, string>> GetOverridesAsync(
        CancellationToken cancellationToken = default
    );
}
