using MARS.YouTube.Application.Cookies;

namespace MARS.YouTube.Application.Ports;

/// <summary>
/// Шифрование содержимого cookies перед записью в БД.
/// </summary>
public interface ICookiePayloadProtector
{
    string Protect(CookieProvider provider, string payload);

    string? Unprotect(CookieProvider provider, string protectedPayload);
}
