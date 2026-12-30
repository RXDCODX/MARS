using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MARS.OBS.Infrastructure.Services;

public interface IObsWebSocketClient
{
    bool IsConnected { get; }

    Task ConnectAsync(CancellationToken cancellationToken = default);
    Task DisconnectAsync(CancellationToken cancellationToken = default);
    Task<JsonElement> RequestAsync(
        string requestType,
        object? requestData = null,
        CancellationToken cancellationToken = default
    );
}
