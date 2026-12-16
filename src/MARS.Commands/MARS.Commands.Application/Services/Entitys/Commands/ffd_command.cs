using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Application.Services.TekkenFrameData;

namespace MARS.Commands.Application.Services.Entitys.Commands;

/// <summary>
/// Расширенная фреймдата Tekken 8: <c>!ffd &lt;персонаж&gt; &lt;удар&gt;</c>.
/// </summary>
public class FfdCommand(ITekkenFrameDataService frameData) : BaseCommand
{
    public override string CommandName => "ffd";

    public override string Description =>
        "Показывает расширенную фреймдату Tekken 8: !ffd <персонаж> <удар>";

    public override bool IsAdminCommand => false;

    public override Platform[] AvailablePlatforms =>
        [Platform.Twitch, Platform.Telegram, Platform.Discord, Platform.Api];

    public override CommandParameterInfo[] Parameters =>
        [
            new()
            {
                Name = "character",
                Description = "Имя персонажа (может состоять из нескольких слов)",
                Type = CommandParameterType.String,
                Required = true,
            },
            new()
            {
                Name = "move",
                Description = "Команда удара",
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
        var query = TekkenFrameDataCommandText.JoinQuery(parameters);

        if (string.IsNullOrWhiteSpace(query))
        {
            return TekkenFrameDataCommandText.ToCommandResult(
                new TekkenFrameDataLookupResult
                {
                    Status = TekkenFrameDataLookupStatus.BadArguments,
                },
                full: true,
                CommandName
            );
        }

        var result = await frameData.FindMoveAsync(query, cancellationToken);
        return TekkenFrameDataCommandText.ToCommandResult(result, full: true, CommandName);
    }
}
