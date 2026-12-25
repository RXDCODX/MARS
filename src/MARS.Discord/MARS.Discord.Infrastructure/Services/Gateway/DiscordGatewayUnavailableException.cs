namespace MARS.Discord.Infrastructure.Services.Gateway;

/// <summary>
/// Discord gateway недоступен для операции чтения: догон не должен считать
/// такой результат успешным и обязан перечитать канал после восстановления.
/// </summary>
internal sealed class DiscordGatewayUnavailableException(string message) : Exception(message);
