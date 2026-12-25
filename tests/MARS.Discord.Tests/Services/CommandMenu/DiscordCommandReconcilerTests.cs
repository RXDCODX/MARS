using MARS.Discord.Application.Models;
using MARS.Discord.Infrastructure.Services.CommandMenu;

namespace MARS.Discord.Tests.Services.CommandMenu;

public sealed class DiscordCommandReconcilerTests
{
    [Fact]
    public void PlanCreatesMissingUpdatesChangedAndDeletesStale()
    {
        var input = Option("input", false);
        var desired = new[]
        {
            Definition("help", "Новая справка", false, input),
            Definition("new", "Новая команда", false, input),
            Definition("admin", "Админская команда", true, input),
        };
        var existing = new[]
        {
            Snapshot(1, "help", "Старая справка", false, input),
            Snapshot(2, "admin", "Админская команда", false, input),
            Snapshot(3, "stale", "Устаревшая команда", false, input),
        };

        var plan = DiscordCommandReconciler.BuildPlan(existing, desired);

        Assert.Equal(["new"], plan.Create.Select(command => command.Name));
        Assert.Equal(["help", "admin"], plan.Update.Select(update => update.Desired.Name));
        Assert.Equal([3UL], plan.Delete.Select(command => command.Id));
    }

    [Fact]
    public void PlanIsEmptyWhenMenuMatches()
    {
        var input = Option("input", false);
        var desired = new[] { Definition("help", "Справка", false, input) };
        var existing = new[] { Snapshot(5, "help", "Справка", false, input) };

        var plan = DiscordCommandReconciler.BuildPlan(existing, desired);

        Assert.Empty(plan.Create);
        Assert.Empty(plan.Update);
        Assert.Empty(plan.Delete);
    }

    [Fact]
    public void PlanDetectsOptionAndPermissionChanges()
    {
        var desired = new[] { Definition("play", "Поиск трека", false, Option("query", true)) };
        var existing = new[] { Snapshot(7, "play", "Поиск трека", true, Option("query", false)) };

        var plan = DiscordCommandReconciler.BuildPlan(existing, desired);

        var update = Assert.Single(plan.Update);
        Assert.Equal(7UL, update.Existing.Id);
        Assert.Equal("query", update.Desired.Options[0].Name);
        Assert.True(update.Desired.Options[0].Required);
        Assert.False(update.Desired.IsAdmin);
    }

    [Fact]
    public void PlanTreatsNonStringOptionTypeAsChanged()
    {
        var desired = new[] { Definition("help", "Справка", false, Option("input", false)) };
        var existing = new[]
        {
            Snapshot(
                9,
                "help",
                "Справка",
                false,
                new DiscordCommandOptionDefinition(
                    "input",
                    "Аргументы команды",
                    false,
                    DiscordCommandOptionKind.Other
                )
            ),
        };

        var plan = DiscordCommandReconciler.BuildPlan(existing, desired);

        Assert.Single(plan.Update);
    }

    private static DiscordCommandDefinition Definition(
        string name,
        string description,
        bool isAdmin,
        params DiscordCommandOptionDefinition[] options
    ) => new(name, description, isAdmin, options);

    private static DiscordCommandSnapshot Snapshot(
        ulong id,
        string name,
        string description,
        bool isAdmin,
        params DiscordCommandOptionDefinition[] options
    ) => new(id, name, description, isAdmin, options);

    private static DiscordCommandOptionDefinition Option(string name, bool required) =>
        new(name, "Аргументы команды", required);
}
