using System.Security.Cryptography;
using System.Text;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using Microsoft.AspNetCore.Http;

namespace MARS.Platform.Infrastructure.Web.AspNetCore.Authentication;

/// <summary>
/// Чтение и constant-time проверка общего API-ключа межсервисного общения.
/// </summary>
public static class ServiceApiKeyValidator
{
    /// <summary>
    /// Альтернативное имя заголовка, документированное в
    /// <see cref="ServiceAuthOptions"/> (некоторые клиенты присылают <c>Api-Key</c>).
    /// </summary>
    private const string AlternativeApiKeyHeaderName = "Api-Key";

    public static string? ReadProvidedKey(HttpRequest request, ServiceAuthOptions settings)
    {
        string? result = null;

        string[] headerNames = string.Equals(
            settings.ApiKeyHeaderName,
            AlternativeApiKeyHeaderName,
            StringComparison.OrdinalIgnoreCase
        )
            ? [settings.ApiKeyHeaderName]
            : [settings.ApiKeyHeaderName, AlternativeApiKeyHeaderName];

        foreach (var headerName in headerNames)
        {
            if (request.Headers.TryGetValue(headerName, out var provided))
            {
                result = provided.ToString().Trim();
                break;
            }
        }

        return result;
    }

    public static bool Matches(string? providedKey, ServiceAuthOptions settings)
    {
        if (!settings.IsEnabled || providedKey is null)
        {
            return false;
        }

        var expectedKey = settings.ApiKey ?? string.Empty;

        return providedKey.Length == expectedKey.Length
            && CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(providedKey),
                Encoding.UTF8.GetBytes(expectedKey)
            );
    }
}
