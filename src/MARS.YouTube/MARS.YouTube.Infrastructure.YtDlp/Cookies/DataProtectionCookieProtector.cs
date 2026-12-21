using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;

namespace MARS.YouTube.Infrastructure.YtDlp.Cookies;

/// <summary>
/// Шифрует управляемые cookies ASP.NET Data Protection с отдельным purpose
/// для каждого провайдера.
/// </summary>
public sealed class DataProtectionCookieProtector(
    IDataProtectionProvider provider,
    ILogger<DataProtectionCookieProtector> logger
) : ICookiePayloadProtector
{
    private const string PurposePrefix = "MARS.YouTube.ManagedCookies.v1";

    public string Protect(CookieProvider providerKind, string payload)
    {
        return CreateProtector(providerKind).Protect(payload);
    }

    public string? Unprotect(CookieProvider providerKind, string protectedPayload)
    {
        try
        {
            return CreateProtector(providerKind).Unprotect(protectedPayload);
        }
        catch (Exception exception)
            when (exception is not OperationCanceledException
                && exception is not OutOfMemoryException
            )
        {
            // Ключи могли потеряться или смениться: cookies становятся недоступны,
            // но сервис продолжает работать и UI предлагает загрузить их заново.
            logger.LogWarning(
                "Не удалось расшифровать управляемые cookies провайдера {Provider}; ключи Data Protection отсутствуют или повреждены.",
                CookieProviderIds.ToSlug(providerKind)
            );

            return null;
        }
    }

    private IDataProtector CreateProtector(CookieProvider providerKind) =>
        provider.CreateProtector(PurposePrefix, CookieProviderIds.ToSlug(providerKind));
}
