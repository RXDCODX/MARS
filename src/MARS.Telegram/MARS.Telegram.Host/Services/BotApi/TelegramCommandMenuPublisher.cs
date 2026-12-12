using MARS.Platform.Infrastructure.Grpc;
using MARS.Telegram.Application.Configuration;
using Microsoft.Extensions.Options;

namespace MARS.Telegram.Host.Services.BotApi;

/// <summary>
/// Собирает меню из каталога MARS.Commands и публикует его через Bot API.
/// </summary>
public sealed class TelegramCommandMenuPublisher(
    IMarsGrpcClient grpcClient,
    TelegramBotApiClient botApiClient,
    IOptions<TelegramConfiguration> configuration,
    ILogger<TelegramCommandMenuPublisher> logger
) : ITelegramCommandMenuPublisher
{
    public async Task PublishAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(configuration.Value.BotToken))
        {
            // Без токена вызов невозможен, и повторять его бессмысленно: это
            // настройка, а не временная ошибка.
            logger.LogWarning("Меню команд бота не публикуется: Telegram__BotToken пуст.");

            return;
        }

        var catalog = await grpcClient.CommandsCatalog.GetTelegramCommandsAsync(
            "0",
            false,
            Array.Empty<string>(),
            string.Empty,
            cancellationToken
        );

        var menu = TelegramCommandMenu.Build(catalog.Commands);

        if (menu.Rejected.Count > 0)
        {
            logger.LogWarning(
                "В меню команд не попадут {Count} записей каталога: {Rejected}",
                menu.Rejected.Count,
                string.Join("; ", menu.Rejected)
            );
        }

        // Пустой список стирает меню, поэтому он считается ошибкой: скорее всего
        // MARS.Commands ещё не наполнил реестр, и попытку нужно повторить.
        if (menu.Commands.Count == 0)
        {
            throw new InvalidOperationException(
                "Каталог Telegram-команд пуст: публиковать нечего."
            );
        }

        var result = await botApiClient.SetMyCommandsAsync(menu.Commands, cancellationToken);

        if (!result.Ok)
        {
            throw new InvalidOperationException($"Telegram отклонил меню команд: {result.Error}");
        }

        logger.LogInformation(
            "Меню команд бота опубликовано через Bot API: {Count} команд.",
            menu.Commands.Count
        );
    }
}
