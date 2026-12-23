using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;

/// <summary>
/// Источник runtime-переопределений констант (Admin по gRPC, своя база и т.п.).
/// </summary>
public interface IConstantsOverrideSource
{
    Task<IReadOnlyDictionary<string, string>> LoadAsync(CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<string, string>> RefreshAsync(CancellationToken cancellationToken);
}
