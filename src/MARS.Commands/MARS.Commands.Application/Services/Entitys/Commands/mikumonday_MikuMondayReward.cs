using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Grpc.Core;
using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Application.Services.Entitys.Commands;
using MARS.Commands.Application.Services.Twitch;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Shared.Contracts.Alerts.Control;
using Microsoft.Extensions.Logging;

namespace MARS.Commands.Application.Services.Entitys.Commands;

[ExcludeFromCodeCoverage]
public class MikuMondayRewardCommand(
    IMarsGrpcClient grpcClient,
    ILogger<MikuMondayRewardCommand>? logger = null
) : BaseCommand
{
    public override string CommandName => "mikumonday";
    public override string Description =>
        "Ручная выдача Miku Monday: без очереди, по нику (или стример без параметра)";
    public override bool IsAdminCommand => true;
    public override Platform[] AvailablePlatforms =>
        [Platform.Telegram, Platform.Api, Platform.Twitch];

    public override CommandParameterInfo[] Parameters =>
        [
            new()
            {
                Name = "nickname",
                Description = "Никнейм пользователя Twitch. Если не указан — считается стримером",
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
        var nickname = parameters.TryGetValue("nickname", out var n) ? n as string : null;
        var isStreamer = string.IsNullOrWhiteSpace(nickname);

        string twitchId;
        string displayName;
        if (isStreamer)
        {
            twitchId = TwitchCaller.ResolveId(parameters) ?? "streamer";
            displayName = TwitchCaller.ResolveLogin(parameters) ?? "streamer";
        }
        else
        {
            var login = nickname!.Trim().TrimStart('@');
            var user = await grpcClient.Twitch.EnsureUserByLoginAsync(login, cancellationToken);
            if (user is null || string.IsNullOrWhiteSpace(user.TwitchId))
            {
                return CommandResult.Fail(
                    "Не удалось определить Twitch ID пользователя",
                    CommandErrorCode.BadArguments
                );
            }

            twitchId = user.TwitchId;
            displayName = user.DisplayName ?? user.UserLogin ?? login;
        }

        try
        {
            var response = await grpcClient.Alerts.InvokeCommandAsync(
                new InvokeAlertCommandRequest
                {
                    MikuMonday = new MikuMondayAlertCommandPayload
                    {
                        TwitchId = twitchId,
                        DisplayName = displayName,
                        IsStreamer = isStreamer,
                    },
                },
                cancellationToken
            );

            if (string.IsNullOrWhiteSpace(response.Result))
            {
                return CommandResult.Fail(
                    "Не удалось выполнить Miku Monday.",
                    CommandErrorCode.TargetUnreachable
                );
            }

            return CommandResult.Ok(response.Result);
        }
        catch (RpcException ex)
        {
            logger?.LogWarning(ex, "Ошибка gRPC-вызова в команде {Command}", CommandName);
            return CommandResult.Fail(
                "Не удалось выполнить Miku Monday.",
                CommandErrorCode.TargetUnreachable
            );
        }
    }
}
