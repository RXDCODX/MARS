using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Grpc.Core;
using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Application.Services.Entitys.Commands;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Shared.Contracts.Alerts.Control;
using Microsoft.Extensions.Logging;

namespace MARS.Commands.Application.Services.Entitys.Commands;

public class VipAlertCommand(IMarsGrpcClient grpcClient, ILogger<VipAlertCommand>? logger = null)
    : BaseCommand
{
    public override string CommandName => "vipalert";

    public override string Description => "Показывает VIP-алерт на оверлее";

    public override bool IsAdminCommand => true;

    public override Platform[] AvailablePlatforms =>
        [Platform.Api, Platform.Telegram, Platform.Twitch];

    public override CommandParameterInfo[] Parameters =>
        [
            new()
            {
                Name = "displayName",
                Description = "Ник зрителя для субтитров",
                Type = CommandParameterType.String,
                Required = true,
            },
        ];

    public override async Task<CommandResult> ExecuteAsync(
        Dictionary<string, object> parameters,
        Platform platform = Platform.None,
        CancellationToken cancellationToken = default
    )
    {
        var displayName = parameters.TryGetValue("displayName", out var value)
            ? (value as string)?.Trim()
            : null;
        if (string.IsNullOrWhiteSpace(displayName))
        {
            return CommandResult.Fail(
                "Необходимо указать имя зрителя",
                CommandErrorCode.BadArguments
            );
        }

        try
        {
            var response = await grpcClient.Alerts.InvokeCommandAsync(
                new InvokeAlertCommandRequest
                {
                    VipAlert = new VipAlertCommandPayload { DisplayName = displayName },
                },
                cancellationToken
            );
            return CommandResult.Ok(response.Result);
        }
        catch (RpcException ex)
        {
            logger?.LogWarning(ex, "Ошибка gRPC-вызова в команде {Command}", CommandName);
            return CommandResult.Fail(
                "Команда не выполнена: сервис недоступен.",
                CommandErrorCode.TargetUnreachable
            );
        }
    }
}
