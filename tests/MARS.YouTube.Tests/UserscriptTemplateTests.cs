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
    public void UserscriptSendsHeartbeatWithVersionAndThrottlesFocus()
    {
        var script = UserscriptTemplate.BuildUserscript(
            "https://mars.example.com/",
            "Production",
            UserscriptTemplateConstants.DefaultBody,
            4
        );

        Assert.Contains("var scriptRevision = 4;", script, StringComparison.Ordinal);
        Assert.Contains("loaderVersion: loaderVersion", script, StringComparison.Ordinal);
        Assert.Contains("scriptRevision: scriptRevision", script, StringComparison.Ordinal);
        Assert.Contains("action: 'heartbeat'", script, StringComparison.Ordinal);
        Assert.Contains("heartbeatIntervalMs = 300000", script, StringComparison.Ordinal);
        Assert.Contains("function sendHeartbeat(reason)", script, StringComparison.Ordinal);
        Assert.Contains("sendHeartbeat('startup');", script, StringComparison.Ordinal);
        Assert.Contains("sendHeartbeat('interval');", script, StringComparison.Ordinal);
        Assert.Contains("sendHeartbeat('focus');", script, StringComparison.Ordinal);
        Assert.Contains(
            "Date.now() - lastHeartbeatAt >= heartbeatIntervalMs",
            script,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void UserscriptHasRequiredMetadataAndPreamble()
    {
        var script = UserscriptTemplate.BuildUserscript(
            "https://mars.example.com/",
            "Production",
            UserscriptTemplateConstants.DefaultBody,
            0
        );

        Assert.Contains("@version      2.0.0.0", script, StringComparison.Ordinal);
        Assert.Contains(
            "@name         MARS Cookies Sync Loader (prod · mars.example.com)",
            script,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "@namespace    https://github.com/RXDCODX/MARS/mars.example.com",
            script,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "@description  Синхронизирует cookies MARS с выбранным провайдером",
            script,
            StringComparison.Ordinal
        );
        Assert.Contains("@match        https://*.youtube.com/*", script, StringComparison.Ordinal);
        Assert.Contains("@match        https://*.google.com/*", script, StringComparison.Ordinal);
        Assert.Contains(
            "@match        https://*.googlevideo.com/*",
            script,
            StringComparison.Ordinal
        );
        Assert.Contains("@match        https://*.yandex.ru/*", script, StringComparison.Ordinal);
        Assert.Contains("@match        https://*.yandex.com/*", script, StringComparison.Ordinal);
        Assert.Contains("@match        https://*.yandex.net/*", script, StringComparison.Ordinal);
        Assert.Contains("@match        https://*.yandex.kz/*", script, StringComparison.Ordinal);
        Assert.Contains("@match        https://*.yandex.by/*", script, StringComparison.Ordinal);
        Assert.Contains("@match        https://*.yandex.ua/*", script, StringComparison.Ordinal);
        Assert.Contains("yandexMusicHosts.indexOf(hostname)", script, StringComparison.Ordinal);
        Assert.Contains("@grant        GM_cookie", script, StringComparison.Ordinal);
        Assert.Contains("@grant        GM_xmlhttpRequest", script, StringComparison.Ordinal);
        Assert.Contains("@grant        GM_getValue", script, StringComparison.Ordinal);
        Assert.Contains("@grant        GM_setValue", script, StringComparison.Ordinal);
        Assert.Contains("@grant        GM_notification", script, StringComparison.Ordinal);
        Assert.Contains("@grant        GM_registerMenuCommand", script, StringComparison.Ordinal);
        Assert.Contains("@grant        unsafeWindow", script, StringComparison.Ordinal);
        Assert.Contains("@connect      mars.example.com", script, StringComparison.Ordinal);
        Assert.Contains("@run-at       document-idle", script, StringComparison.Ordinal);
        Assert.Contains(
            "@updateURL    https://mars.example.com/api/YouTube/cookies/userscript.user.js",
            script,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "@downloadURL  https://mars.example.com/api/YouTube/cookies/userscript.user.js",
            script,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "var baseUrl = \"https://mars.example.com\";",
            script,
            StringComparison.Ordinal
        );
        Assert.Contains("var loaderVersion = '2.0.0';", script, StringComparison.Ordinal);
        Assert.Contains("var scriptRevision = 0;", script, StringComparison.Ordinal);
        Assert.Contains("providerRoots", script, StringComparison.Ordinal);
        Assert.Contains("yandex-music", script, StringComparison.Ordinal);
        Assert.Contains("googlevideo.com", script, StringComparison.Ordinal);
        Assert.Contains("function sanitizeLogText(", script, StringComparison.Ordinal);
        Assert.Contains("function reportClientLog(", script, StringComparison.Ordinal);
        Assert.Contains("function notify(text)", script, StringComparison.Ordinal);
        Assert.Contains(
            "function reportGmCookieUnavailable(reason)",
            script,
            StringComparison.Ordinal
        );
        Assert.Contains("gm-cookie-unavailable", script, StringComparison.Ordinal);
        Assert.Contains("userscript/client-log", script, StringComparison.Ordinal);
        Assert.Contains("function __marsRunBody() {", script, StringComparison.Ordinal);

        var gmCookieCheck = script.IndexOf(
            "typeof GM_cookie === 'undefined'",
            StringComparison.Ordinal
        );
        var bodyCall = script.IndexOf("__marsRunBody();", StringComparison.Ordinal);
        Assert.True(gmCookieCheck >= 0);
        Assert.True(bodyCall > gmCookieCheck);

        Assert.DoesNotContain("new Function", script, StringComparison.Ordinal);
        Assert.DoesNotContain("eval", script, StringComparison.Ordinal);
        Assert.DoesNotContain("trustedTypes", script, StringComparison.Ordinal);
        Assert.DoesNotContain("userscript-runtime", script, StringComparison.Ordinal);
        Assert.DoesNotContain("mars_cookies_runtime_cache", script, StringComparison.Ordinal);
        Assert.DoesNotContain("runtime-exec-failed", script, StringComparison.Ordinal);
        Assert.DoesNotContain("runtime-cache-fallback", script, StringComparison.Ordinal);
    }

    [Fact]
    public void UserscriptEmbedsBodyVerbatimInStaticFunction()
    {
        var content =
            "  // __NAME__ __VERSION__ __BASE_URL__ __HOST__ __SCRIPT_REVISION__ __MARS_BODY__\n"
            + "  var marker = '__NAMESPACE__';\n"
            + "  return;\n";
        var script = UserscriptTemplate.BuildUserscript(
            "https://mars.example.com/",
            "Production",
            content,
            7
        );

        Assert.Contains("@version      2.0.0.7", script, StringComparison.Ordinal);
        Assert.Contains("var scriptRevision = 7;", script, StringComparison.Ordinal);
        Assert.Contains("var loaderVersion = '2.0.0';", script, StringComparison.Ordinal);
        Assert.Contains(
            "// @name         MARS Cookies Sync Loader (prod · mars.example.com)",
            script,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "  function __marsRunBody() {\n" + content + "\n  }",
            script,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "  // __NAME__ __VERSION__ __BASE_URL__ __HOST__ __SCRIPT_REVISION__ __MARS_BODY__",
            script,
            StringComparison.Ordinal
        );
        Assert.Contains("  var marker = '__NAMESPACE__';", script, StringComparison.Ordinal);
        Assert.DoesNotContain("// @name         __NAME__", script, StringComparison.Ordinal);
    }

    [Fact]
    public void UserscriptIdentitySeparatesEnvironmentsAndHosts()
    {
        var dev = UserscriptTemplate.BuildUserscript(
            "http://localhost:6001/",
            "Development",
            UserscriptTemplateConstants.DefaultBody,
            0
        );
        var prod = UserscriptTemplate.BuildUserscript(
            "https://mars.example.com/",
            "Production",
            UserscriptTemplateConstants.DefaultBody,
            0
        );
        var prodLocal = UserscriptTemplate.BuildUserscript(
            "http://localhost:7001/",
            "Production",
            UserscriptTemplateConstants.DefaultBody,
            0
        );

        Assert.Contains(
            "// @name         MARS Cookies Sync Loader (dev · localhost:6001)",
            dev,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "// @namespace    https://github.com/RXDCODX/MARS/localhost:6001",
            dev,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "// @updateURL    http://localhost:6001/api/YouTube/cookies/userscript.user.js",
            dev,
            StringComparison.Ordinal
        );
        Assert.Contains("// @connect      localhost", dev, StringComparison.Ordinal);

        Assert.Contains(
            "// @name         MARS Cookies Sync Loader (prod · mars.example.com)",
            prod,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "// @namespace    https://github.com/RXDCODX/MARS/mars.example.com",
            prod,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "// @updateURL    https://mars.example.com/api/YouTube/cookies/userscript.user.js",
            prod,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "// @name         MARS Cookies Sync Loader (prod · localhost:7001)",
            prodLocal,
            StringComparison.Ordinal
        );
        Assert.DoesNotContain("localhost:6001", prod, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Development", "dev")]
    [InlineData(" production ", "prod")]
    [InlineData("Staging", "staging")]
    [InlineData("", "unknown")]
    [InlineData("   ", "unknown")]
    public void UserscriptEnvironmentLabelIsNormalized(string environmentName, string expected)
    {
        var script = UserscriptTemplate.BuildUserscript(
            "https://mars.example.com/",
            environmentName,
            UserscriptTemplateConstants.DefaultBody,
            0
        );

        Assert.Contains(
            $"// @name         MARS Cookies Sync Loader ({expected} · mars.example.com)",
            script,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void UserscriptEnvironmentLabelIsTruncatedAndSanitized()
    {
        var label = "qa-lab-stage2026-" + new string('x', 15);
        var script = UserscriptTemplate.BuildUserscript(
            "https://mars.example.com/",
            "QA Lab/Stage2026 " + new string('x', 40),
            UserscriptTemplateConstants.DefaultBody,
            0
        );

        Assert.Contains(
            $"// @name         MARS Cookies Sync Loader ({label} · mars.example.com)",
            script,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void UserscriptEnvironmentLabelCannotInjectMetadataLines()
    {
        var script = UserscriptTemplate.BuildUserscript(
            "https://mars.example.com/",
            "QA\n// @match https://evil/*",
            UserscriptTemplateConstants.DefaultBody,
            0
        );

        Assert.Matches(
            new Regex(
                @"// @name         MARS Cookies Sync Loader \(qa[a-z0-9._-]* · mars\.example\.com\)\r?\n"
            ),
            script
        );
        Assert.DoesNotContain("// @match https://evil", script, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("not-a-url")]
    [InlineData("ftp://mars.example.com")]
    [InlineData("file:///etc/passwd")]
    public void BuildUserscriptRejectsInvalidBaseUrl(string baseUrl)
    {
        Assert.Throws<ArgumentException>(() =>
            UserscriptTemplate.BuildUserscript(
                baseUrl,
                "Production",
                UserscriptTemplateConstants.DefaultBody,
                0
            )
        );
    }
}
