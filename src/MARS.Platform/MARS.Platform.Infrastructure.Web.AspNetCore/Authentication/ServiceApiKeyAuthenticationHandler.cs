using System.Security.Claims;
using System.Text.Encodings.Web;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using static MARS.Shared.Constants.Platform.ServiceApiKeyAuthenticationHandlerConstants;

namespace MARS.Platform.Infrastructure.Web.AspNetCore.Authentication;

/// <summary>
/// Схема аутентификации по общему API-ключу межсервисного общения.
/// Используется Gateway ⇄ сервисы и сервис ⇄ сервис для защиты внутренних REST-эндпоинтов.
/// </summary>
public class ServiceApiKeyAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IOptions<ServiceAuthOptions> authOptions
) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var settings = authOptions.Value;

        if (!settings.IsEnabled)
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var providedKey = ServiceApiKeyValidator.ReadProvidedKey(Request, settings);

        if (providedKey is null)
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        if (ServiceApiKeyValidator.Matches(providedKey, settings))
        {
            var identity = new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.Name, "mars-service"),
                    new Claim(ClaimTypes.NameIdentifier, "service-api-key"),
                ],
                SchemeName
            );

            var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);

            return Task.FromResult(AuthenticateResult.Success(ticket));
        }

        return Task.FromResult(AuthenticateResult.Fail("Invalid API key"));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers["WWW-Authenticate"] = SchemeName;

        return Task.CompletedTask;
    }
}
