using System.Diagnostics.CodeAnalysis;
using DSharpPlus;
using DSharpPlus.Entities;
using DSharpPlus.EventArgs;
using MARS.Commands.Models;
using MARS.Discord.Application.Configuration;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Observability;
using MARS.Discord.Infrastructure.Services.Gateway;
using MARS.Discord.Infrastructure.Services.Interaction;
using MARS.Discord.Infrastructure.Services.PlayRequest;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Wolverine;
using static MARS.Shared.Constants.Discord.DiscordCommandMenuConstants;
using ServerDiscordConfiguration = MARS.Discord.Application.Configuration.DiscordConfiguration;

namespace MARS.Discord.Infrastructure.Services.CommandForwarder;

/// <summary>
/// Принимает сообщения Discord, детектит команды и публикует запрос на выполнение
/// в MARS.Commands. Админство определяется по конфигурации сервиса.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class DiscordCommandForwarderService(
    IDiscordGatewayService gatewayService,
    IOptions<ServerDiscordConfiguration> options,
    DiscordPlayRequestService playRequestService,
    DiscordSlashCommandHandler slashCommandHandler,
    IServiceScopeFactory scopeFactory,
    IBusinessActivityLogger businessActivity,
    ILogger<DiscordCommandForwarderService> logger
) : IHostedService
{
    private bool _registered;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!_registered)
        {
            gatewayService.RegisterMessageCreatedHandler(HandleMessageCreatedAsync);
            gatewayService.RegisterInteractionCreatedHandler(HandleInteractionCreatedAsync);
            _registered = true;
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task HandleInteractionCreatedAsync(
        DiscordClient client,
        InteractionCreatedEventArgs args
    )
    {
        if (args?.Interaction is null)
        {
            return;
        }

        try
        {
            await HandleInteractionAsync(
                args.Interaction,
                static interaction => new DSharpPlusInteractionSession(interaction),
                CancellationToken.None
            );
        }
        catch (Exception exception)
        {
            logger.LogError(
                "Ошибка обработки slash-команды: {Error}",
                DiscordLogSanitizer.Describe(exception)
            );
        }
    }

    internal async Task HandleInteractionAsync(
        DiscordInteraction? interaction,
        Func<DiscordInteraction, IDiscordInteractionSession> sessionFactory,
        CancellationToken cancellationToken
    )
    {
        if (interaction is null || interaction.Type != DiscordInteractionType.ApplicationCommand)
        {
            return;
        }

        var commandName = interaction.Data?.Name?.Trim() ?? string.Empty;
        if (
            commandName.Length == 0
            || commandName.Equals(PlayCommandName, StringComparison.OrdinalIgnoreCase)
        )
        {
            return;
        }

        var user = interaction.User;
        var isDirectMessage = interaction.GuildId is null;
        var isAdministrator = false;

        if (!isDirectMessage && interaction.Guild is not null && user is DiscordMember member)
        {
            try
            {
                isAdministrator = member.Permissions.HasPermission(DiscordPermission.Administrator);
            }
            catch (Exception exception)
            {
                logger.LogWarning(
                    "Не удалось определить права администратора Discord для пользователя {UserId}: {Error}",
                    member.Id,
                    DiscordLogSanitizer.Describe(exception)
                );
            }
        }

        var displayName = user is DiscordMember guildMember
            ? guildMember.DisplayName
            : user?.GlobalName ?? user?.Username ?? string.Empty;
        var invocation = new DiscordSlashCommandInvocation(
            commandName,
            ResolveSlashInput(interaction),
            isDirectMessage,
            isAdministrator,
            user?.Id ?? 0,
            user?.Username ?? string.Empty,
            displayName,
            interaction.ChannelId
        );

        await slashCommandHandler.HandleAsync(
            invocation,
            sessionFactory(interaction),
            cancellationToken
        );
    }

    private static string ResolveSlashInput(DiscordInteraction interaction)
    {
        var option = interaction.Data?.Options?.FirstOrDefault(candidate =>
            candidate.Name.Equals(InputOptionName, StringComparison.OrdinalIgnoreCase)
        );

        if (option is null)
        {
            return string.Empty;
        }

        return option.Value as string ?? option.RawValue ?? string.Empty;
    }

    private async Task HandleMessageCreatedAsync(DiscordClient client, MessageCreatedEventArgs args)
    {
        if (args.Author is null || args.Author.IsBot)
        {
            return;
        }

        var text = args.Message.Content ?? string.Empty;
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var prefixes = new[] { '/', '!' };
        if (!prefixes.Any(p => text.StartsWith(p)))
        {
            return;
        }

        var parts = text.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return;
        }

        var commandName = parts[0].TrimStart(prefixes).Trim();
        if (string.IsNullOrWhiteSpace(commandName))
        {
            return;
        }

        var input = parts.Length > 1 ? parts[1] : string.Empty;
        if (commandName.Equals("play", StringComparison.OrdinalIgnoreCase))
        {
            await playRequestService.TryHandleMessageAsync(client, args, CancellationToken.None);
            return;
        }

        var isAdmin = options.Value.AdminIdsArray.Contains(args.Author.Id);

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
            await bus.PublishAsync(
                new CommandExecuteRequestedEvent
                {
                    Platform = CommandPlatform.Discord,
                    CommandName = commandName,
                    Input = input,
                    IsAdmin = isAdmin,
                    IsModerator = false,
                    IsVip = false,
                    IsBroadcaster = false,
                    UserId = args.Author.Id.ToString(),
                    UserName = args.Author.Username ?? string.Empty,
                    DisplayName = args.Author.Username ?? string.Empty,
                    ReplyTo = args.Channel.Id.ToString(),
                    SourceMessageId = args.Message.Id.ToString(),
                }
            );

            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "discord-commands",
                    Action = "forwarded",
                    Outcome = BusinessActivityOutcome.Succeeded,
                    ActorType = "user",
                    ActorId = args.Author.Id.ToString(),
                    ActorDisplayName = args.Author.Username,
                    Platform = "Discord",
                    SubjectType = "command",
                    SubjectId = commandName,
                    Summary = $"переслал команду /{commandName}",
                    Metadata = new Dictionary<string, string?>
                    {
                        ["channelId"] = args.Channel.Id.ToString(),
                    },
                }
            );
        }
        catch (Exception ex)
        {
            logger.LogError(
                "Не удалось опубликовать запрос команды '{Command}': {Error}",
                commandName,
                DiscordLogSanitizer.Describe(ex)
            );
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "discord-commands",
                    Action = "forward-failed",
                    Outcome = BusinessActivityOutcome.Failed,
                    Level = BusinessActivityLevel.Error,
                    ActorType = "user",
                    ActorId = args.Author.Id.ToString(),
                    ActorDisplayName = args.Author.Username,
                    Platform = "Discord",
                    SubjectType = "command",
                    SubjectId = commandName,
                    Summary = $"не удалось переслать команду /{commandName}",
                    Metadata = new Dictionary<string, string?>
                    {
                        ["error"] = DiscordLogSanitizer.Describe(ex),
                    },
                }
            );
        }
    }
}
