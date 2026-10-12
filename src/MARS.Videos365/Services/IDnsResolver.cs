using System.Net;
using System.Threading;
using System.Threading.Tasks;

namespace MARS.Videos365.Services;

/// <summary>
/// Резолвер DNS для проверки доступности сайта-источника.
/// </summary>
public interface IDnsResolver
{
    Task<IPAddress[]> GetHostAddressesAsync(
        string hostNameOrAddress,
        CancellationToken cancellationToken
    );
}
