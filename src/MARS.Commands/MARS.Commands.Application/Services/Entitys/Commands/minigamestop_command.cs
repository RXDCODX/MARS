using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Grpc.Core;
using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Application.Services.Entitys.Commands;
using MARS.Platform.Infrastructure.Grpc;
using Microsoft.Extensions.Logging;

namespace MARS.Commands.Application.Services.Entitys.Commands;

[ExcludeFromCodeCoverage]
public class MinigamestopCommand(
    IMarsGrpcClient grpcClient,
    ILogger<MinigamestopCommand>? logger = null
) : BaseCommand
{
    public override string CommandName => "minigamestop";

    public override string Description => "Останавливает все активные мини-игры";

    public override bool IsAdminCommand => true;

    public override Platform[] AvailablePlatforms => [Platform.Twitch];

    public override async Task<CommandResult> ExecuteAsync(
        Dictionary<string, object> parameters,
        Platform platform = Platform.None,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            await grpcClient.Twitch.CancelMiniGamesAsync(cancellationToken);
            return CommandResult.Ok("Все мини-игры остановлены.");
        }
        catch (RpcException ex)
        {
            logger?.LogWarning(ex, "Ошибка gRPC-вызова в команде {Command}", CommandName);
            return CommandResult.Fail(
                "Не удалось остановить мини-игры.",
                CommandErrorCode.TargetUnreachable
            );
        }
    }
}
