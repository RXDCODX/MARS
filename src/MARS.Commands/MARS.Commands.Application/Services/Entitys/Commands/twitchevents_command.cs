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
public class TwitcheventsCommand(
    IMarsGrpcClient grpcClient,
    ILogger<TwitcheventsCommand>? logger = null
) : BaseCommand
{
    public override string CommandName => "twitchevents";

    public override string Description => "Показывает активные EventSub-подписки Twitch";

    public override bool IsAdminCommand => true;

    public override Platform[] AvailablePlatforms => [Platform.Telegram, Platform.Api];

    public override async Task<CommandResult> ExecuteAsync(
        Dictionary<string, object> parameters,
        Platform platform = Platform.None,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var text = await grpcClient.Twitch.GetEventSubSubscriptionsAsync(cancellationToken);
            return CommandResult.Ok(
                string.IsNullOrWhiteSpace(text) ? "Активных EventSub-подписок нет." : text
            );
        }
        catch (RpcException ex)
        {
            logger?.LogWarning(ex, "Ошибка gRPC-вызова в команде {Command}", CommandName);
            return CommandResult.Fail(
                "Не удалось получить EventSub-подписки.",
                CommandErrorCode.TargetUnreachable
            );
        }
    }
}
