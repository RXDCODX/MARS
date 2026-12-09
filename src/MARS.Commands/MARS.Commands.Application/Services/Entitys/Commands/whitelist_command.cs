using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MARS.Commands.Application.Services.Entitys;
using MARS.Platform.Infrastructure.Grpc;

namespace MARS.Commands.Application.Services.Entitys.Commands;

[ExcludeFromCodeCoverage]
public class WhitelistCommand(IMarsGrpcClient grpcClient) : BaseCommand
{
    private readonly IMarsGrpcClient _grpcClient = grpcClient;

    public override string CommandName => "whitelist";

    public override string Description => "Показывает пользователей с доступом PyroAlerts";

    public override bool IsAdminCommand => true;

    public override Platform[] AvailablePlatforms => [Platform.Telegram, Platform.Api];

    public override async Task<CommandResult> ExecuteAsync(
        Dictionary<string, object> parameters,
        Platform platform = Platform.None,
        CancellationToken cancellationToken = default
    )
    {
        var entries = await _grpcClient.Telegram.Messages.GetWhitelistAsync(cancellationToken);
        if (entries.Count == 0)
        {
            return CommandResult.Ok("Список доступа PyroAlerts пуст.");
        }

        var lines = entries.Select(entry => $"{entry.Name} — {DescribeSource(entry.Source)}");
        return CommandResult.Ok("Доступ к PyroAlerts:\n" + string.Join('\n', lines));
    }

    private static string DescribeSource(string source) =>
        source switch
        {
            "manual" => "вручную",
            "chat" => "донатный чат",
            "manual+chat" => "вручную и чат",
            _ => source,
        };
}
