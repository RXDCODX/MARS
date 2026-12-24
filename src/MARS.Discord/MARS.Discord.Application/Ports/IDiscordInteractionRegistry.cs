namespace MARS.Discord.Application.Ports;

/// <summary>
/// Потокобезопасный in-memory реестр отложенных interaction Discord по
/// случайному correlation id. Запись живёт ограниченное время и не попадает
/// в БД, RabbitMQ или JSON-контракты.
/// </summary>
public interface IDiscordInteractionRegistry
{
    string Register(IDiscordInteractionSession session);

    bool TryGet(string correlationId, out IDiscordInteractionSession? session);

    bool Remove(string correlationId);
}
