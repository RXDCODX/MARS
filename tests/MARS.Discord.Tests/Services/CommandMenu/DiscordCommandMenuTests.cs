using DSharpPlus.Entities;
using MARS.Discord.Application.Models;
using MARS.Discord.Infrastructure.Services.CommandMenu;
using MARS.Shared.Constants.Discord;
using Contracts = MARS.Shared.Contracts.Commands.Catalog;

namespace MARS.Discord.Tests.Services.CommandMenu;

/// <summary>
/// Приведение каталога MARS.Commands к ограничениям нативных slash-команд
/// Discord: имя 1–32 из [a-z0-9_-], описание 1–100, не больше 100 команд,
/// встроенная /play с обязательной опцией query.
/// </summary>
public sealed class DiscordCommandMenuTests
{
    [Fact]
    public void MenuIncludesPlayAndNormalizesCatalogCommands()
    {
        var menu = DiscordCommandMenu.Build([
            Command("Help", "Справка по командам"),
            Command("/Sound-Request", "Текущий трек"),
        ]);

        Assert.Equal(["play", "help", "sound-request"], menu.Commands.Select(c => c.Name));
        Assert.Empty(menu.Rejected);

        var play = menu.Commands[0];
        Assert.Equal("query", Assert.Single(play.Options).Name);
        Assert.True(play.Options[0].Required);

        var help = menu.Commands[1];
        var input = Assert.Single(help.Options);
        Assert.Equal("input", input.Name);
        Assert.False(input.Required);
        Assert.False(help.IsAdmin);
    }

    [Fact]
    public void MenuKeepsAdminCommands()
    {
        var menu = DiscordCommandMenu.Build([
            Command("help", "Справка по командам"),
            Command("whitelist", "Пользователи PyroAlerts", isAdmin: true),
        ]);

        var admin = Assert.Single(menu.Commands, command => command.Name == "whitelist");
        Assert.True(admin.IsAdmin);
        Assert.Single(admin.Options, option => option.Name == "input");
    }

    [Fact]
    public void MenuRejectsInvalidNames()
    {
        var tooLong = new string('a', DiscordCommandMenuConstants.MaxCommandLength + 1);
        var menu = DiscordCommandMenu.Build([
            Command("with space", "Пробел в имени"),
            Command("привет", "Кириллица в имени"),
            Command(tooLong, "Слишком длинное имя"),
            Command("$bad", "Знак доллара"),
        ]);

        Assert.Equal(["play"], menu.Commands.Select(command => command.Name));
        Assert.Equal(4, menu.Rejected.Count);
    }

    [Fact]
    public void MenuRejectsEmptyAndLongDescriptionsInsteadOfReplacingOrTruncating()
    {
        var menu = DiscordCommandMenu.Build([
            Command("empty", "  "),
            Command("long", new string('я', DiscordCommandMenuConstants.MaxDescriptionLength + 1)),
        ]);

        Assert.Equal(["play"], menu.Commands.Select(command => command.Name));
        Assert.Equal(2, menu.Rejected.Count);
        Assert.All(
            menu.Rejected,
            reason => Assert.Contains("описание", reason, StringComparison.Ordinal)
        );
    }

    [Fact]
    public void MenuAcceptsDescriptionAtLimit()
    {
        var description = new string('я', DiscordCommandMenuConstants.MaxDescriptionLength);
        var menu = DiscordCommandMenu.Build([Command("limit", description)]);

        var command = Assert.Single(menu.Commands, command => command.Name == "limit");
        Assert.Equal(description, command.Description);
        Assert.Empty(menu.Rejected);
    }

    [Fact]
    public void MenuAllowsOneBadRecordWithoutBlockingGoodOnes()
    {
        var menu = DiscordCommandMenu.Build([
            Command("good", "Хорошее описание"),
            Command("bad name", "Плохое имя"),
            Command("duplicate", "Первая команда"),
            Command("Duplicate", "Вторая команда"),
        ]);

        Assert.Contains(menu.Commands, command => command.Name == "good");
        Assert.Contains(menu.Commands, command => command.Name == "duplicate");
        Assert.Equal(2, menu.Rejected.Count);
    }

    [Fact]
    public void MenuRejectsDuplicateNamesIgnoringCase()
    {
        var menu = DiscordCommandMenu.Build([
            Command("help", "Справка по командам"),
            Command("Help", "Ещё одна справка"),
            Command("play", "Своё описание play"),
        ]);

        Assert.Equal(["play", "help"], menu.Commands.Select(command => command.Name));
        Assert.Single(menu.Rejected);
    }

    [Fact]
    public void MenuIsLimitedByHundredCommandsIncludingPlay()
    {
        var catalog = Enumerable
            .Range(0, DiscordCommandMenuConstants.MaxCommands + 20)
            .Select(index => Command($"command{index}", "Описание команды"));

        var menu = DiscordCommandMenu.Build(catalog);

        Assert.Equal(DiscordCommandMenuConstants.MaxCommands, menu.Commands.Count);
        // Встроенная /play занимает один из ста слотов, поэтому из 120 записей
        // каталога принимаются 99, а 21 отклоняется по лимиту.
        Assert.Equal(
            21,
            menu.Rejected.Count(reason => reason.Contains("сверх лимита", StringComparison.Ordinal))
        );
    }

    [Fact]
    public void MapperPublishesAdminPermissionsAndRequiredPlayQuery()
    {
        var menu = DiscordCommandMenu.Build([
            Command("whitelist", "Пользователи PyroAlerts", isAdmin: true),
        ]);

        var play = DiscordApplicationCommandMapper.ToApplicationCommand(menu.Commands[0]);
        var admin = DiscordApplicationCommandMapper.ToApplicationCommand(menu.Commands[1]);

        Assert.Null(play.DefaultMemberPermissions);
        Assert.True(play.Options[0].Required);
        Assert.Equal("query", play.Options[0].Name);
        Assert.NotNull(admin.DefaultMemberPermissions);
        Assert.True(admin.DefaultMemberPermissions!.Value.HasFlag(DiscordPermission.Administrator));
        Assert.Equal("input", admin.Options[0].Name);
        Assert.False(admin.Options[0].Required);
    }

    [Fact]
    public void MapperReadsExistingCommandIntoSnapshot()
    {
        var permissions = DiscordPermissions.None;
        permissions.Add(DiscordPermission.Administrator);
        var command = new DiscordApplicationCommand(
            "whitelist",
            "Пользователи PyroAlerts",
            [
                new DiscordApplicationCommandOption(
                    "input",
                    "Аргументы команды",
                    DiscordApplicationCommandOptionType.String,
                    false
                ),
            ],
            defaultMemberPermissions: permissions
        );
        typeof(DiscordApplicationCommand)
            .GetProperty(nameof(DiscordApplicationCommand.Id))!
            .SetValue(command, 777UL);

        var snapshot = DiscordApplicationCommandMapper.ToSnapshot(command);

        Assert.Equal(777UL, snapshot.Id);
        Assert.Equal("whitelist", snapshot.Name);
        Assert.True(snapshot.IsAdmin);
        var option = Assert.Single(snapshot.Options);
        Assert.Equal("input", option.Name);
        Assert.Equal(DiscordCommandOptionKind.String, option.Kind);
        Assert.False(option.Required);
    }

    private static Contracts.DiscordCommand Command(
        string name,
        string description,
        bool isAdmin = false
    ) =>
        new()
        {
            Name = name,
            Description = description,
            IsAdmin = isAdmin,
        };
}
