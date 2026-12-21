using MARS.Platform.Infrastructure.Web.AspNetCore.Authentication;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Shared.Constants.Platform;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using static MARS.Shared.Constants.Platform.ServiceAuthExtensionsConstants;

namespace MARS.Platform.Infrastructure.Web.AspNetCore.Extensions;

/// <summary>
/// Регистрация межсервисной аутентификации по API-ключу.
/// Схема включается автоматически, если в конфигурации задан <c>ServiceAuth:ApiKey</c>.
/// </summary>
public static class ServiceAuthExtensions
{
    public static IServiceCollection AddMarsAuthentication(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        services.Configure<ServiceAuthOptions>(
            configuration.GetSection(ServiceAuthOptionsConstants.SectionName)
        );

        services
            .AddAuthentication(ServiceApiKeyAuthenticationHandlerConstants.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, ServiceApiKeyAuthenticationHandler>(
                ServiceApiKeyAuthenticationHandlerConstants.SchemeName,
                _ => { }
            );

        services.AddAuthorization(options =>
        {
            options.AddPolicy(
                PolicyName,
                policy =>
                {
                    policy.AddAuthenticationSchemes(
                        ServiceApiKeyAuthenticationHandlerConstants.SchemeName
                    );
                    policy.RequireAuthenticatedUser();
                }
            );
        });

        return services;
    }
}
