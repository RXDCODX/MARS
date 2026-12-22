using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Grpc.Core;
using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Application.Services.Entitys.Commands;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Shared.Contracts.Alerts.Control;
using Microsoft.Extensions.Logging;

namespace MARS.Commands.Application.Services.Entitys.Commands;

[ExcludeFromCodeCoverage]
public class RollWaifuCommand(IMarsGrpcClient grpcClient, ILogger<RollWaifuCommand>? logger = null)
    : BaseCommand
{
    public override string CommandName => "rollwaifu";
    public override string Description => "Выполняет вайфу-ролл для пользователя";
    public override bool IsAdminCommand => true;
    public override string[] Aliases => ["waifuroll"];
    public override Platform[] AvailablePlatforms =>
        [Platform.Telegram, Platform.Api, Platform.Twitch];

    public override CommandParameterInfo[] Parameters =>
        [
            new()
            {
                Name = "targetLogin",
                Description = "Логин пользователя",
                Type = CommandParameterType.String,
                Required = true,
            },
            new()
            {
                Name = "color",
                Description = "Цвет пользователя",
                Type = CommandParameterType.String,
                Required = false,
            },
        ];

    public override async Task<CommandResult> ExecuteAsync(
        Dictionary<string, object> parameters,
        Platform platform = Platform.None,
        CancellationToken cancellationToken = default
    )
    {
        if (!parameters.TryGetValue("targetLogin", out var loginObj))
        {
            return CommandResult.Fail(
                "Необходимо указать имя пользователя",
                CommandErrorCode.BadArguments
            );
        }

        var login = (loginObj as string ?? "").Trim().TrimStart('@');
        if (string.IsNullOrWhiteSpace(login))
        {
            return CommandResult.Fail(
                "Необходимо указать имя пользователя",
                CommandErrorCode.BadArguments
            );
        }

        var color = parameters.TryGetValue("color", out var colorObj)
            ? (colorObj as string)?.Trim()
            : null;

        var user = await grpcClient.Twitch.EnsureUserByLoginAsync(login, cancellationToken);
        if (user is null || string.IsNullOrWhiteSpace(user.TwitchId))
        {
            return CommandResult.Fail(
                "Не удалось определить Twitch ID пользователя",
                CommandErrorCode.BadArguments
            );
        }

        try
        {
            var response = await grpcClient.Alerts.InvokeCommandAsync(
                new InvokeAlertCommandRequest
                {
                    WaifuRoll = new WaifuRollAlertCommandPayload
                    {
                        TwitchId = user.TwitchId,
                        HostName = user.DisplayName ?? user.UserLogin ?? login,
                        Color = color ?? user.ChatColor,
                    },
                },
                cancellationToken
            );

            if (string.IsNullOrWhiteSpace(response.Result))
            {
                return CommandResult.Fail(
                    "Не удалось выполнить вайфу-ролл",
                    CommandErrorCode.TargetUnreachable
                );
            }

            return CommandResult.Ok(response.Result);
        }
        catch (RpcException ex)
        {
            logger?.LogWarning(ex, "Ошибка gRPC-вызова в команде {Command}", CommandName);
            return CommandResult.Fail(
                "Не удалось выполнить вайфу-ролл",
                CommandErrorCode.TargetUnreachable
            );
        }
    }
}
