namespace MARS.Discord.Infrastructure.Services.CommandMenu;

/// <summary>Публикует и сверяет меню slash-команд Discord по гильдиям.</summary>
public interface IDiscordCommandMenuPublisher
{
    Task PublishAsync(CancellationToken cancellationToken);
}
