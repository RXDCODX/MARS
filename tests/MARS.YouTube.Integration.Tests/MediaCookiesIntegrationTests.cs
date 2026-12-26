using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using MARS.Shared.Constants.YouTube;
using MARS.Shared.Contracts.YouTube.Rest;
using MARS.Shared.Kernel;
using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;

namespace MARS.YouTube.Integration.Tests;

public sealed class MediaCookiesIntegrationTests
{
    [Fact]
    public async Task OpenEndpointsUserscriptRuntimeClientLogSyncAndTelegramWork()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await ManagedCookiesHostFixture.StartAsync(
            cancellationToken,
            telegramChatIds: [555]
        );
        using var anonymous = new HttpClient { BaseAddress = new Uri(host.BaseUrl) };
        using var client = host.CreateClient();

        using var loaderRequest = new HttpRequestMessage(
            HttpMethod.Get,
            "api/YouTube/cookies/userscript.user.js"
        );
        loaderRequest.Headers.Add("X-Forwarded-Proto", "https");
        loaderRequest.Headers.Add("X-Forwarded-Host", "mars.example.com");
        using var loaderResponse = await anonymous.SendAsync(loaderRequest, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, loaderResponse.StatusCode);
        Assert.Equal(
            "application/javascript",
            loaderResponse.Content.Headers.ContentType?.MediaType
        );
        Assert.Equal("utf-8", loaderResponse.Content.Headers.ContentType?.CharSet);
        Assert.Contains("no-store", loaderResponse.Headers.CacheControl?.ToString());
        var loader = await loaderResponse.Content.ReadAsStringAsync(cancellationToken);
        Assert.Contains("@match        https://*.youtube.com/*", loader, StringComparison.Ordinal);
        Assert.Contains("@match        https://*.yandex.ru/*", loader, StringComparison.Ordinal);
        Assert.Contains("@match        https://*.yandex.com/*", loader, StringComparison.Ordinal);
        Assert.Contains("@match        https://*.yandex.net/*", loader, StringComparison.Ordinal);
        Assert.Contains("@match        https://*.yandex.kz/*", loader, StringComparison.Ordinal);
        Assert.Contains("@match        https://*.yandex.by/*", loader, StringComparison.Ordinal);
        Assert.Contains("@match        https://*.yandex.ua/*", loader, StringComparison.Ordinal);
        Assert.Contains("@match        https://*.google.com/*", loader, StringComparison.Ordinal);
        Assert.Contains(
            "@match        https://*.googlevideo.com/*",
            loader,
            StringComparison.Ordinal
        );
        Assert.Contains("@connect      mars.example.com", loader, StringComparison.Ordinal);
        Assert.Contains(
            "@name         MARS Cookies Sync Loader (prod · mars.example.com)",
            loader,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "@namespace    https://github.com/RXDCODX/MARS/mars.example.com",
            loader,
            StringComparison.Ordinal
        );
        Assert.Contains("@version      2.0.0.0", loader, StringComparison.Ordinal);
        Assert.Contains(
            "@updateURL    https://mars.example.com/api/YouTube/cookies/userscript.user.js",
            loader,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "@downloadURL  https://mars.example.com/api/YouTube/cookies/userscript.user.js",
            loader,
            StringComparison.Ordinal
        );
        Assert.Contains("GM_cookie", loader, StringComparison.Ordinal);
        Assert.Contains("providerRoots", loader, StringComparison.Ordinal);
        Assert.Contains("var loaderVersion = '2.0.0';", loader, StringComparison.Ordinal);
        Assert.Contains("var scriptRevision = 0;", loader, StringComparison.Ordinal);
        Assert.Contains(UserscriptTemplateConstants.DefaultBody, loader, StringComparison.Ordinal);
        Assert.DoesNotContain("new Function", loader, StringComparison.Ordinal);
        Assert.DoesNotContain("eval", loader, StringComparison.Ordinal);
        Assert.DoesNotContain("trustedTypes", loader, StringComparison.Ordinal);
        Assert.DoesNotContain("userscript-runtime", loader, StringComparison.Ordinal);

        var runtimeResponse = await anonymous.GetFromJsonAsync<
            OperationResult<CookieUserscriptRuntimeDto>
        >(
            "api/YouTube/cookies/userscript-runtime",
            ManagedCookiesHostFixture.JsonOptions,
            cancellationToken
        );
        Assert.NotNull(runtimeResponse);
        Assert.True(runtimeResponse!.Success);
        Assert.Equal(0, runtimeResponse.Result!.Revision);
        Assert.Equal(UserscriptTemplateConstants.DefaultBody, runtimeResponse.Result.Content);
        Assert.Null(runtimeResponse.Result.UpdatedAtUtc);

        using var unauthorizedUserscript = await anonymous.GetAsync(
            "api/YouTube/cookies/userscript",
            cancellationToken
        );
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorizedUserscript.StatusCode);
        using var unauthorizedLogs = await anonymous.GetAsync(
            "api/YouTube/cookies/logs",
            cancellationToken
        );
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorizedLogs.StatusCode);
        using var unauthorizedRevisions = await anonymous.GetAsync(
            "api/YouTube/cookies/userscript/revisions",
            cancellationToken
        );
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorizedRevisions.StatusCode);

        var clientLogResponse = await anonymous.PostAsJsonAsync(
            "api/YouTube/cookies/userscript/client-log",
            new CookieClientLogRequest("youtube", "warning", "sync-rejected", "bad\u0001 message"),
            ManagedCookiesHostFixture.JsonOptions,
            cancellationToken
        );
        Assert.Equal(HttpStatusCode.OK, clientLogResponse.StatusCode);
        var clientLogBody = await clientLogResponse.Content.ReadAsStringAsync(cancellationToken);
        Assert.Contains("\"success\":true", clientLogBody, StringComparison.Ordinal);

        var logsAfterClient = await GetEnvelopeAsync<IReadOnlyList<CookieEventDto>>(
            client,
            "api/YouTube/cookies/logs?provider=youtube&source=client",
            cancellationToken
        );
        Assert.True(logsAfterClient.Success);
        var clientEvent = Assert.Single(logsAfterClient.Result!);
        Assert.Equal("youtube", clientEvent.Provider);
        Assert.Equal("client", clientEvent.Source);
        Assert.Equal("sync-rejected", clientEvent.Action);
        Assert.Equal("warning", clientEvent.Outcome);
        Assert.Equal("warning", clientEvent.Level);
        Assert.Equal("bad  message", clientEvent.Message);

        using var wrongContentType = await anonymous.PostAsync(
            "api/YouTube/cookies/youtube/sync",
            new StringContent("{}", Encoding.UTF8, "application/json"),
            cancellationToken
        );
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, wrongContentType.StatusCode);
        Assert.Contains(
            "application/problem+json",
            wrongContentType.Content.Headers.ContentType?.ToString(),
            StringComparison.Ordinal
        );

        using var unknownProvider = await PostTextAsync(
            anonymous,
            "api/YouTube/cookies/unknown/sync",
            ".youtube.com\tTRUE\t/\tTRUE\t1893456000\tSID\tvalue",
            cancellationToken
        );
        Assert.Equal(HttpStatusCode.BadRequest, unknownProvider.StatusCode);
        Assert.Contains(
            "application/problem+json",
            unknownProvider.Content.Headers.ContentType?.ToString(),
            StringComparison.Ordinal
        );

        host.Executor.SetProbeOutcome(CookieProbeOutcome.Rejected);
        var rejected = await PostSyncAsync(
            anonymous,
            "api/YouTube/cookies/youtube/sync",
            ".youtube.com\tTRUE\t/\tTRUE\t1893456000\t__Secure-3PSID\tsuper-secret-cookie-value",
            cancellationToken
        );
        Assert.False(rejected.Success);
        Assert.NotNull(rejected.Result);
        Assert.Equal("rejected", rejected.Result!.Outcome);
        Assert.Empty(await host.LoadRowsAsync(cancellationToken));
        Assert.Empty(host.NotificationSender.Messages);

        host.Executor.SetProbeOutcome(CookieProbeOutcome.Unavailable);
        var unavailable = await PostSyncAsync(
            anonymous,
            "api/YouTube/cookies/youtube/sync",
            ".youtube.com\tTRUE\t/\tTRUE\t1893456000\t__Secure-3PSID\tsecret-unavailable-value",
            cancellationToken
        );
        Assert.False(unavailable.Success);
        Assert.Equal("verification-unavailable", unavailable.Result!.Outcome);
        Assert.Empty(host.NotificationSender.Messages);
        Assert.Empty(await host.LoadRowsAsync(cancellationToken));

        host.Executor.SetProbeOutcome(CookieProbeOutcome.Verified);
        var saved = await PostSyncAsync(
            anonymous,
            "api/YouTube/cookies/youtube/sync",
            ".youtube.com\tTRUE\t/\tTRUE\t1893456000\t__Secure-3PSID\tsync-secret-value",
            cancellationToken
        );
        Assert.True(saved.Success, saved.ErrorMessage);
        Assert.Equal("saved", saved.Result!.Outcome);
        var row = Assert.Single(await host.LoadRowsAsync(cancellationToken));
        Assert.Equal("youtube", row.Provider);
        Assert.DoesNotContain("sync-secret-value", row.ProtectedPayload, StringComparison.Ordinal);
        Assert.Empty(host.NotificationSender.Messages);

        host.Executor.SetProbeOutcome(CookieProbeOutcome.Rejected);
        using var mediaResponse = await client.GetAsync(
            "api/YouTube/media?url=https%3A%2F%2Fwww.youtube.com%2Fwatch%3Fv%3DdQw4w9WgXcQ",
            cancellationToken
        );
        Assert.False(mediaResponse.IsSuccessStatusCode);
        var notifyMessage = Assert.Single(host.NotificationSender.Messages);
        Assert.Equal([555L], notifyMessage.ChatIds);
        Assert.Contains("YouTube", notifyMessage.Text, StringComparison.Ordinal);
        Assert.Contains("не удалось получить трек", notifyMessage.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("sync-secret-value", notifyMessage.Text, StringComparison.Ordinal);

        var syncLogs = await GetEnvelopeAsync<IReadOnlyList<CookieEventDto>>(
            client,
            "api/YouTube/cookies/logs?source=userscript&limit=50",
            cancellationToken
        );
        Assert.True(syncLogs.Success);
        Assert.Contains(
            syncLogs.Result!,
            item => item.Action == "sync" && item.Outcome == "rejected" && item.DurationMs >= 0
        );
        Assert.Contains(
            syncLogs.Result!,
            item => item.Action == "sync" && item.Outcome == "verification-unavailable"
        );
        Assert.Contains(syncLogs.Result!, item => item.Action == "sync" && item.Outcome == "saved");
        Assert.All(
            syncLogs.Result!,
            item =>
            {
                Assert.DoesNotContain(
                    "super-secret-cookie-value",
                    item.Message,
                    StringComparison.Ordinal
                );
                Assert.DoesNotContain("sync-secret-value", item.Message, StringComparison.Ordinal);
            }
        );

        var telegramLogs = await GetEnvelopeAsync<IReadOnlyList<CookieEventDto>>(
            client,
            "api/YouTube/cookies/logs?source=telegram",
            cancellationToken
        );
        Assert.True(telegramLogs.Success);
        Assert.Contains(
            telegramLogs.Result!,
            item => item.Action == "notify" && item.Outcome == "sent" && item.Provider == "youtube"
        );
    }

    [Fact]
    public async Task ProtectedUserscriptRevisionsPinsPruneRestoreResetAndLogsPersist()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await ManagedCookiesHostFixture.StartAsync(cancellationToken);
        using var client = host.CreateClient();

        var initial = await GetEnvelopeAsync<CookieUserscriptDocumentDto>(
            client,
            "api/YouTube/cookies/userscript",
            cancellationToken
        );
        Assert.True(initial.Success);
        Assert.Equal(0, initial.Result!.Revision);
        Assert.True(initial.Result.IsBuiltin);
        Assert.Equal(UserscriptTemplateConstants.DefaultBody, initial.Result.Content);
        Assert.Equal(
            Encoding.UTF8.GetByteCount(UserscriptTemplateConstants.DefaultBody),
            initial.Result.SizeBytes
        );

        var invalid = await PutUserscriptAsync(client, "   \r\n ", cancellationToken);
        Assert.False(invalid.Success);
        Assert.False(string.IsNullOrWhiteSpace(invalid.ErrorMessage));
        Assert.Empty(await host.LoadUserscriptRevisionsAsync(cancellationToken));

        var first = await PutUserscriptAsync(client, "console.log('v1');", cancellationToken);
        Assert.True(first.Success, first.ErrorMessage);
        Assert.Equal(1, first.Result!.Revision);
        Assert.False(first.Result.IsBuiltin);
        Assert.False(first.Result.IsPinned);
        Assert.Equal(Encoding.UTF8.GetByteCount("console.log('v1');"), first.Result.SizeBytes);

        var active = await GetEnvelopeAsync<CookieUserscriptDocumentDto>(
            client,
            "api/YouTube/cookies/userscript",
            cancellationToken
        );
        Assert.Equal("console.log('v1');", active.Result!.Content);
        Assert.False(active.Result.IsBuiltin);

        using var customLoaderResponse = await client.GetAsync(
            "api/YouTube/cookies/userscript.user.js",
            cancellationToken
        );
        Assert.Equal(HttpStatusCode.OK, customLoaderResponse.StatusCode);
        var customLoader = await customLoaderResponse.Content.ReadAsStringAsync(cancellationToken);
        Assert.Contains("@version      2.0.0.1", customLoader, StringComparison.Ordinal);
        Assert.Contains("var scriptRevision = 1;", customLoader, StringComparison.Ordinal);
        Assert.Contains("console.log('v1');", customLoader, StringComparison.Ordinal);

        var pinned = await PinRevisionAsync(client, 1, pinned: true, cancellationToken);
        Assert.True(pinned.Success);
        Assert.True(pinned.Result!.IsPinned);
        Assert.True(pinned.Result.IsActive);

        var unpinned = await PinRevisionAsync(client, 1, pinned: false, cancellationToken);
        Assert.True(unpinned.Success);
        Assert.False(unpinned.Result!.IsPinned);

        await PinRevisionAsync(client, 1, pinned: true, cancellationToken);

        for (var revision = 2; revision <= 12; revision++)
        {
            var saved = await PutUserscriptAsync(
                client,
                $"console.log('v{revision}');",
                cancellationToken
            );
            Assert.True(saved.Success, saved.ErrorMessage);
            Assert.Equal(revision, saved.Result!.Revision);
        }

        var revisions = await GetEnvelopeAsync<IReadOnlyList<CookieUserscriptRevisionDto>>(
            client,
            "api/YouTube/cookies/userscript/revisions",
            cancellationToken
        );
        Assert.True(revisions.Success);
        Assert.Equal(11, revisions.Result!.Count);
        Assert.Equal(12, revisions.Result[0].Revision);
        Assert.True(revisions.Result[0].IsActive);
        Assert.Contains(
            revisions.Result,
            item => item.Revision == 1 && item.IsPinned && !item.IsActive
        );
        Assert.DoesNotContain(revisions.Result, item => item.Revision == 2);
        Assert.Equal(11, (await host.LoadUserscriptRevisionsAsync(cancellationToken)).Count);

        var oldRevision = await GetEnvelopeAsync<CookieUserscriptDocumentDto>(
            client,
            "api/YouTube/cookies/userscript/revisions/2",
            cancellationToken
        );
        Assert.False(oldRevision.Success);
        var pinnedRevision = await GetEnvelopeAsync<CookieUserscriptDocumentDto>(
            client,
            "api/YouTube/cookies/userscript/revisions/1",
            cancellationToken
        );
        Assert.True(pinnedRevision.Success);
        Assert.Equal("console.log('v1');", pinnedRevision.Result!.Content);
        Assert.True(pinnedRevision.Result.IsPinned);

        using var restoreResponse = await client.PostAsync(
            "api/YouTube/cookies/userscript/revisions/1/restore",
            content: null,
            cancellationToken
        );
        Assert.Equal(HttpStatusCode.OK, restoreResponse.StatusCode);
        var restored = await restoreResponse.Content.ReadFromJsonAsync<
            OperationResult<CookieUserscriptDocumentDto>
        >(ManagedCookiesHostFixture.JsonOptions, cancellationToken);
        Assert.True(restored!.Success, restored.ErrorMessage);
        Assert.Equal(13, restored.Result!.Revision);
        Assert.Equal("console.log('v1');", restored.Result.Content);

        var revisionsAfterRestore = await host.LoadUserscriptRevisionsAsync(cancellationToken);
        Assert.Equal(11, revisionsAfterRestore.Count);
        Assert.Contains(revisionsAfterRestore, item => item.Revision == 1 && item.IsPinned);
        Assert.DoesNotContain(revisionsAfterRestore, item => item.Revision == 3);

        using var resetResponse = await client.PostAsync(
            "api/YouTube/cookies/userscript/reset",
            content: null,
            cancellationToken
        );
        Assert.Equal(HttpStatusCode.OK, resetResponse.StatusCode);
        var reset = await resetResponse.Content.ReadFromJsonAsync<
            OperationResult<CookieUserscriptDocumentDto>
        >(ManagedCookiesHostFixture.JsonOptions, cancellationToken);
        Assert.True(reset!.Success, reset.ErrorMessage);
        Assert.Equal(14, reset.Result!.Revision);
        Assert.False(reset.Result.IsBuiltin);
        Assert.Equal(UserscriptTemplateConstants.DefaultBody, reset.Result.Content);

        var allRevisions = await host.LoadUserscriptRevisionsAsync(cancellationToken);
        Assert.Equal(11, allRevisions.Count);
        Assert.Equal(1, allRevisions[0].Revision);
        Assert.True(allRevisions[0].IsPinned);
        Assert.Equal(14, allRevisions[^1].Revision);
        Assert.DoesNotContain(allRevisions, item => item.Revision == 4);

        var logs = await GetEnvelopeAsync<IReadOnlyList<CookieEventDto>>(
            client,
            "api/YouTube/cookies/logs?source=script&limit=500",
            cancellationToken
        );
        Assert.True(logs.Success);
        var actions = logs.Result!.Select(item => item.Action).ToHashSet(StringComparer.Ordinal);
        Assert.Contains("userscript-saved", actions);
        Assert.Contains("userscript-pinned", actions);
        Assert.Contains("userscript-unpinned", actions);
        Assert.Contains("userscript-pruned", actions);
        Assert.Contains("userscript-restored", actions);
        Assert.Contains("userscript-reset", actions);
        Assert.All(logs.Result!, item => Assert.Equal("script", item.Source));
        Assert.All(
            logs.Result!,
            item => Assert.DoesNotContain("console.log", item.Message, StringComparison.Ordinal)
        );

        var limited = await GetEnvelopeAsync<IReadOnlyList<CookieEventDto>>(
            client,
            "api/YouTube/cookies/logs?source=script&limit=2",
            cancellationToken
        );
        Assert.Equal(2, limited.Result!.Count);
    }

    [Fact]
    public async Task OpenSyncAndClientLogRateLimitPerForwardedIp()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await ManagedCookiesHostFixture.StartAsync(
            cancellationToken,
            syncPermitLimit: 2,
            clientLogPermitLimit: 2,
            heartbeatPermitLimit: 2
        );
        using var anonymous = new HttpClient { BaseAddress = new Uri(host.BaseUrl) };

        for (var index = 0; index < 2; index++)
        {
            using var request = CreateTextRequest(
                "api/YouTube/cookies/yandex-music/sync",
                ".yandex.ru\tTRUE\t/\tTRUE\t1893456000\tSession_id\tvalue" + index
            );
            request.Headers.Add("X-Forwarded-For", "203.0.113.10, 10.0.0.1");
            using var response = await anonymous.SendAsync(request, cancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        using var limitedRequest = CreateTextRequest(
            "api/YouTube/cookies/yandex-music/sync",
            ".yandex.ru\tTRUE\t/\tTRUE\t1893456000\tSession_id\tvalue-limit"
        );
        limitedRequest.Headers.Add("X-Forwarded-For", "203.0.113.10, 10.0.0.1");
        using var limitedResponse = await anonymous.SendAsync(limitedRequest, cancellationToken);
        Assert.Equal(HttpStatusCode.TooManyRequests, limitedResponse.StatusCode);
        Assert.Contains(
            "application/problem+json",
            limitedResponse.Content.Headers.ContentType?.ToString(),
            StringComparison.Ordinal
        );

        using var otherClientRequest = CreateTextRequest(
            "api/YouTube/cookies/yandex-music/sync",
            ".yandex.ru\tTRUE\t/\tTRUE\t1893456000\tSession_id\tvalue-other"
        );
        otherClientRequest.Headers.Add("X-Forwarded-For", "203.0.113.11");
        using var otherClientResponse = await anonymous.SendAsync(
            otherClientRequest,
            cancellationToken
        );
        Assert.NotEqual(HttpStatusCode.TooManyRequests, otherClientResponse.StatusCode);

        for (var index = 0; index < 2; index++)
        {
            using var logResponse = await anonymous.PostAsJsonAsync(
                "api/YouTube/cookies/userscript/client-log",
                new CookieClientLogRequest("youtube", "info", "test-log", $"message-{index}"),
                ManagedCookiesHostFixture.JsonOptions,
                cancellationToken
            );
            Assert.Equal(HttpStatusCode.OK, logResponse.StatusCode);
        }

        using var limitedLog = await anonymous.PostAsJsonAsync(
            "api/YouTube/cookies/userscript/client-log",
            new CookieClientLogRequest("youtube", "info", "test-log", "message-limit"),
            ManagedCookiesHostFixture.JsonOptions,
            cancellationToken
        );
        Assert.Equal(HttpStatusCode.TooManyRequests, limitedLog.StatusCode);

        for (var index = 0; index < 2; index++)
        {
            using var heartbeatResponse = await anonymous.PostAsJsonAsync(
                "api/YouTube/cookies/userscript/heartbeat",
                new CookieUserscriptHeartbeatRequest(
                    "youtube",
                    UserscriptTemplateConstants.LoaderVersion,
                    index,
                    UserscriptCapabilityConstants.Required
                ),
                ManagedCookiesHostFixture.JsonOptions,
                cancellationToken
            );
            Assert.Equal(HttpStatusCode.OK, heartbeatResponse.StatusCode);
        }

        using var limitedHeartbeat = await anonymous.PostAsJsonAsync(
            "api/YouTube/cookies/userscript/heartbeat",
            new CookieUserscriptHeartbeatRequest("youtube"),
            ManagedCookiesHostFixture.JsonOptions,
            cancellationToken
        );
        Assert.Equal(HttpStatusCode.TooManyRequests, limitedHeartbeat.StatusCode);
    }

    [Fact]
    public async Task UserscriptHeartbeatAndAdminCommandsDriveCapabilitiesAndPendingFlags()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await ManagedCookiesHostFixture.StartAsync(cancellationToken);
        using var anonymous = new HttpClient { BaseAddress = new Uri(host.BaseUrl) };
        using var client = host.CreateClient();

        var firstHeartbeat = await PostHeartbeatAsync(
            anonymous,
            new CookieUserscriptHeartbeatRequest(
                "youtube",
                UserscriptTemplateConstants.LoaderVersion,
                0,
                [
                    UserscriptCapabilityConstants.GmCookie,
                    UserscriptCapabilityConstants.GmXmlHttpRequest,
                    UserscriptCapabilityConstants.GmGetValue,
                    UserscriptCapabilityConstants.GmSetValue,
                    UserscriptCapabilityConstants.UnsafeWindow,
                ]
            ),
            cancellationToken
        );
        Assert.True(firstHeartbeat.Success);
        Assert.False(firstHeartbeat.Result!.SyncRequested);

        var initialHealth = await GetEnvelopeAsync<CookieHealthDto>(
            client,
            "api/YouTube/cookies/health",
            cancellationToken
        );
        var initialYoutube = initialHealth.Result!.Providers.Single(item =>
            item.Provider == "youtube"
        );
        Assert.NotNull(initialYoutube.Userscript.Capabilities);
        Assert.Equal(
            UserscriptCapabilityConstants.All,
            initialYoutube.Userscript.Capabilities!.Select(item => item.Key)
        );
        Assert.True(
            initialYoutube
                .Userscript.Capabilities!.Single(item =>
                    item.Key == UserscriptCapabilityConstants.GmCookie
                )
                .Available
        );
        Assert.True(
            initialYoutube
                .Userscript.Capabilities!.Single(item =>
                    item.Key == UserscriptCapabilityConstants.UnsafeWindow
                )
                .Available
        );
        Assert.False(
            initialYoutube
                .Userscript.Capabilities!.Single(item =>
                    item.Key == UserscriptCapabilityConstants.GmNotification
                )
                .Available
        );
        Assert.False(initialYoutube.Userscript.SyncRequestPending);
        Assert.False(initialYoutube.Userscript.PingPending);

        using var anonymousSyncRequest = await anonymous.PostAsync(
            "api/YouTube/cookies/youtube/userscript/sync-request",
            content: null,
            cancellationToken
        );
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousSyncRequest.StatusCode);

        using var syncRequestResponse = await client.PostAsync(
            "api/YouTube/cookies/youtube/userscript/sync-request",
            content: null,
            cancellationToken
        );
        Assert.True(syncRequestResponse.IsSuccessStatusCode);
        var syncRequestEnvelope = JsonSerializer.Deserialize<OperationResult>(
            await syncRequestResponse.Content.ReadAsStringAsync(cancellationToken),
            ManagedCookiesHostFixture.JsonOptions
        );
        Assert.NotNull(syncRequestEnvelope);
        Assert.True(syncRequestEnvelope!.Success);

        await Task.Delay(20, cancellationToken);
        var requestedHealth = await GetEnvelopeAsync<CookieHealthDto>(
            client,
            "api/YouTube/cookies/health",
            cancellationToken
        );
        var requestedYoutube = requestedHealth.Result!.Providers.Single(item =>
            item.Provider == "youtube"
        );
        Assert.True(requestedYoutube.Userscript.SyncRequestPending);
        Assert.False(requestedYoutube.Userscript.PingPending);

        var secondHeartbeat = await PostHeartbeatAsync(
            anonymous,
            new CookieUserscriptHeartbeatRequest("youtube"),
            cancellationToken
        );
        Assert.True(secondHeartbeat.Success);
        Assert.True(secondHeartbeat.Result!.SyncRequested);

        using var pingResponse = await client.PostAsync(
            "api/YouTube/cookies/yandex-music/userscript/ping",
            content: null,
            cancellationToken
        );
        Assert.True(pingResponse.IsSuccessStatusCode);

        await Task.Delay(20, cancellationToken);
        var pingHealth = await GetEnvelopeAsync<CookieHealthDto>(
            client,
            "api/YouTube/cookies/health",
            cancellationToken
        );
        var pingingYoutube = pingHealth.Result!.Providers.Single(item =>
            item.Provider == "youtube"
        );
        var pingingYandex = pingHealth.Result.Providers.Single(item =>
            item.Provider == "yandex-music"
        );
        Assert.False(pingingYoutube.Userscript.PingPending);
        Assert.True(pingingYoutube.Userscript.SyncRequestPending);
        Assert.True(pingingYandex.Userscript.PingPending);

        await PostHeartbeatAsync(
            anonymous,
            new CookieUserscriptHeartbeatRequest(
                "yandex-music",
                UserscriptTemplateConstants.LoaderVersion,
                0,
                UserscriptCapabilityConstants.All
            ),
            cancellationToken
        );
        var pongHealth = await GetEnvelopeAsync<CookieHealthDto>(
            client,
            "api/YouTube/cookies/health",
            cancellationToken
        );
        var pongYandex = pongHealth.Result!.Providers.Single(item =>
            item.Provider == "yandex-music"
        );
        Assert.False(pongYandex.Userscript.PingPending);

        var invalid = await PostHeartbeatAsync(
            anonymous,
            new CookieUserscriptHeartbeatRequest("unknown"),
            cancellationToken
        );
        Assert.False(invalid.Success);
        Assert.False(string.IsNullOrWhiteSpace(invalid.ErrorMessage));
    }

    [Fact]
    public async Task FailedTrackIsRememberedAsCanaryAndProbeRotatesIt()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await ManagedCookiesHostFixture.StartAsync(cancellationToken);
        using var client = host.CreateClient();
        host.Executor.SetProbeOutcome(CookieProbeOutcome.Verified);
        var saved = await host.UploadAsync(
            client,
            "youtube",
            ".youtube.com\tTRUE\t/\tTRUE\t1893456000\t__Secure-3PSID\tsync-secret-value",
            cancellationToken
        );
        Assert.True(saved.Succeeded, saved.Message);
        Assert.Equal(
            0,
            saved.Status.Providers.Single(item => item.Provider == "youtube").ProbeTargetCount
        );

        const string trackUrl = "https://www.youtube.com/watch?v=i9lYwVm1NDg";
        host.Executor.SetProbeOutcome(CookieProbeOutcome.Rejected);
        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var failed = await client.GetAsync(
                $"api/YouTube/media?url={Uri.EscapeDataString(trackUrl)}",
                cancellationToken
            );
            Assert.False(failed.IsSuccessStatusCode);
        }

        var recorded = Assert.Single(await LoadProbeTargetsAsync(host, cancellationToken));
        Assert.Equal("youtube", recorded.Provider);
        Assert.Equal(trackUrl, recorded.Target);
        Assert.Equal(2, recorded.FailureCount);
        Assert.Null(recorded.LastCheckedAtUtc);
        Assert.True(recorded.LastFailedAtUtc >= recorded.FirstFailedAtUtc);

        host.Executor.SetProbeOutcome(CookieProbeOutcome.Verified);
        var verified = await host.VerifyAsync(client, "youtube", cancellationToken);
        Assert.True(verified.Succeeded, verified.Message);
        Assert.Equal("verified", verified.Outcome);
        Assert.Equal(
            1,
            verified.Status.Providers.Single(item => item.Provider == "youtube").ProbeTargetCount
        );
        var afterProbe = Assert.Single(await LoadProbeTargetsAsync(host, cancellationToken));
        Assert.Equal(2, afterProbe.FailureCount);
        Assert.NotNull(afterProbe.LastCheckedAtUtc);
        Assert.Equal("verified", afterProbe.LastCheckedOutcome);
        Assert.Null(afterProbe.LastCheckedMessage);
        using var statusResponse = await client.GetAsync("api/YouTube/cookies", cancellationToken);
        var statusBody = await statusResponse.Content.ReadAsStringAsync(cancellationToken);
        Assert.Contains("\"probeTargetCount\":1", statusBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HealthEndpointReportsVerdictsSyncHeadersHeartbeatAndProbeState()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await ManagedCookiesHostFixture.StartAsync(cancellationToken);
        using var anonymous = new HttpClient { BaseAddress = new Uri(host.BaseUrl) };
        using var client = host.CreateClient();

        using var anonymousHealth = await anonymous.GetAsync(
            "api/YouTube/cookies/health",
            cancellationToken
        );
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousHealth.StatusCode);

        var initial = await GetEnvelopeAsync<CookieHealthDto>(
            client,
            "api/YouTube/cookies/health",
            cancellationToken
        );
        Assert.True(initial.Success);
        Assert.True(initial.Result!.DatabaseAvailable);
        Assert.Equal(2, initial.Result.Providers.Length);
        var initialYoutube = initial.Result.Providers.Single(item => item.Provider == "youtube");
        Assert.Equal("environment_fallback", initialYoutube.Verdict);
        Assert.Contains("Резервный файл", initialYoutube.Summary, StringComparison.Ordinal);

        var heartbeatResponse = await anonymous.PostAsJsonAsync(
            "api/YouTube/cookies/userscript/client-log",
            new CookieClientLogRequest(
                "youtube",
                "info",
                "heartbeat",
                "Userscript активен (startup).",
                UserscriptTemplateConstants.LoaderVersion,
                0
            ),
            ManagedCookiesHostFixture.JsonOptions,
            cancellationToken
        );
        Assert.Equal(HttpStatusCode.OK, heartbeatResponse.StatusCode);

        var logsAfterHeartbeat = await GetEnvelopeAsync<IReadOnlyList<CookieEventDto>>(
            client,
            "api/YouTube/cookies/logs?provider=youtube&source=client",
            cancellationToken
        );
        Assert.True(logsAfterHeartbeat.Success);
        Assert.Empty(logsAfterHeartbeat.Result!);

        var afterHeartbeat = await GetEnvelopeAsync<CookieHealthDto>(
            client,
            "api/YouTube/cookies/health",
            cancellationToken
        );
        var heartbeatYoutube = afterHeartbeat.Result!.Providers.Single(item =>
            item.Provider == "youtube"
        );
        Assert.True(heartbeatYoutube.Userscript.IsOnline);
        Assert.Equal("heartbeat", heartbeatYoutube.Userscript.LastSeenKind);
        Assert.Equal(
            UserscriptTemplateConstants.LoaderVersion,
            heartbeatYoutube.Userscript.LoaderVersion
        );
        Assert.False(heartbeatYoutube.Userscript.LoaderOutdated);
        Assert.Equal(0, heartbeatYoutube.Userscript.ScriptRevision);
        Assert.Equal(0, heartbeatYoutube.Userscript.ActiveScriptRevision);
        Assert.Null(heartbeatYoutube.Userscript.LastClientLog);

        var clientLogResponse = await anonymous.PostAsJsonAsync(
            "api/YouTube/cookies/userscript/client-log",
            new CookieClientLogRequest(
                "youtube",
                "warning",
                "sync-rejected",
                "Присланные cookies отклонены.",
                UserscriptTemplateConstants.LoaderVersion,
                0
            ),
            ManagedCookiesHostFixture.JsonOptions,
            cancellationToken
        );
        Assert.Equal(HttpStatusCode.OK, clientLogResponse.StatusCode);
        var afterClientLog = await GetEnvelopeAsync<CookieHealthDto>(
            client,
            "api/YouTube/cookies/health",
            cancellationToken
        );
        var clientLogYoutube = afterClientLog.Result!.Providers.Single(item =>
            item.Provider == "youtube"
        );
        Assert.NotNull(clientLogYoutube.Userscript.LastClientLog);
        Assert.Equal("warning", clientLogYoutube.Userscript.LastClientLog!.Level);
        Assert.Equal("sync-rejected", clientLogYoutube.Userscript.LastClientLog.Action);
        Assert.Equal("environment_fallback", clientLogYoutube.Verdict);
        var logsAfterClient = await GetEnvelopeAsync<IReadOnlyList<CookieEventDto>>(
            client,
            "api/YouTube/cookies/logs?provider=youtube&source=client",
            cancellationToken
        );
        Assert.Single(logsAfterClient.Result!);

        host.Executor.SetProbeOutcome(CookieProbeOutcome.Verified);
        using var syncRequest = CreateTextRequest(
            "api/YouTube/cookies/youtube/sync",
            ".youtube.com\tTRUE\t/\tTRUE\t1893456000\t__Secure-3PSID\thealth-secret-value"
        );
        syncRequest.Headers.Add("X-MARS-Loader-Version", UserscriptTemplateConstants.LoaderVersion);
        syncRequest.Headers.Add("X-MARS-Script-Revision", "0");
        using var syncResponse = await anonymous.SendAsync(syncRequest, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, syncResponse.StatusCode);
        var syncBody = await syncResponse.Content.ReadAsStringAsync(cancellationToken);
        Assert.DoesNotContain("health-secret-value", syncBody, StringComparison.Ordinal);
        var synced = JsonSerializer.Deserialize<OperationResult<CookieOperationResultDto>>(
            syncBody,
            ManagedCookiesHostFixture.JsonOptions
        )!;
        Assert.True(synced.Success, synced.ErrorMessage);
        Assert.Equal("saved", synced.Result!.Outcome);

        var afterSync = await GetEnvelopeAsync<CookieHealthDto>(
            client,
            "api/YouTube/cookies/health",
            cancellationToken
        );
        var syncedYoutube = afterSync.Result!.Providers.Single(item => item.Provider == "youtube");
        Assert.Equal("ok", syncedYoutube.Verdict);
        Assert.True(syncedYoutube.Backend.Configured);
        Assert.True(syncedYoutube.Backend.Active);
        Assert.Equal(1, syncedYoutube.Backend.Revision);
        Assert.Equal(1, syncedYoutube.LastSync!.Revision);
        Assert.True(syncedYoutube.LastSync.MatchesStoredJar);
        Assert.Equal(1, syncedYoutube.LastSync.CookieCount);
        Assert.Equal("userscript", syncedYoutube.Probe.Source);
        Assert.Equal("candidate", syncedYoutube.Probe.Scope);
        Assert.Equal("verified", syncedYoutube.Probe.Outcome);
        Assert.Null(syncedYoutube.Probe.Stage);

        host.Executor.SetProbeOutcome(CookieProbeOutcome.Rejected);
        var verify = await host.VerifyAsync(client, "youtube", cancellationToken);
        Assert.False(verify.Succeeded);
        Assert.Equal("rejected", verify.Outcome);
        var afterRejectedVerify = await GetEnvelopeAsync<CookieHealthDto>(
            client,
            "api/YouTube/cookies/health",
            cancellationToken
        );
        var rejectedYoutube = afterRejectedVerify.Result!.Providers.Single(item =>
            item.Provider == "youtube"
        );
        Assert.Equal("rejected", rejectedYoutube.Verdict);
        Assert.Equal("active", rejectedYoutube.Probe.Scope);
        Assert.Equal("rejected", rejectedYoutube.Probe.Outcome);
        Assert.Equal("reference", rejectedYoutube.Probe.Stage);
        Assert.NotNull(rejectedYoutube.Probe.FailedTarget);
        Assert.DoesNotContain("secret", rejectedYoutube.Probe.FailedTarget!.Label);
        Assert.True(rejectedYoutube.Backend.Active);
        Assert.Equal("rejected", rejectedYoutube.Backend.VerificationStatus);
    }

    private static async Task<IReadOnlyList<CookieProbeTargetEntity>> LoadProbeTargetsAsync(
        ManagedCookiesHostFixture host,
        CancellationToken cancellationToken
    )
    {
        var options = new DbContextOptionsBuilder<YouTubeCookiesDbContext>()
            .UseNpgsql(host.ConnectionString)
            .Options;
        await using var context = new YouTubeCookiesDbContext(options);

        return await context
            .ProbeTargets.AsNoTracking()
            .OrderBy(item => item.Target)
            .ToListAsync(cancellationToken);
    }

    private static async Task<
        OperationResult<CookieUserscriptHeartbeatResultDto>
    > PostHeartbeatAsync(
        HttpClient client,
        CookieUserscriptHeartbeatRequest request,
        CancellationToken cancellationToken
    )
    {
        using var response = await client.PostAsJsonAsync(
            "api/YouTube/cookies/userscript/heartbeat",
            request,
            ManagedCookiesHostFixture.JsonOptions,
            cancellationToken
        );
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var envelope = JsonSerializer.Deserialize<
            OperationResult<CookieUserscriptHeartbeatResultDto>
        >(body, ManagedCookiesHostFixture.JsonOptions);
        Assert.NotNull(envelope);

        return envelope!;
    }

    private static async Task<OperationResult<T>> GetEnvelopeAsync<T>(
        HttpClient client,
        string url,
        CancellationToken cancellationToken
    )
    {
        using var response = await client.GetAsync(url, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        Assert.True(response.IsSuccessStatusCode, body);
        var envelope = JsonSerializer.Deserialize<OperationResult<T>>(
            body,
            ManagedCookiesHostFixture.JsonOptions
        );
        Assert.NotNull(envelope);

        return envelope!;
    }

    private static async Task<OperationResult<CookieUserscriptDocumentDto>> PutUserscriptAsync(
        HttpClient client,
        string content,
        CancellationToken cancellationToken
    )
    {
        using var response = await client.PutAsJsonAsync(
            "api/YouTube/cookies/userscript",
            new CookieUserscriptSaveRequest(content),
            ManagedCookiesHostFixture.JsonOptions,
            cancellationToken
        );
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        Assert.True(response.IsSuccessStatusCode, body);
        var envelope = JsonSerializer.Deserialize<OperationResult<CookieUserscriptDocumentDto>>(
            body,
            ManagedCookiesHostFixture.JsonOptions
        );

        return envelope!;
    }

    private static async Task<OperationResult<CookieUserscriptRevisionDto>> PinRevisionAsync(
        HttpClient client,
        int revision,
        bool pinned,
        CancellationToken cancellationToken
    )
    {
        using var response = await client.PutAsJsonAsync(
            $"api/YouTube/cookies/userscript/revisions/{revision}/pin",
            new CookieUserscriptPinRequest(pinned),
            ManagedCookiesHostFixture.JsonOptions,
            cancellationToken
        );
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        Assert.True(response.IsSuccessStatusCode, body);
        var envelope = JsonSerializer.Deserialize<OperationResult<CookieUserscriptRevisionDto>>(
            body,
            ManagedCookiesHostFixture.JsonOptions
        );

        return envelope!;
    }

    private static HttpRequestMessage CreateTextRequest(string url, string content)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(content, Encoding.UTF8, "text/plain"),
        };

        return request;
    }

    private static async Task<HttpResponseMessage> PostTextAsync(
        HttpClient client,
        string url,
        string content,
        CancellationToken cancellationToken
    )
    {
        using var request = CreateTextRequest(url, content);

        return await client.SendAsync(request, cancellationToken);
    }

    private static async Task<OperationResult<CookieOperationResultDto>> PostSyncAsync(
        HttpClient client,
        string url,
        string content,
        CancellationToken cancellationToken
    )
    {
        using var response = await PostTextAsync(client, url, content, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var envelope = JsonSerializer.Deserialize<OperationResult<CookieOperationResultDto>>(
            body,
            ManagedCookiesHostFixture.JsonOptions
        );
        Assert.NotNull(envelope);

        return envelope!;
    }
}
