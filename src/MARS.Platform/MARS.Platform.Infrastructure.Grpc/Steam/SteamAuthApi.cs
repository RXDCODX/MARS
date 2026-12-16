using Grpc.Net.ClientFactory;
using MARS.Shared.Contracts.Steam;

namespace MARS.Platform.Infrastructure.Grpc.Steam;

internal sealed class SteamAuthApi(GrpcClientFactory clientFactory) : ISteamAuthApi
{
    public Task<GetAuthSessionTicketResponse> GetAuthSessionTicketAsync(
        uint appId,
        CancellationToken cancellationToken = default
    )
    {
        var client = clientFactory.CreateClient<SteamAuthService.SteamAuthServiceClient>("Steam");

        return client
            .GetAuthSessionTicketAsync(
                new GetAuthSessionTicketRequest { AppId = appId },
                cancellationToken: cancellationToken
            )
            .ResponseAsync;
    }
}
