using DSharpPlus.Entities;
using MARS.Discord.Application.Models;

namespace MARS.Discord.Infrastructure.Services.CommandMenu;

/// <summary>Преобразование моделей меню в типы DSharpPlus и обратно.</summary>
internal static class DiscordApplicationCommandMapper
{
    public static DiscordApplicationCommand ToApplicationCommand(
        DiscordCommandDefinition definition
    )
    {
        return new DiscordApplicationCommand(
            definition.Name,
            definition.Description,
            ToOptions(definition),
            defaultMemberPermissions: GetDefaultMemberPermissions(definition.IsAdmin)
        );
    }

    public static IReadOnlyList<DiscordApplicationCommandOption> ToOptions(
        DiscordCommandDefinition definition
    )
    {
        return definition
            .Options.Select(option => new DiscordApplicationCommandOption(
                option.Name,
                option.Description,
                option.Kind == DiscordCommandOptionKind.String
                    ? DiscordApplicationCommandOptionType.String
                    : throw new ArgumentOutOfRangeException(
                        nameof(option),
                        option.Kind,
                        "Каталог команд работает только со строковыми опциями."
                    ),
                option.Required
            ))
            .ToArray();
    }

    public static DiscordPermissions? GetDefaultMemberPermissions(bool isAdmin)
    {
        DiscordPermissions? result = null;

        if (isAdmin)
        {
            var permissions = DiscordPermissions.None;
            permissions.Add(DiscordPermission.Administrator);
            result = permissions;
        }

        return result;
    }

    public static DiscordCommandSnapshot ToSnapshot(DiscordApplicationCommand command)
    {
        var options = (command.Options ?? Array.Empty<DiscordApplicationCommandOption>())
            .Select(option => new DiscordCommandOptionDefinition(
                option.Name ?? string.Empty,
                option.Description ?? string.Empty,
                option.Required ?? false,
                option.Type == DiscordApplicationCommandOptionType.String
                    ? DiscordCommandOptionKind.String
                    : DiscordCommandOptionKind.Other
            ))
            .ToArray();
        var isAdmin =
            command.DefaultMemberPermissions is { } permissions
            && permissions.HasPermission(DiscordPermission.Administrator);

        return new DiscordCommandSnapshot(
            command.Id,
            command.Name ?? string.Empty,
            command.Description ?? string.Empty,
            isAdmin,
            options
        );
    }
}
