namespace MARS.Discord.Application.Models;

/// <summary>
/// Тип опции slash-команды в том виде, в каком он важен для сверки меню.
/// Каталог MARS.Commands отдаёт свободный текст, поэтому свои команды всегда
/// строковые; всё остальное считается устаревшим и подлежит обновлению.
/// </summary>
public enum DiscordCommandOptionKind
{
    String,
    Other,
}
