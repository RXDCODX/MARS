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
public class SrCommand(IMarsGrpcClient grpcClient, ILogger<SrCommand>? logger = null) : BaseCommand
{
    public override string CommandName => "sr";

    public override string Description =>
        "Добавляет трек в очередь SoundRequest. Доступные платформы: YouTube, SoundCloud, Я.Музыка, Spotify (c fallback на YouTube)";

    public override bool IsAdminCommand => false;

    public override Platform[] AvailablePlatforms => [Platform.Twitch, Platform.Api];

    public override CommandParameterInfo[] Parameters =>
        [
            new()
            {
                Name = "query",
                Description = "URL или поисковый запрос",
                Type = CommandParameterType.String,
                Required = true,
            },
        ];

    public override string[] Aliases => ["soundrequest"];

    public override async Task<CommandResult> ExecuteAsync(
        Dictionary<string, object> parameters,
        Platform platform = Platform.None,
        CancellationToken cancellationToken = default
    )
    {
        var query = parameters.TryGetValue("query", out var queryValue)
            ? queryValue?.ToString()?.Trim() ?? string.Empty
            : string.Empty;
        var userId = parameters.TryGetValue("userId", out var userValue)
            ? userValue?.ToString() ?? string.Empty
            : string.Empty;
        var displayName = parameters.TryGetValue("displayName", out var displayNameValue)
            ? displayNameValue?.ToString()?.Trim() ?? string.Empty
            : string.Empty;
        if (string.IsNullOrWhiteSpace(displayName))
        {
            displayName = parameters.TryGetValue("username", out var usernameValue)
                ? usernameValue?.ToString()?.Trim() ?? string.Empty
                : string.Empty;
        }

        if (string.IsNullOrWhiteSpace(query) || string.IsNullOrWhiteSpace(userId))
        {
            return CommandResult.Fail(
                "Не указан трек или пользователь.",
                CommandErrorCode.BadArguments
            );
        }

        try
        {
            var text = await grpcClient.SoundRequest.AddTrackAsync(
                query,
                userId,
                cancellationToken,
                displayName
            );
            return CommandResult.Ok(
                string.IsNullOrWhiteSpace(text) ? "Трек добавлен в очередь." : text
            );
        }
        catch (RpcException ex)
        {
            logger?.LogWarning(ex, "Ошибка gRPC-вызова в команде {Command}", CommandName);
            return CommandResult.Fail(
                "Не удалось добавить трек.",
                CommandErrorCode.TargetUnreachable
            );
        }
    }
}
