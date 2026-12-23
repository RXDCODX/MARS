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
public class RollKappaCommand(IMarsGrpcClient grpcClient, ILogger<RollKappaCommand>? logger = null)
    : BaseCommand
{
    public override string CommandName => "rollkappa";
    public override string Description => "Выполняет Эмодзи-рулетку для пользователя";
    public override bool IsAdminCommand => true;
    public override string[] Aliases => ["kapparoll"];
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
                    EmojiRoulette = new EmojiRouletteAlertCommandPayload
                    {
                        TwitchId = user.TwitchId,
                        Login = user.UserLogin ?? login,
                        Color = color ?? user.ChatColor ?? string.Empty,
                    },
                },
                cancellationToken
            );

            if (string.IsNullOrWhiteSpace(response.Result))
            {
                return CommandResult.Fail(
                    "Не удалось выполнить эмодзи-рулетку",
                    CommandErrorCode.TargetUnreachable
                );
            }

            return CommandResult.Ok(response.Result);
        }
        catch (RpcException ex)
        {
            logger?.LogWarning(ex, "Ошибка gRPC-вызова в команде {Command}", CommandName);
            return CommandResult.Fail(
                "Не удалось выполнить эмодзи-рулетку",
                CommandErrorCode.TargetUnreachable
            );
        }
    }
}
