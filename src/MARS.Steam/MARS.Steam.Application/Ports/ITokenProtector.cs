namespace MARS.Steam.Application.Ports;

/// <summary>
/// Шифрование refresh token перед записью в базу (ASP.NET Data Protection).
/// </summary>
/// <remarks>
/// Шифрует репозиторий, а не вызывающий код: иначе однажды токен записали бы
/// открытым текстом, и заметить это можно было бы только в базе.
/// </remarks>
public interface ITokenProtector
{
    string Protect(string token);

    /// <summary>
    /// Расшифровывает токен. Значение, которое прочитать нельзя, возвращается
    /// как <c>null</c>: старый ключ шифрования не должен ронять чтение аккаунта.
    /// </summary>
    string? Unprotect(string protectedToken);
}
