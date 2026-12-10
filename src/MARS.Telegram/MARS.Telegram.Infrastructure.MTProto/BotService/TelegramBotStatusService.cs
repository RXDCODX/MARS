using MARS.Telegram.Application.Models;
using MARS.Telegram.Application.Services;
using Microsoft.Extensions.Logging;

namespace MARS.Telegram.Infrastructure.MTProto.BotService;

/// <summary>
/// Реализация <see cref="ITelegramBotStatusService"/> поверх <see cref="ITelegramBotSession"/>.
/// </summary>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class TelegramBotStatusService(
    ITelegramBotSession session,
    ILogger<TelegramBotStatusService> logger
) : ITelegramBotStatusService
{
    public TelegramBotStatus GetStatus()
    {
        var snapshot = session.Snapshot;

        return new TelegramBotStatus
        {
            IsConnected = snapshot?.IsConnected ?? false,
            BotUserId = snapshot?.BotUserId,
            BotUsername = snapshot?.BotUsername,
            ErrorMessage = snapshot?.ErrorMessage,
            CheckedAtUtc = DateTime.UtcNow,
        };
    }

    /// <summary>
    /// Активная проверка: отключённого бота пробует поднять заново. Раньше метод
    /// лишь просил подключение у сессии, а та отдавала уже сохранённый мёртвый
    /// клиент — «проверить» ничего не проверяло.
    /// </summary>
    public async Task<TelegramBotStatus> CheckAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            if (session.State != TelegramConnectionState.Connected)
            {
                await session.ReconnectAsync(cancellationToken);
            }

            return GetStatus();
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Активная проверка подключения бота не удалась");

            return new TelegramBotStatus
            {
                IsConnected = false,
                ErrorMessage = e.Message,
                CheckedAtUtc = DateTime.UtcNow,
            };
        }
    }
}
