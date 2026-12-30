using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Grpc.Core;
using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Application.Services.Entitys.Commands;
using MARS.Platform.Infrastructure.Grpc;
using Microsoft.Extensions.Logging;

namespace MARS.Commands.Application.Services.Entitys.Commands;

[ExcludeFromCodeCoverage]
public class GameCommand(IMarsGrpcClient grpcClient, ILogger<GameCommand>? logger = null)
    : BaseCommand
{
    private const int MaxCandidates = 5;

    public override string CommandName => "game";

    public override string Description => "Показывает или меняет категорию трансляции";

    public override bool IsAdminCommand => true;

    public override Platform[] AvailablePlatforms =>
        [Platform.Twitch, Platform.Telegram, Platform.Api];

    public override string[] Aliases => [];

    public override CommandParameterInfo[] Parameters =>
        [
            new()
            {
                Name = "название_категории",
                Description = "Новое название категории трансляции",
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
        var newGame = parameters.TryGetValue("название_категории", out var value)
            ? value?.ToString()?.Trim() ?? string.Empty
            : string.Empty;

        try
        {
            if (string.IsNullOrWhiteSpace(newGame))
            {
                var currentGame = await grpcClient.Twitch.GetStreamGameAsync(cancellationToken);
                return CommandResult.Ok(
                    string.IsNullOrWhiteSpace(currentGame)
                        ? "Категория трансляции не задана."
                        : $"Текущая категория: {currentGame}"
                );
            }

            var result = await grpcClient.Twitch.ChangeStreamGameAsync(newGame, cancellationToken);
            if (result.Success)
            {
                return CommandResult.Ok(
                    $"Категория трансляции изменена: {result.GameName ?? newGame}"
                );
            }

            if (result.IsFailure)
            {
                return CommandResult.Fail(
                    "Не удалось изменить категорию трансляции.",
                    CommandErrorCode.TargetUnreachable
                );
            }

            if (result.Candidates.Count > 0)
            {
                var candidates = string.Join(", ", result.Candidates.Take(MaxCandidates));
                return CommandResult.Ok($"Точного совпадения нет. Похожие категории: {candidates}");
            }

            return CommandResult.Ok($"Категория не найдена: {newGame}");
        }
        catch (RpcException ex)
        {
            logger?.LogWarning(ex, "Ошибка gRPC-вызова в команде {Command}", CommandName);
            return CommandResult.Fail(
                "Не удалось получить или изменить категорию трансляции.",
                CommandErrorCode.TargetUnreachable
            );
        }
    }
}
