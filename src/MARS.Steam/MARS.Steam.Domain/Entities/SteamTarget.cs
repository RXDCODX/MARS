namespace MARS.Steam.Domain.Entities;

/// <summary>
/// Игрок Steam, лобби которого пересылается стримеру.
/// </summary>
/// <remarks>
/// Поля <c>Last*</c> — состояние дедупликации и маршрута прошлого сообщения.
/// Они же источник снимка для хаба: сервис не держит presence в памяти между
/// перезапусками.
/// </remarks>
public class SteamTarget
{
    public long Id { get; set; }

    public long StreamerId { get; set; }

    public string SteamId64 { get; set; } = string.Empty;

    /// <summary>Discord-пользователь цели: по нему проверяется голосовой канал.</summary>
    public string? DiscordUserId { get; set; }

    /// <summary>Приложения, лобби которых интересны. Пустой список — ничего не присылать.</summary>
    public int[] AppIds { get; set; } = [];

    public bool IsEnabled { get; set; } = true;

    /// <summary>Переопределение текста сообщения; <c>null</c> — шаблон по умолчанию.</summary>
    public string? MessageTemplate { get; set; }

    /// <summary>
    /// Слать ли сообщение, когда лобби известно как незаходимое. По умолчанию
    /// <c>true</c>: неизвестный статус не должен молча глушить уведомление.
    /// </summary>
    public bool SendNonJoinableLobbies { get; set; } = true;

    public int? LastAppId { get; set; }

    public string? LastLobbyId { get; set; }

    /// <summary>Куда ушло прошлое сообщение: <c>discord:…</c> или <c>twitch:…</c>.</summary>
    public string? LastDestination { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public SteamStreamer Streamer { get; set; } = null!;
}
