using Grpc.Core;
using MARS.Shared.Contracts.Steam;
using MARS.Steam.Application.Ports;

namespace MARS.Steam.Api.Grpc;

/// <summary>Внутренняя выдача Steam-тикета (например, для MARS.Tekken).</summary>
public sealed class SteamAuthGrpcService(ISteamAuthTicketProvider tickets)
    : SteamAuthService.SteamAuthServiceBase
{
    public override async Task<GetAuthSessionTicketResponse> GetAuthSessionTicket(
        GetAuthSessionTicketRequest request,
        ServerCallContext context
    )
    {
        if (request.AppId == 0)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "app_id обязателен."));
        }

        var result = await tickets.GetAuthSessionTicketAsync(
            request.AppId,
            context?.CancellationToken ?? CancellationToken.None
        );

        return result.Status switch
        {
            SteamAuthTicketStatus.Ok => new GetAuthSessionTicketResponse
            {
                SteamId64 = result.SteamId64 ?? string.Empty,
                TicketHex = result.TicketHex ?? string.Empty,
            },
            SteamAuthTicketStatus.NotConnected => throw new RpcException(
                new Status(
                    StatusCode.FailedPrecondition,
                    result.Error ?? "MARS.Steam не подключён к Steam."
                )
            ),
            SteamAuthTicketStatus.NoAccess => throw new RpcException(
                new Status(
                    StatusCode.PermissionDenied,
                    result.Error ?? "У Steam-аккаунта нет доступа к игре."
                )
            ),
            _ => throw new RpcException(
                new Status(
                    StatusCode.Unavailable,
                    result.Error ?? "MARS.Steam не смог выдать тикет."
                )
            ),
        };
    }
}
