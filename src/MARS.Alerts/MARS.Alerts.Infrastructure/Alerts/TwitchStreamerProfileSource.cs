using Grpc.Core;
using MARS.Alerts.Application.Alerts;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Shared.Constants.Twitch;
using MARS.Twitch.Models;

namespace MARS.Alerts.Infrastructure.Alerts;

/// <summary>
/// Профиль стримера через gRPC MARS.Twitch (строка из twitch.TwitchUsers).
/// </summary>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class TwitchStreamerProfileSource(
    IMarsGrpcClient grpcClient,
    ILogger<TwitchStreamerProfileSource>? logger = null
) : IStreamerProfileSource
{
    public async Task<TwitchUserDto?> GetStreamerAsync(
        CancellationToken cancellationToken = default
    )
    {
        TwitchUserDto? profile;
        try
        {
            profile = await grpcClient.Twitch.GetStoredUserByLoginAsync(
                TwitchConstants.Channel,
                cancellationToken
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (RpcException ex)
        {
            logger?.LogWarning(
                ex,
                "Не удалось получить профиль стримера {Login} из MARS.Twitch",
                TwitchConstants.Channel
            );
            return null;
        }
        catch (Exception ex)
        {
            logger?.LogWarning(
                ex,
                "Не удалось получить профиль стримера {Login} из MARS.Twitch",
                TwitchConstants.Channel
            );
            return null;
        }

        return profile;
    }
}
