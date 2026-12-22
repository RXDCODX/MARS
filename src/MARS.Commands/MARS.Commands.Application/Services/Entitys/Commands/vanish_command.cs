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
public class VanishCommand(IMarsGrpcClient grpcClient, ILogger<VanishCommand>? logger = null)
    : BaseCommand
{
    public override string CommandName => "vanish";

    public override string Description => "Скрывает сообщение пользователя на 1 секунду";

    public override bool IsAdminCommand => false;

    public override Platform[] AvailablePlatforms => [Platform.Twitch];

    public override async Task<CommandResult> ExecuteAsync(
        Dictionary<string, object> parameters,
        Platform platform = Platform.None,
        CancellationToken cancellationToken = default
    )
    {
        var userId = parameters.TryGetValue("userId", out var value)
            ? value?.ToString() ?? string.Empty
            : string.Empty;
        if (string.IsNullOrWhiteSpace(userId))
        {
            return CommandResult.Fail(
                "Не удалось определить пользователя.",
                CommandErrorCode.BadArguments
            );
        }

        try
        {
            var success = await grpcClient.Twitch.TimeoutUserAsync(userId, cancellationToken);
            return success
                ? CommandResult.Ok("Сообщение скрыто.")
                : CommandResult.Fail(
                    "Не удалось скрыть сообщение.",
                    CommandErrorCode.TargetUnreachable
                );
        }
        catch (RpcException ex)
        {
            logger?.LogWarning(ex, "Ошибка gRPC-вызова в команде {Command}", CommandName);
            return CommandResult.Fail(
                "Не удалось скрыть сообщение.",
                CommandErrorCode.TargetUnreachable
            );
        }
    }
}
