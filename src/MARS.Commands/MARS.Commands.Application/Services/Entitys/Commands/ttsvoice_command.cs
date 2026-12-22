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
public class TtsvoiceCommand(IMarsGrpcClient grpcClient, ILogger<TtsvoiceCommand>? logger = null)
    : BaseCommand
{
    public override string CommandName => "ttsvoice";

    public override string Description => "Переназначает голос TTS для пользователя";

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
            await grpcClient.Tts.ReassignVoiceAsync(userId, cancellationToken);
            return CommandResult.Ok("Голос TTS переназначен.");
        }
        catch (RpcException ex)
        {
            logger?.LogWarning(ex, "Ошибка gRPC-вызова в команде {Command}", CommandName);
            return CommandResult.Fail(
                "Не удалось переназначить голос TTS.",
                CommandErrorCode.TargetUnreachable
            );
        }
    }
}
