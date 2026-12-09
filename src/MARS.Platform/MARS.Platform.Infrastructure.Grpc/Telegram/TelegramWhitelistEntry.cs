namespace MARS.Platform.Infrastructure.Grpc.Telegram;

/// <summary>
/// Запись списка доступа к PyroAlerts, полученная от MARS.Telegram.
/// </summary>
/// <param name="Name">Отображаемое имя пользователя или его Telegram id.</param>
/// <param name="Source">Источник доступа: <c>manual</c>, <c>chat</c> или <c>manual+chat</c>.</param>
public sealed record TelegramWhitelistEntry(string Name, string Source);
