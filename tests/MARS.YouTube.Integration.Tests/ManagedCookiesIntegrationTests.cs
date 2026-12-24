using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MARS.Shared.Contracts.YouTube.Rest;
using MARS.Shared.Kernel;
using MARS.YouTube.Application.Cookies;

namespace MARS.YouTube.Integration.Tests;

public sealed class ManagedCookiesIntegrationTests
{
    [Fact]
    public async Task HostManagesCookiesWithDatabaseAuthTmpfsAndFallback()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await ManagedCookiesHostFixture.StartAsync(cancellationToken);
        using var client = host.CreateClient();

        using var anonymous = new HttpClient { BaseAddress = new Uri(host.BaseUrl) };
        using var unauthorized = await anonymous.GetAsync("api/YouTube/cookies", cancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);

        var initial = await host.GetStatusAsync(client, cancellationToken);
        Assert.True(initial.DatabaseAvailable);
        var youtube = initial.Providers.Single(item => item.Provider == "youtube");
        Assert.Equal("environment", youtube.Source);
        Assert.True(youtube.Active);
        Assert.False(youtube.Configured);
        Assert.True(youtube.EnvironmentFallbackConfigured);
        var yandex = initial.Providers.Single(item => item.Provider == "yandex-music");
        Assert.Equal("environment", yandex.Source);
        Assert.True(yandex.Active);
        Assert.False(yandex.Configured);

        host.Executor.SetProbeOutcome(CookieProbeOutcome.Rejected);
        var rejected = await host.UploadAsync(
            client,
            "youtube",
            ".youtube.com\tTRUE\t/\tTRUE\t1893456000\t__Secure-3PSID\tnot-saved-value",
            cancellationToken
        );
        Assert.False(rejected.Succeeded);
        Assert.Equal("rejected", rejected.Outcome);
        Assert.Empty(await host.LoadRowsAsync(cancellationToken));
        Assert.False(File.Exists(host.ActiveManagedCookiesFile));

        host.Executor.SetProbeOutcome(CookieProbeOutcome.Verified);
        using var uploadResponse = await PutUploadAsync(
            client,
            ".youtube.com\tTRUE\t/\tTRUE\t1893456000\t__Secure-3PSID\tsuper-secret-cookie-value",
            cancellationToken
        );
        var uploadBody = await uploadResponse.Content.ReadAsStringAsync(cancellationToken);
        Assert.True(uploadResponse.IsSuccessStatusCode, uploadBody);
        Assert.DoesNotContain("super-secret-cookie-value", uploadBody, StringComparison.Ordinal);
        Assert.DoesNotContain("SID", uploadBody, StringComparison.Ordinal);
        var uploaded = JsonSerializer.Deserialize<OperationResult<CookieOperationResultDto>>(
            uploadBody,
            JsonOptions
        )!;
        Assert.True(uploaded.Success, uploaded.ErrorMessage);
        Assert.Equal("saved", uploaded.Result!.Outcome);

        var row = Assert.Single(await host.LoadRowsAsync(cancellationToken));
        Assert.Equal("youtube", row.Provider);
        Assert.Equal(1, row.Revision);
        Assert.DoesNotContain(
            "super-secret-cookie-value",
            row.ProtectedPayload,
            StringComparison.Ordinal
        );
        Assert.DoesNotContain("SID", row.ProtectedPayload, StringComparison.Ordinal);
        Assert.True(File.Exists(host.ActiveManagedCookiesFile));
        var active = await File.ReadAllTextAsync(host.ActiveManagedCookiesFile, cancellationToken);
        Assert.Contains("super-secret-cookie-value", active);
        Assert.DoesNotContain("env-cookie-value", active);

        var managedStatus = await host.GetStatusAsync(client, cancellationToken);
        var managedYoutube = managedStatus.Providers.Single(item => item.Provider == "youtube");
        Assert.Equal("managed", managedYoutube.Source);
        Assert.True(managedYoutube.Active);
        Assert.True(managedYoutube.Configured);
        Assert.Equal(1, managedYoutube.CookieCount);
        Assert.Equal(["youtube.com"], managedYoutube.Domains);

        host.Executor.SetProbeOutcome(CookieProbeOutcome.Rejected);
        var recheck = await host.VerifyAsync(client, "youtube", cancellationToken);
        Assert.False(recheck.Succeeded);
        Assert.Equal("rejected", recheck.Outcome);
        Assert.Single(await host.LoadRowsAsync(cancellationToken));
        Assert.True(File.Exists(host.ActiveManagedCookiesFile));
        var recheckYoutube = recheck.Status.Providers.Single(item => item.Provider == "youtube");
        Assert.Equal("managed", recheckYoutube.Source);
        Assert.True(recheckYoutube.Active);
        Assert.Equal("rejected", recheckYoutube.VerificationStatus);

        host.Executor.SetProbeOutcome(CookieProbeOutcome.Unavailable);
        var revisionBeforeUnavailable = (await host.LoadRowsAsync(cancellationToken))
            .Single()
            .Revision;
        var unavailable = await host.UploadAsync(
            client,
            "youtube",
            ".youtube.com\tTRUE\t/\tTRUE\t1893456000\t__Secure-3PSID\tnot-saved-value",
            cancellationToken
        );
        Assert.False(unavailable.Succeeded);
        Assert.Equal("verification-unavailable", unavailable.Outcome);
        var afterUnavailable = Assert.Single(await host.LoadRowsAsync(cancellationToken));
        Assert.Equal(revisionBeforeUnavailable, afterUnavailable.Revision);
        Assert.DoesNotContain(
            "not-saved-value",
            await File.ReadAllTextAsync(host.ActiveManagedCookiesFile, cancellationToken),
            StringComparison.Ordinal
        );

        var deleted = await host.DeleteAsync(client, "youtube", cancellationToken);
        Assert.True(deleted.Succeeded, deleted.Message);
        Assert.Equal("deleted", deleted.Outcome);
        Assert.Empty(await host.LoadRowsAsync(cancellationToken));
        Assert.False(File.Exists(host.ActiveManagedCookiesFile));
        var fallback = deleted.Status.Providers.Single(item => item.Provider == "youtube");
        Assert.Equal("environment", fallback.Source);
        Assert.True(fallback.Active);
        Assert.False(fallback.Configured);

        host.Executor.SetProbeOutcome(CookieProbeOutcome.Verified);
        // Живая проверка YouTube теперь требует auth-cookie; в фикстуре env-файл создан с SID.
        var hostRoot = Path.GetDirectoryName(
            Path.GetDirectoryName(Path.GetDirectoryName(host.ActiveManagedCookiesFile)!)!
        )!;
        await File.WriteAllTextAsync(
            Path.Combine(hostRoot, "env-cookies.txt"),
            ".youtube.com\tTRUE\t/\tTRUE\t1893456000\t__Secure-3PSID\tenv-cookie-value",
            cancellationToken
        );
        var envVerify = await host.VerifyAsync(client, "youtube", cancellationToken);
        Assert.True(envVerify.Succeeded, envVerify.Message);
        Assert.Equal("verified", envVerify.Outcome);
        Assert.Empty(await host.LoadRowsAsync(cancellationToken));
    }

    private static async Task<HttpResponseMessage> PutUploadAsync(
        HttpClient client,
        string cookies,
        CancellationToken cancellationToken
    )
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(cookies));
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/plain");
        form.Add(file, "file", "cookies.txt");

        return await client.PutAsync("api/YouTube/cookies/youtube", form, cancellationToken);
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };
}
