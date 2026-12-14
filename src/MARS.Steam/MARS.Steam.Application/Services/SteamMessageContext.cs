namespace MARS.Steam.Application.Services;

/// <summary>Значения плейсхолдеров сообщения о лобби.</summary>
/// <remarks>
/// Все поля — строки: отсутствующее значение подставляется пустой строкой, и
/// шаблон не должен падать из-за того, что поле не удалось узнать.
/// </remarks>
public sealed record SteamMessageContext(
    string Game,
    string AppId,
    string LobbyId,
    string Link,
    string Role,
    string Members,
    string Max,
    string Status
);
