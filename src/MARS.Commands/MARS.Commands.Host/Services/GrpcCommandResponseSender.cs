using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MARS.Commands.Application.Services;
using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Domain.Entities;
using MARS.Platform.Infrastructure.Grpc;

namespace MARS.Commands.Host.Services;

[ExcludeFromCodeCoverage]
public sealed class GrpcCommandResponseSender(IMarsGrpcClient grpcClient) : ICommandResponseSender
{
    public async Task SendAsync(
        CommandExecution execution,
        string responsePayload,
        CancellationToken cancellationToken
    )
    {
        var payload = JsonSerializer.Deserialize<CommandResponsePayload>(responsePayload);
        if (payload is null)
        {
            return;
        }

        payload = payload with
        {
            CallerId = string.IsNullOrWhiteSpace(payload.CallerId)
                ? execution.CallerId
                : payload.CallerId,
            CallerUserName = string.IsNullOrWhiteSpace(payload.CallerUserName)
                ? execution.CallerUserName
                : payload.CallerUserName,
            CallerDisplayName = string.IsNullOrWhiteSpace(payload.CallerDisplayName)
                ? execution.CallerDisplayName
                : payload.CallerDisplayName,
            InteractionCorrelationId = string.IsNullOrWhiteSpace(payload.InteractionCorrelationId)
                ? execution.InteractionCorrelationId
                : payload.InteractionCorrelationId,
        };

        await new CommandResponseDelivery(grpcClient).SendAsync(payload, cancellationToken);
    }
}
