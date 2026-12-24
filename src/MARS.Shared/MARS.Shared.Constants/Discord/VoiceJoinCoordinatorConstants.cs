namespace MARS.Shared.Constants.Discord;

/// <summary>
/// Значения координатора входа бота в голосовой канал.
/// </summary>
public static class VoiceJoinCoordinatorConstants
{
    /// <summary>
    /// Срок жизни кэша полученной voice-сессии. Пока бот в канале, Discord не
    /// отзывает сессию, поэтому короткий срок достаточен для повторного входа.
    /// </summary>
    public static readonly TimeSpan DefaultSessionCacheLifetime = TimeSpan.FromSeconds(30);
}
