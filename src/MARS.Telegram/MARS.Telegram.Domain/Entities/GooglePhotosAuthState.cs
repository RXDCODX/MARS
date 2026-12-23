namespace MARS.Telegram.Domain.Entities;

/// <summary>
/// Токены авторизации Google Photos. Одна строка на сервис (<see cref="Id"/> = 1).
/// </summary>
public class GooglePhotosAuthState
{
    public int Id { get; set; } = 1;

    public string AccessToken { get; set; } = string.Empty;

    public string RefreshToken { get; set; } = string.Empty;

    /// <summary>
    /// Срок доступа строкой в формате <c>O</c>: значение писалось локальным временем
    /// и сравнивается с локальными часами, поэтому тип сохранён как был.
    /// </summary>
    public string AccessTokenExpiresAtUtc { get; set; } = string.Empty;

    public string OAuthState { get; set; } = string.Empty;

    public bool IsAuthorized { get; set; }

    public DateTime UpdatedAt { get; set; }
}
