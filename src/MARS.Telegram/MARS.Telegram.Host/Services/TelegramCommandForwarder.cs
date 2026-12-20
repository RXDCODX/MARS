using System.Diagnostics.CodeAnalysis;
using MARS.Commands.Models;
using MARS.Shared.Contracts.Messaging;
using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Infrastructure.MTProto.BotService;
using MARS.Telegram.Infrastructure.MTProto.Messaging;
using MARS.Telegram.Infrastructure.MTProto.Models;
using MARS.Telegram.Infrastructure.MTProto.PyroAlerts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Wolverine;

namespace MARS.Telegram.Host.Services;

/// <summary>
/// Принимает входящие сообщения Telegram, детектит команды (префикс «/») и
/// публикует запрос на выполнение в MARS.Commands.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class TelegramCommandForwarder(
    IOptions<TelegramConfiguration> options,
    IServiceScopeFactory scopeFactory,
    PyroAlertsChatState pyroAlertsChatState,
    ILogger<TelegramCommandForwarder> logger
) : ITelegramIncomingHandler
{
    public async Task HandleAsync(
        ITelegramBotConnection client,
        TelegramIncomingMessage message,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrWhiteSpace(message.Text))
        {
            return;
        }

        var text = message.Text.Trim();
        if (!text.StartsWith('/'))
        {
            return;
        }

        var parts = text.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return;
        }

        var commandName = parts[0].TrimStart('/').Split('@')[0].Trim();
        if (string.IsNullOrWhiteSpace(commandName))
        {
            return;
        }

        var input = parts.Length > 1 ? parts[1] : string.Empty;
        var isAdmin = options.Value.AdminIds.Contains(message.ChatId);

        if (commandName.Equals("pyrochat", StringComparison.OrdinalIgnoreCase))
        {
            await HandlePyroChatAsync(client, message, input, isAdmin, cancellationToken);
            return;
        }

        try
        {
            var senderId = message.SenderUserId ?? message.ChatId;
            TelegramUserProfile? profile = null;
            if (message.SenderUserId is not null)
            {
                try
                {
                    profile = await client.GetUserAsync(senderId, cancellationToken);
                }
                catch (Exception ex)
                {
                    logger.LogDebug(
                        ex,
                        "Не удалось получить профиль отправителя Telegram {UserId}",
                        senderId
                    );
                }
            }

            await using var scope = scopeFactory.CreateAsyncScope();
            var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
            await bus.PublishAsync(
                new CommandExecuteRequestedEvent
                {
                    Platform = CommandPlatform.Telegram,
                    CommandName = commandName,
                    Input = input,
                    IsAdmin = isAdmin,
                    IsModerator = false,
                    IsVip = false,
                    IsBroadcaster = false,
                    UserId = senderId.ToString(),
                    UserName = profile?.Username ?? string.Empty,
                    DisplayName = profile?.DisplayName ?? string.Empty,
                    ReplyTo = message.ChatId.ToString(),
                    SourceMessageId = message.MessageId.ToString(),
                }
            );
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Не удалось опубликовать запрос команды '{Command}'", commandName);
        }
    }

    /// <summary>
    /// Локальное управление лентой PyroAlerts: команда не уходит в MARS.Commands,
    /// потому что меняет состояние этого сервиса.
    /// </summary>
    private async Task HandlePyroChatAsync(
        ITelegramBotConnection client,
        TelegramIncomingMessage message,
        string input,
        bool isAdmin,
        CancellationToken cancellationToken
    )
    {
        if (message.ChatId != message.SenderUserId)
        {
            return;
        }

        if (!isAdmin)
        {
            await ReplyAsync(
                client,
                message,
                "Команда доступна только администраторам.",
                cancellationToken
            );
            return;
        }

        var action = input.Trim().ToLowerInvariant();
        var stopped = action switch
        {
            "on" => await pyroAlertsChatState.SetStoppedAsync(false, cancellationToken),
            "off" => await pyroAlertsChatState.SetStoppedAsync(true, cancellationToken),
            "status" or "" => await pyroAlertsChatState.IsStoppedAsync(cancellationToken),
            _ => (bool?)null,
        };

        var reply = stopped switch
        {
            null => "Использование: /pyrochat on|off|status",
            true => "PyroAlerts: приём из донатного чата остановлен.",
            false => "PyroAlerts: приём из донатного чата включён.",
        };

        await ReplyAsync(client, message, reply, cancellationToken);
    }

    private async Task ReplyAsync(
        ITelegramBotConnection client,
        TelegramIncomingMessage message,
        string text,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await client.SendTextAsync(message.Peer, text, null, cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Не удалось ответить на /pyrochat");
        }
    }
}
