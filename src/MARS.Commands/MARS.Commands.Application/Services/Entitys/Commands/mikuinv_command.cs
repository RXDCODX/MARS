using Grpc.Core;
using MARS.Commands.Application.Services.Collections;
using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Application.Services.Entitys.Commands;
using MARS.Platform.Infrastructure.Grpc;
using Microsoft.Extensions.Logging;

namespace MARS.Commands.Application.Services.Entitys.Commands;

/// <summary>
/// Инвентарь собранных мику-модулей. Коллекция лежит в
/// <c>MARS.WaifuGacha</c>, а имя пользователя в логин превращается там же —
/// через справочник <c>MARS.TwitchCore</c>.
/// </summary>
public class MikuInventoryCommand(
    IMarsGrpcClient grpcClient,
    ILogger<MikuInventoryCommand>? logger = null
) : BaseCommand
{
    public override string CommandName => "mikuinv";
    public override string Description => "Показывает инвентарь мику-модулей";
    public override bool IsAdminCommand => false;
    public override Platform[] AvailablePlatforms =>
        [Platform.Twitch, Platform.Telegram, Platform.Api];

    public override CommandParameterInfo[] Parameters =>
        [
            new()
            {
                Name = "displayName",
                Description = "Имя пользователя (опционально)",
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
        var twitchId = await CollectionTargetResolver.ResolveAsync(
            parameters,
            grpcClient,
            cancellationToken,
            logger
        );

        if (twitchId.TwitchId is null && twitchId.Login is not null)
        {
            return CommandResult.Fail(
                $"Пользователь {twitchId.Login} не найден",
                CommandErrorCode.BadArguments
            );
        }

        if (twitchId.TwitchId is null)
        {
            return CommandResult.Fail(
                "Не удалось определить пользователя.",
                CommandErrorCode.BadArguments
            );
        }

        MARS.Shared.Contracts.Clients.CollectionInventory? inventory;
        try
        {
            inventory = await grpcClient.WaifuGacha.GetMikuInventoryAsync(
                twitchId.TwitchId!,
                cancellationToken
            );
        }
        catch (RpcException ex)
        {
            logger?.LogWarning(ex, "Ошибка gRPC-вызова в команде {Command}", CommandName);
            inventory = null;
        }

        if (inventory is null)
        {
            return CommandResult.Fail(
                "Не удалось получить инвентарь: сервис недоступен.",
                CommandErrorCode.TargetUnreachable
            );
        }

        return CommandResult.Ok(
            CollectionInventoryText.Format(
                twitchId.DisplayName ?? twitchId.TwitchId,
                CollectionInventoryView.From(inventory),
                "модулей"
            )
        );
    }
}
