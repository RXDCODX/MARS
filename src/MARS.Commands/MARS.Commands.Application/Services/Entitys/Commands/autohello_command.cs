using Grpc.Core;
using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Application.Services.Entitys.Commands;
using MARS.Commands.Application.Services.Twitch;
using MARS.Platform.Infrastructure.Grpc;
using Microsoft.Extensions.Logging;

namespace MARS.Commands.Application.Services.Entitys.Commands;

/// <summary>
/// Включение и выключение приветствия от супруга. Состояние хранится в
/// <c>MARS.WaifuGacha</c>, поэтому команда ходит туда по внутреннему API.
/// </summary>
public class AutoHelloCommand(IMarsGrpcClient grpcClient, ILogger<AutoHelloCommand>? logger = null)
    : BaseCommand
{
    public override string CommandName => "autohello";
    public override string Description => "Включить или выключить приветствие от супруга(и)";
    public override bool IsAdminCommand => false;
    public override Platform[] AvailablePlatforms => [Platform.Twitch];

    public override async Task<CommandResult> ExecuteAsync(
        Dictionary<string, object> parameters,
        Platform platform = Platform.None,
        CancellationToken cancellationToken = default
    )
    {
        var twitchId = TwitchCaller.ResolveId(parameters);

        if (string.IsNullOrWhiteSpace(twitchId))
        {
            return CommandResult.Fail(
                "Не удалось определить вашего пользователя.",
                CommandErrorCode.BadArguments
            );
        }

        bool enabled;
        try
        {
            enabled = await grpcClient.WaifuGacha.ToggleAutoHelloAsync(twitchId, cancellationToken);
        }
        catch (RpcException ex)
        {
            logger?.LogWarning(ex, "Ошибка gRPC-вызова в команде {Command}", CommandName);
            enabled = false;
        }

        return CommandResult.Ok(
            enabled ? "Приветствие от супруга(и) включено." : "Приветствие от супруга(и) выключено."
        );
    }
}
