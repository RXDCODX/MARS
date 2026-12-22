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
public class AutomessageCommand(
    IMarsGrpcClient grpcClient,
    ILogger<AutomessageCommand>? logger = null
) : BaseCommand
{
    public override string CommandName => "automessage";

    public override string Description => "Отправляет одно автоматическое сообщение";

    public override bool IsAdminCommand => true;

    public override Platform[] AvailablePlatforms =>
        [Platform.Twitch, Platform.Api, Platform.Discord];

    public override async Task<CommandResult> ExecuteAsync(
        Dictionary<string, object> parameters,
        Platform platform = Platform.None,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            await grpcClient.Twitch.ExecuteAutoMessageAsync(cancellationToken);
            return CommandResult.Ok("Авто-сообщение отправлено.");
        }
        catch (RpcException ex)
        {
            logger?.LogWarning(ex, "Ошибка gRPC-вызова в команде {Command}", CommandName);
            return CommandResult.Fail(
                "Не удалось отправить авто-сообщение.",
                CommandErrorCode.TargetUnreachable
            );
        }
    }
}
