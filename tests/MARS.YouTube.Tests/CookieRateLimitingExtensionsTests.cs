using System.Net;
using MARS.YouTube.Api.Rest.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace MARS.YouTube.Tests;

public class CookieRateLimitingExtensionsTests
{
    [Fact]
    public void PartitionKeyUsesForwardedClientIpThenRemoteIpThenUnknown()
    {
        var forwarded = new DefaultHttpContext();
        forwarded.Connection.RemoteIpAddress = IPAddress.Parse("10.0.0.2");
        forwarded.Request.Headers["X-Forwarded-For"] = "203.0.113.7, 10.0.0.1";
        Assert.Equal("203.0.113.7", CookieRateLimitingExtensions.GetClientPartitionKey(forwarded));

        var remote = new DefaultHttpContext();
        remote.Connection.RemoteIpAddress = IPAddress.Parse("10.0.0.2");
        Assert.Equal("10.0.0.2", CookieRateLimitingExtensions.GetClientPartitionKey(remote));

        var unknown = new DefaultHttpContext();
        unknown.Request.Headers["X-Forwarded-For"] = " ";
        Assert.Equal("unknown", CookieRateLimitingExtensions.GetClientPartitionKey(unknown));
    }

    [Fact]
    public void RegistersRateLimiterPoliciesAndOptions()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["CookieRateLimiting:SyncPermitLimit"] = "5",
                    ["CookieRateLimiting:ClientLogPermitLimit"] = "7",
                    ["CookieRateLimiting:HeartbeatPermitLimit"] = "9",
                    ["CookieRateLimiting:WindowSeconds"] = "30",
                }
            )
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddYouTubeCookieRateLimiting(configuration);

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<RateLimiterOptions>>().Value;

        Assert.Equal(429, options.RejectionStatusCode);
        Assert.NotNull(options.OnRejected);
        Assert.Equal(120, new CookieRateLimitOptions().HeartbeatPermitLimit);
        Assert.Equal(
            "youtube-cookies-heartbeat",
            MARS.Shared.Constants.YouTube.CookieRateLimitPolicies.Heartbeat
        );
    }
}
