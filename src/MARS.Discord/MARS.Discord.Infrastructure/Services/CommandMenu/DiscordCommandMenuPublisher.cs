using MARS.Discord.Application.Configuration;
using MARS.Discord.Infrastructure.Observability;
using MARS.Platform.Infrastructure.Grpc;
using Microsoft.Extensions.Options;

namespace MARS.Discord.Infrastructure.Services.CommandMenu;

/// <summary>
/// Получает каталог команд из MARS.Commands и синхронизирует меню во всех
/// гильдиях Discord. Пустой каталог считается ошибкой: иначе он стёр бы меню.
/// </summary>
public sealed class DiscordCommandMenuPublisher(
    IMarsGrpcClient grpcClient,
    IDiscordGuildCommandSync guildCommandSync,
    IOptions<DiscordConfiguration> configuration,
    ILogger<DiscordCommandMenuPublisher> logger
) : IDiscordCommandMenuPublisher
{
    public async Task PublishAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(configuration.Value.Token))
        {
            logger.LogWarning("Меню команд Discord не публикуется: DiscordConfig:Token пуст.");

            return;
        }

        var catalog = await grpcClient.CommandsCatalog.GetDiscordCommandsAsync(
            "0",
            true,
            Array.Empty<string>(),
            cancellationToken
        );

        // Пустой список стёр бы все команды в гильдиях, а обычно означает, что
        // MARS.Commands ещё не наполнил реестр: попытку нужно повторить.
        if (catalog.Commands.Count == 0)
        {
            throw new InvalidOperationException("Каталог Discord-команд пуст: публиковать нечего.");
        }

        var menu = DiscordCommandMenu.Build(catalog.Commands);

        if (menu.Rejected.Count > 0)
        {
            logger.LogWarning(
                "В меню команд Discord не попадут {Count} записей каталога: {Rejected}",
                menu.Rejected.Count,
                string.Join("; ", menu.Rejected)
            );
        }

        var guildIds = await guildCommandSync.GetGuildIdsAsync(cancellationToken);
        var failures = new List<Exception>();

        foreach (var guildId in guildIds)
        {
            try
            {
                await guildCommandSync.SyncGuildAsync(guildId, menu.Commands, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogWarning(
                    "Не удалось синхронизировать slash-команды Discord для guild {GuildId}: {Error}",
                    guildId,
                    DiscordLogSanitizer.Describe(exception)
                );
                failures.Add(exception);
            }
        }

        if (failures.Count > 0)
        {
            throw new InvalidOperationException(
                $"Не удалось синхронизировать slash-команды Discord в {failures.Count} гильдиях.",
                failures[0]
            );
        }

        logger.LogInformation(
            "Slash-команды Discord синхронизированы: {Count} команд в {Guilds} гильдиях.",
            menu.Commands.Count,
            guildIds.Count
        );
    }
}
