using System.Text.RegularExpressions;
using MARS.Shared.Constants.YouTube;
using MARS.YouTube.Application.Cookies;

namespace MARS.YouTube.Tests;

public class UserscriptTemplateTests
{
    [Fact]
    public void DefaultBodyImplementsAutoSyncContract()
    {
        var body = UserscriptTemplateConstants.DefaultBody;

        Assert.Contains("# Netscape HTTP Cookie File", body, StringComparison.Ordinal);
        Assert.Contains("GM_cookie", body, StringComparison.Ordinal);
        Assert.Contains("GM_xmlhttpRequest", body, StringComparison.Ordinal);
        Assert.Contains("GM_getValue", body, StringComparison.Ordinal);
        Assert.Contains("GM_setValue", body, StringComparison.Ordinal);
        Assert.Contains("GM_notification", body, StringComparison.Ordinal);
        Assert.Contains("GM_registerMenuCommand", body, StringComparison.Ordinal);
        Assert.Contains("Синхронизировать cookies MARS", body, StringComparison.Ordinal);
        Assert.Contains("Content-Type': 'text/plain;charset=utf-8", body, StringComparison.Ordinal);
        Assert.Contains("providerRoots[provider]", body, StringComparison.Ordinal);
        Assert.Contains(
            "api/YouTube/cookies/' + encodeURIComponent(provider) + '/sync",
            body,
            StringComparison.Ordinal
        );
        Assert.Contains("rejected", body, StringComparison.Ordinal);
        Assert.Contains("verification-unavailable", body, StringComparison.Ordinal);
        Assert.Contains("#HttpOnly_", body, StringComparison.Ordinal);
        Assert.Contains("60000", body, StringComparison.Ordinal);
        Assert.Contains("timeout: 120000", body, StringComparison.Ordinal);
        Assert.Contains("focus", body, StringComparison.Ordinal);
        Assert.Contains("reportClientLog", body, StringComparison.Ordinal);
        Assert.Contains("X-MARS-Loader-Version", body, StringComparison.Ordinal);
        Assert.Contains("X-MARS-Script-Revision", body, StringComparison.Ordinal);
        Assert.Contains("loaderVersion", body, StringComparison.Ordinal);
        Assert.Contains("scriptRevision", body, StringComparison.Ordinal);
        Assert.DoesNotContain("console.log", body, StringComparison.Ordinal);
    }

    [Fact]
    public void DefaultBodyImplementsCommandHeartbeatContract()
    {
        var body = UserscriptTemplateConstants.DefaultBody;

        Assert.Contains("api/YouTube/cookies/userscript/heartbeat", body, StringComparison.Ordinal);
        Assert.Contains("'Content-Type': 'application/json'", body, StringComparison.Ordinal);
        Assert.Contains("provider: provider", body, StringComparison.Ordinal);
        Assert.Contains("loaderVersion: loaderVersion", body, StringComparison.Ordinal);
        Assert.Contains("scriptRevision: scriptRevision", body, StringComparison.Ordinal);
        Assert.Contains("capabilities: collectCapabilities()", body, StringComparison.Ordinal);
        Assert.Contains("gm-cookie", body, StringComparison.Ordinal);
        Assert.Contains("gm-xmlhttp-request", body, StringComparison.Ordinal);
        Assert.Contains("gm-get-value", body, StringComparison.Ordinal);
        Assert.Contains("gm-set-value", body, StringComparison.Ordinal);
        Assert.Contains("gm-notification", body, StringComparison.Ordinal);
        Assert.Contains("gm-register-menu-command", body, StringComparison.Ordinal);
        Assert.Contains("unsafe-window", body, StringComparison.Ordinal);
        Assert.Contains("typeof unsafeWindow !== 'undefined'", body, StringComparison.Ordinal);
        Assert.Contains("parsed.result.syncRequested === true", body, StringComparison.Ordinal);
        Assert.Contains("checkAndSync(true)", body, StringComparison.Ordinal);
        Assert.Contains("heartbeatIntervalMs = 15000", body, StringComparison.Ordinal);
        Assert.Contains("heartbeatThrottleMs = 5000", body, StringComparison.Ordinal);
        Assert.Contains("visibilitychange", body, StringComparison.Ordinal);
        Assert.Contains("}, heartbeatIntervalMs);", body, StringComparison.Ordinal);
        Assert.Contains("onabort: function () {", body, StringComparison.Ordinal);
        Assert.True(
            Regex.Matches(body, @"(?<!var )\bheartbeatInFlight = false;").Count >= 5,
            "heartbeatInFlight должен сбрасываться в onload/onerror/ontimeout/onabort и catch."
        );
        Assert.Contains("triggerHeartbeat();", body, StringComparison.Ordinal);
    }

    [Fact]
    public void CapabilityKeysMatchConstantsAndDefaultBody()
    {
        var expected = new[]
        {
            "gm-cookie",
            "gm-xmlhttp-request",
            "gm-get-value",
            "gm-set-value",
            "gm-notification",
            "gm-register-menu-command",
            "unsafe-window",
        };

        Assert.Equal(expected, UserscriptCapabilityConstants.All);
        Assert.Equal(expected.Take(4), UserscriptCapabilityConstants.Required);

        var body = UserscriptTemplateConstants.DefaultBody;
        var detectedKeys = Regex
            .Matches(body, @"capabilities\.push\('([^']+)'\)")
            .Select(match => match.Groups[1].Value)
            .ToArray();

        Assert.Equal(UserscriptCapabilityConstants.All, detectedKeys);
        Assert.All(
            UserscriptCapabilityConstants.All,
            key => Assert.Contains($"capabilities.push('{key}');", body, StringComparison.Ordinal)
        );
    }

    [Fact]
    public void LoaderSendsHeartbeatWithVersionAndThrottlesFocus()
    {
        var loader = UserscriptTemplate.BuildLoader("https://mars.example.com/");

        Assert.Contains("var scriptRevision = null;", loader, StringComparison.Ordinal);
        Assert.Contains("loaderVersion: loaderVersion", loader, StringComparison.Ordinal);
        Assert.Contains("scriptRevision: scriptRevision", loader, StringComparison.Ordinal);
        Assert.Contains("action: 'heartbeat'", loader, StringComparison.Ordinal);
        Assert.Contains("heartbeatIntervalMs = 300000", loader, StringComparison.Ordinal);
        Assert.Contains("function sendHeartbeat(reason)", loader, StringComparison.Ordinal);
        Assert.Contains("sendHeartbeat('startup');", loader, StringComparison.Ordinal);
        Assert.Contains("sendHeartbeat('interval');", loader, StringComparison.Ordinal);
        Assert.Contains("sendHeartbeat('focus');", loader, StringComparison.Ordinal);
        Assert.Contains(
            "Date.now() - lastHeartbeatAt >= heartbeatIntervalMs",
            loader,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "scriptRevision = Number(runtime.revision);",
            loader,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void LoaderHasRequiredMetadataAndRuntimeContract()
    {
        var loader = UserscriptTemplate.BuildLoader("https://mars.example.com/");

        Assert.Contains("@version      1.1.4", loader, StringComparison.Ordinal);
        Assert.Contains("@match        https://*.youtube.com/*", loader, StringComparison.Ordinal);
        Assert.Contains("@match        https://*.google.com/*", loader, StringComparison.Ordinal);
        Assert.Contains(
            "@match        https://*.googlevideo.com/*",
            loader,
            StringComparison.Ordinal
        );
        Assert.Contains("@match        https://*.yandex.ru/*", loader, StringComparison.Ordinal);
        Assert.Contains("@match        https://*.yandex.com/*", loader, StringComparison.Ordinal);
        Assert.Contains("@match        https://*.yandex.net/*", loader, StringComparison.Ordinal);
        Assert.Contains("@match        https://*.yandex.kz/*", loader, StringComparison.Ordinal);
        Assert.Contains("@match        https://*.yandex.by/*", loader, StringComparison.Ordinal);
        Assert.Contains("@match        https://*.yandex.ua/*", loader, StringComparison.Ordinal);
        Assert.Contains("yandexMusicHosts.indexOf(hostname)", loader, StringComparison.Ordinal);
        Assert.Contains("@grant        GM_cookie", loader, StringComparison.Ordinal);
        Assert.Contains("@grant        GM_xmlhttpRequest", loader, StringComparison.Ordinal);
        Assert.Contains("@grant        GM_getValue", loader, StringComparison.Ordinal);
        Assert.Contains("@grant        GM_setValue", loader, StringComparison.Ordinal);
        Assert.Contains("@grant        GM_notification", loader, StringComparison.Ordinal);
        Assert.Contains("@grant        GM_registerMenuCommand", loader, StringComparison.Ordinal);
        Assert.Contains("@grant        unsafeWindow", loader, StringComparison.Ordinal);
        Assert.Contains("@connect      mars.example.com", loader, StringComparison.Ordinal);
        Assert.Contains("@run-at       document-idle", loader, StringComparison.Ordinal);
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
        Assert.Contains(
            "var baseUrl = \"https://mars.example.com\";",
            loader,
            StringComparison.Ordinal
        );
        Assert.Contains("providerRoots", loader, StringComparison.Ordinal);
        Assert.Contains("yandex-music", loader, StringComparison.Ordinal);
        Assert.Contains("googlevideo.com", loader, StringComparison.Ordinal);
        Assert.Contains("gm-cookie-unavailable", loader, StringComparison.Ordinal);
        Assert.Contains("runtime-cache-fallback", loader, StringComparison.Ordinal);
        Assert.Contains("runtime-exec-failed", loader, StringComparison.Ordinal);
        Assert.Contains("userscript-runtime", loader, StringComparison.Ordinal);
        Assert.Contains("userscript/client-log", loader, StringComparison.Ordinal);
        Assert.Contains("timeout: 30000", loader, StringComparison.Ordinal);
        Assert.Contains("'GM_cookie'", loader, StringComparison.Ordinal);
        Assert.Contains("'baseUrl'", loader, StringComparison.Ordinal);
        Assert.Contains("'loaderVersion'", loader, StringComparison.Ordinal);
        Assert.Contains("'scriptRevision'", loader, StringComparison.Ordinal);
        Assert.Contains("'provider'", loader, StringComparison.Ordinal);
        Assert.Contains("'hostname'", loader, StringComparison.Ordinal);
        Assert.Contains("'providerRoots'", loader, StringComparison.Ordinal);
        Assert.Contains("'reportClientLog'", loader, StringComparison.Ordinal);
        Assert.Contains("trustedTypes.createPolicy", loader, StringComparison.Ordinal);
        Assert.Contains("createScript", loader, StringComparison.Ordinal);
        Assert.Contains(
            "factory = eval(toTrustedScript(wrapper))",
            loader,
            StringComparison.Ordinal
        );
        Assert.Contains("pageEval", loader, StringComparison.Ordinal);
        Assert.Contains("trustedTypesDiagnostics", loader, StringComparison.Ordinal);
        Assert.Contains("new Function(", loader, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("not-a-url")]
    [InlineData("ftp://mars.example.com")]
    [InlineData("file:///etc/passwd")]
    public void BuildLoaderRejectsInvalidBaseUrl(string baseUrl)
    {
        Assert.Throws<ArgumentException>(() => UserscriptTemplate.BuildLoader(baseUrl));
    }
}
