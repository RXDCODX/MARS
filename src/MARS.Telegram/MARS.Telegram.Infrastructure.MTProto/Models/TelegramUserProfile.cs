namespace MARS.Telegram.Infrastructure.MTProto.Models;

/// <summary>
/// Профиль пользователя Telegram, нужный сервису: имя, username и признак бота.
/// </summary>
public sealed record TelegramUserProfile(
    long UserId,
    string DisplayName,
    string? Username,
    bool IsBot
);
