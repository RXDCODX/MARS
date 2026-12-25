using System.Net;
using System.Net.Http;
using DSharpPlus.Exceptions;
using MARS.Discord.Infrastructure.Observability;

namespace MARS.Discord.Tests.Observability;

public sealed class DiscordLogSanitizerTests
{
    [Fact]
    public void DescribeOmitsExceptionMessageAndTokens()
    {
        const string token = "Bot secret-bot-token";
        var exception = new InvalidOperationException(
            $"Request https://discord.com/api/webhooks/1/interaction-secret-token failed ({token})",
            new HttpRequestException("interaction-secret-token", null, HttpStatusCode.BadRequest)
        );

        var description = DiscordLogSanitizer.Describe(exception);

        Assert.Contains(nameof(InvalidOperationException), description);
        Assert.Contains(nameof(HttpRequestException), description);
        Assert.Contains("http 400", description);
        Assert.DoesNotContain("secret", description, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("webhooks", description, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DescribeIncludesDiscordErrorCodesWithoutRawResponse()
    {
        var response = CreateRestResponse(
            HttpStatusCode.BadRequest,
            "{\"code\":50035,\"message\":\"token interaction-secret-token is invalid\"}"
        );
        var exception = CreateBadRequestException(response);

        var description = DiscordLogSanitizer.Describe(exception);

        Assert.Contains("BadRequestException", description);
        Assert.Contains("http 400", description);
        Assert.Contains("discord code 50035", description);
        Assert.DoesNotContain("interaction-secret-token", description);
    }

    private static object CreateRestResponse(HttpStatusCode statusCode, string body)
    {
        var response = Activator.CreateInstance(typeof(DSharpPlus.Net.RestResponse))!;
        var type = typeof(DSharpPlus.Net.RestResponse);
        type.GetProperty("ResponseCode")!.SetValue(response, statusCode);
        type.GetProperty("Response")!.SetValue(response, body);
        return response;
    }

    private static BadRequestException CreateBadRequestException(object response)
    {
        var constructor = typeof(BadRequestException).GetConstructor(
            System.Reflection.BindingFlags.Instance
                | System.Reflection.BindingFlags.NonPublic
                | System.Reflection.BindingFlags.Public,
            null,
            [typeof(HttpRequestMessage), typeof(DSharpPlus.Net.RestResponse)],
            null
        );
        return (BadRequestException)constructor!.Invoke([null, response]);
    }
}
