namespace MARS.Steam.Domain.Entities;

/// <summary>
/// Учётная запись Steam, под которой сервис видит presence целей.
/// </summary>
/// <remarks>
/// Строка всегда одна: сервис обслуживает один аккаунт, а не набор. Refresh
/// token хранится в базе зашифрованным — защиту применяет репозиторий, наружу
/// сущность отдаёт уже расшифрованное значение, а <c>GET account</c> его не
/// возвращает вовсе.
/// </remarks>
public class SteamAccount
{
    public int Id { get; set; }

    /// <summary>
    /// SteamID64 аккаунта. <c>null</c> до первого успешного входа: QR-вход
    /// отдаёт только имя и токен, а идентификатор Steam сообщает при логоне.
    /// </summary>
    public string? SteamId64 { get; set; }

    public string? AccountName { get; set; }

    /// <summary>
    /// Refresh token Steam. В базе лежит зашифрованным, в памяти — открытым.
    /// </summary>
    public string? RefreshToken { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime? LastLogonAtUtc { get; set; }

    /// <summary>
    /// Последняя ошибка входа: показывается в UI и переводит health в degraded.
    /// </summary>
    public string? LastError { get; set; }
}
