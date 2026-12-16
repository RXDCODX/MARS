using MARS.Shared.Contracts.Steam;

namespace MARS.Platform.Infrastructure.Grpc.Steam;

/// <summary>Запрос Steam auth session ticket у MARS.Steam.</summary>
public interface ISteamAuthApi
{
    Task<GetAuthSessionTicketResponse> GetAuthSessionTicketAsync(
        uint appId,
        CancellationToken cancellationToken = default
    );
}
