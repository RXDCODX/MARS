namespace MARS.Steam.Application.Services;

/// <summary>Куда идёт сообщение.</summary>
public enum SteamRouteOutcome
{
    /// <summary>В Discord-канал стримера.</summary>
    Discord,

    /// <summary>В Twitch-чат стримера.</summary>
    Twitch,

    /// <summary>Отправлять некуда или незачем.</summary>
    Skip,

    /// <summary>Проверка голосового канала не удалась — не отправляем ничего.</summary>
    VoiceCheckFailed,
}
