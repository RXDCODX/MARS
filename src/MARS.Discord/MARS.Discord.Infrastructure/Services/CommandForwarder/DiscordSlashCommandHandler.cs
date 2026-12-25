using System.Globalization;
using MARS.Commands.Models;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Observability;
using MARS.Discord.Infrastructure.Services.Interaction;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;
using static MARS.Shared.Constants.Discord.DiscordCommandMenuConstants;
using static MARS.Shared.Constants.Discord.DiscordInteractionConstants;

namespace MARS.Discord.Infrastructure.Services.CommandForwarder;

/// <summary>
/// Обрабатывает вызов нативной slash-команды Discord (кроме <c>/play</c>):
/// делает публичный defer, регистрирует correlation id → interaction и
/// публикует запрос команды в MARS.Commands. Право администратора определяется
/// только Discord-правом Administrator в гильдии; в личных сообщениях его нет.
/// </summary>
public sealed class DiscordSlashCommandHandler(
    IDiscordInteractionRegistry interactionRegistry,
    IServiceScopeFactory scopeFactory,
    IBusinessActivityLogger businessActivity,
    ILogger<DiscordSlashCommandHandler> logger
)
{
    public async Task HandleAsync(
        DiscordSlashCommandInvocation invocation,
        IDiscordInteractionSession session,
        CancellationToken cancellationToken
    )
    {
        var commandName = invocation.CommandName?.Trim() ?? string.Empty;

        if (
            commandName.Length == 0
            || commandName.Equals(PlayCommandName, StringComparison.OrdinalIgnoreCase)
        )
        {
            return;
        }

        var isAdmin = !invocation.IsDirectMessage && invocation.IsAdministrator;
        var correlationId = string.Empty;

        try
        {
            await session.DeferAsync(cancellationToken);
            correlationId = interactionRegistry.Register(session);

            await using var scope = scopeFactory.CreateAsyncScope();
            var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();

            await bus.PublishAsync(
                new CommandExecuteRequestedEvent
                {
                    Platform = CommandPlatform.Discord,
                    CommandName = commandName,
                    Input = invocation.Input ?? string.Empty,
                    IsAdmin = isAdmin,
                    IsModerator = false,
                    IsVip = false,
                    IsBroadcaster = false,
                    UserId = invocation.UserId.ToString(CultureInfo.InvariantCulture),
                    UserName = invocation.UserName ?? string.Empty,
                    DisplayName = invocation.DisplayName ?? string.Empty,
                    ReplyTo = invocation.ChannelId.ToString(CultureInfo.InvariantCulture),
                    SourceMessageId = string.Empty,
                    InteractionCorrelationId = correlationId,
                }
            );

            LogForwarded(invocation, commandName, isAdmin, correlationId);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            interactionRegistry.Remove(correlationId);

            throw;
        }
        catch (Exception exception)
        {
            interactionRegistry.Remove(correlationId);
            logger.LogError(
                "Не удалось обработать slash-команду '{Command}': {Error}",
                commandName,
                DiscordLogSanitizer.Describe(exception)
            );
            LogFailed(invocation, commandName, exception);
            await TryCompleteWithErrorAsync(session, correlationId);
        }
    }

    private void LogForwarded(
        DiscordSlashCommandInvocation invocation,
        string commandName,
        bool isAdmin,
        string correlationId
    )
    {
        businessActivity.Log(
            new BusinessActivity
            {
                Category = "discord-commands",
                Action = "forwarded",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "user",
                ActorId = invocation.UserId.ToString(CultureInfo.InvariantCulture),
                ActorDisplayName = invocation.DisplayName,
                Platform = "Discord",
                SubjectType = "command",
                SubjectId = commandName,
                CorrelationId = correlationId,
                Summary = $"переслал команду /{commandName}",
                Metadata = new Dictionary<string, string?>
                {
                    ["channelId"] = invocation.ChannelId.ToString(CultureInfo.InvariantCulture),
                    ["mode"] = "slash",
                    ["isAdmin"] = isAdmin ? "true" : "false",
                },
            }
        );
    }

    private void LogFailed(
        DiscordSlashCommandInvocation invocation,
        string commandName,
        Exception exception
    )
    {
        businessActivity.Log(
            new BusinessActivity
            {
                Category = "discord-commands",
                Action = "forward-failed",
                Outcome = BusinessActivityOutcome.Failed,
                Level = BusinessActivityLevel.Error,
                ActorType = "user",
                ActorId = invocation.UserId.ToString(CultureInfo.InvariantCulture),
                ActorDisplayName = invocation.DisplayName,
                Platform = "Discord",
                SubjectType = "command",
                SubjectId = commandName,
                Summary = $"не удалось переслать команду /{commandName}",
                Metadata = new Dictionary<string, string?>
                {
                    ["error"] = DiscordLogSanitizer.Describe(exception),
                },
            }
        );
    }

    private async Task TryCompleteWithErrorAsync(
        IDiscordInteractionSession session,
        string correlationId
    )
    {
        if (!string.IsNullOrWhiteSpace(correlationId))
        {
            interactionRegistry.Remove(correlationId);
        }

        try
        {
            await session.EditOriginalResponseAsync(PublishFailedText, CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogDebug(
                "Не удалось завершить interaction ошибкой: исходный ответ уже недоступен ({Error})",
                DiscordLogSanitizer.Describe(exception)
            );
        }
    }
}
