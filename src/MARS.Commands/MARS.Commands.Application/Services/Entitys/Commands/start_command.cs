using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Application.Services.Entitys.Commands;
using MARS.Shared.Constants.Twitch;
using MARS.Shared.Contracts;

namespace MARS.Commands.Application.Services.Entitys.Commands;

public class StartCommand : BaseCommand
{
    public override string CommandName => "start";
    public override string Description => "Стартовая команда";
    public override bool IsAdminCommand => false;

    public override Task<CommandResult> ExecuteAsync(
        Dictionary<string, object> parameters,
        Platform platform = Platform.None,
        CancellationToken cancellationToken = default
    )
    {
        return Task.FromResult(
            CommandResult.Ok(
                $$"""
                Привет! Это бот для интерактивного развлечения на твич канале https://twitch.tv/{{TwitchConstants.Channel}}.

                /commands или /c для списка доступных комманд.
                /help {команда} для информации о команде. 
                Пример пользования - /info
                """
            )
        );
    }
}
