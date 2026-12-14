namespace MARS.Telegram.Infrastructure.MTProto.Models;

/// <summary>
/// Профиль пользователя Telegram, нужный сервису: имя, username и признак бота.
/// </summary>
/// <remarks>
/// Имя и фамилия идут отдельно от <paramref name="DisplayName"/>: шаблон замены
/// подставляет их как самостоятельные переменные, а не как готовую строку.
/// </remarks>
public sealed record TelegramUserProfile(
    long UserId,
    string DisplayName,
    string? Username,
    bool IsBot,
    string? FirstName = null,
    string? LastName = null
);
