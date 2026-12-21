using Grpc.Core;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Tekken.Application.Models;
using MARS.Tekken.Application.Ports;
using Microsoft.Extensions.Logging;
using static MARS.Shared.Constants.Tekken.GrpcSteamAuthTicketProviderConstants;

namespace MARS.Tekken.Infrastructure.Steam;

/// <summary>Получает Steam-тикет у MARS.Steam по внутреннему gRPC.</summary>
public sealed class GrpcSteamAuthTicketProvider(
    IMarsGrpcClient grpc,
    ILogger<GrpcSteamAuthTicketProvider> logger
) : ISteamAuthTicketProvider
{
    public async Task<SteamAuthTicket> GetTicketAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await grpc.SteamAuth.GetAuthSessionTicketAsync(
                TekkenAppId,
                cancellationToken
            );

            if (
                string.IsNullOrWhiteSpace(response.SteamId64)
                || string.IsNullOrWhiteSpace(response.TicketHex)
            )
            {
                throw new TekkenSteamException(
                    "MARS.Steam вернул пустой Steam-тикет. Проверьте вход в Steam."
                );
            }

            return new SteamAuthTicket(response.SteamId64, response.TicketHex);
        }
        catch (RpcException ex)
        {
            logger.LogWarning(
                ex,
                "MARS.Steam не выдал Steam-тикет для Tekken 8: {Status}",
                ex.StatusCode
            );

            throw new TekkenSteamException(
                ex.StatusCode switch
                {
                    StatusCode.PermissionDenied =>
                        "У Steam-аккаунта нет доступа к Tekken 8. Проверьте владение игрой или семейный доступ.",
                    StatusCode.FailedPrecondition =>
                        "MARS.Steam не подключён к Steam. Войдите в Steam в разделе «Steam».",
                    _ => "MARS.Steam временно недоступен. Попробуйте позже.",
                }
            );
        }
    }
}
