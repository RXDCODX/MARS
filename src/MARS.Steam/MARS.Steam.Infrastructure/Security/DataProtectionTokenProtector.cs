using MARS.Steam.Application.Ports;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;

namespace MARS.Steam.Infrastructure.Security;

/// <summary>
/// Refresh token в базе шифруется ASP.NET Data Protection.
/// </summary>
/// <remarks>
/// Ключи Data Protection лежат там же, где у остальных сервисов
/// (<c>PersistKeysToFileSystem</c> в образе настроен окружением):
/// отдельное хранилище ключей ради одного поля не нужно.
/// </remarks>
public sealed class DataProtectionTokenProtector(
    IDataProtectionProvider provider,
    ILogger<DataProtectionTokenProtector> logger
) : ITokenProtector
{
    private readonly IDataProtector _protector = provider.CreateProtector(
        "MARS.Steam.RefreshToken"
    );

    public string Protect(string token) => _protector.Protect(token);

    public string? Unprotect(string protectedToken)
    {
        try
        {
            return _protector.Unprotect(protectedToken);
        }
        catch (Exception ex)
        {
            // Ключ могли сменить: чтение аккаунта не должно падать, а UI
            // увидит «нет токена» и предложит войти заново.
            logger.LogWarning(ex, "Не удалось расшифровать refresh token Steam");

            return null;
        }
    }
}
