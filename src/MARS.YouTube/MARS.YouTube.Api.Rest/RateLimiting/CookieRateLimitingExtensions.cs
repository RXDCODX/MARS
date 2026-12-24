using System.Globalization;
using System.Text.Json;
using System.Threading.RateLimiting;
using MARS.Shared.Constants.YouTube;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MARS.YouTube.Api.Rest.RateLimiting;

/// <summary>
/// Регистрация встроенного rate limiter для sync и client-log userscript.
/// </summary>
public static class CookieRateLimitingExtensions
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static IServiceCollection AddYouTubeCookieRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var options =
            configuration
                .GetSection(CookieRateLimitOptionsConstants.SectionName)
                .Get<CookieRateLimitOptions>()
            ?? new CookieRateLimitOptions();

        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.OnRejected = async (context, cancellationToken) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter = Math.Ceiling(
                            retryAfter.TotalSeconds
                        )
                        .ToString(CultureInfo.InvariantCulture);
                }

                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                context.HttpContext.Response.ContentType = "application/problem+json";
                var problem = new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Too many requests",
                    Detail = "Превышен лимит частоты запросов cookies. Повторите позже.",
                    Instance = context.HttpContext.Request.Path,
                };
                await context.HttpContext.Response.WriteAsync(
                    JsonSerializer.Serialize(problem, JsonOptions),
                    cancellationToken
                );
            };

            limiter.AddPolicy(
                CookieRateLimitPolicies.Sync,
                context => CreatePartition(context, options.SyncPermitLimit, options.WindowSeconds)
            );
            limiter.AddPolicy(
                CookieRateLimitPolicies.ClientLog,
                context =>
                    CreatePartition(context, options.ClientLogPermitLimit, options.WindowSeconds)
            );
            limiter.AddPolicy(
                CookieRateLimitPolicies.Heartbeat,
                context =>
                    CreatePartition(context, options.HeartbeatPermitLimit, options.WindowSeconds)
            );
        });

        return services;
    }

    public static string GetClientPartitionKey(HttpContext context)
    {
        var forwarded = context.Request.Headers["X-Forwarded-For"].ToString();

        if (!string.IsNullOrWhiteSpace(forwarded))
        {
            var first = forwarded.Split(',')[0].Trim();

            if (first.Length > 0)
            {
                return first;
            }
        }

        var remoteIp = context.Connection.RemoteIpAddress?.ToString();

        return string.IsNullOrWhiteSpace(remoteIp) ? "unknown" : remoteIp;
    }

    private static RateLimitPartition<string> CreatePartition(
        HttpContext context,
        int permitLimit,
        int windowSeconds
    )
    {
        var options = new FixedWindowRateLimiterOptions
        {
            PermitLimit = Math.Max(1, permitLimit),
            Window = TimeSpan.FromSeconds(Math.Max(1, windowSeconds)),
            QueueLimit = 0,
            AutoReplenishment = true,
        };

        return RateLimitPartition.GetFixedWindowLimiter(
            GetClientPartitionKey(context),
            _ => options
        );
    }
}
