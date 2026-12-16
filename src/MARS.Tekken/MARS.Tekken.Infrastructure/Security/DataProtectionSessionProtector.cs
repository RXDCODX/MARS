using MARS.Tekken.Application.Ports;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;

namespace MARS.Tekken.Infrastructure.Security;

/// <summary>Rolling-сессия Cosmos шифруется ASP.NET Data Protection.</summary>
public sealed class DataProtectionSessionProtector(
    IDataProtectionProvider provider,
    ILogger<DataProtectionSessionProtector> logger
) : ITekkenSessionProtector
{
    private readonly IDataProtector _protector = provider.CreateProtector(
        "MARS.Tekken.CosmosSession"
    );

    public string Protect(string value) => _protector.Protect(value);

    public string? Unprotect(string protectedValue)
    {
        try
        {
            return _protector.Unprotect(protectedValue);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Не удалось расшифровать сессию Cosmos API");
            return null;
        }
    }
}
