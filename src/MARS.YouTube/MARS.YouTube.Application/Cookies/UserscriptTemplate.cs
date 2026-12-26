using System.Globalization;
using System.Text.Json;
using static MARS.Shared.Constants.YouTube.UserscriptTemplateConstants;

namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Встроенный редактируемый скрипт синхронизации cookies и генератор пользовательского скрипта для Tampermonkey.
/// </summary>
public static class UserscriptTemplate
{
    private const string BodyPlaceholder = "__MARS_BODY__";

    private const string UserscriptTemplateText = """
// ==UserScript==
// @name         __NAME__
// @namespace    __NAMESPACE__
// @version      __METADATA_VERSION__
// @description  Синхронизирует cookies MARS с выбранным провайдером
// @match        https://*.youtube.com/*
// @match        https://*.google.com/*
// @match        https://*.googlevideo.com/*
// @match        https://*.yandex.ru/*
// @match        https://*.yandex.com/*
// @match        https://*.yandex.net/*
// @match        https://*.yandex.kz/*
// @match        https://*.yandex.by/*
// @match        https://*.yandex.ua/*
// @grant        GM_cookie
// @grant        GM_xmlhttpRequest
// @grant        GM_getValue
// @grant        GM_setValue
// @grant        GM_notification
// @grant        GM_registerMenuCommand
// @grant        unsafeWindow
// @connect      __HOST__
// @run-at       document-idle
// @updateURL    __BASE_URL__/api/YouTube/cookies/userscript.user.js
// @downloadURL  __BASE_URL__/api/YouTube/cookies/userscript.user.js
// ==/UserScript==
(function () {
  'use strict';
  var baseUrl = __BASE_URL_JSON__;
  var loaderVersion = '__LOADER_VERSION__';
  var providerRoots = {
    "youtube": ["youtube.com", "google.com", "googlevideo.com"],
    "yandex-music": ["yandex.ru", "yandex.com", "yandex.net", "yandex.kz", "yandex.by", "yandex.ua"]
  };
  var hostname = String(location.hostname || '').toLowerCase();
  var provider = null;
  var scriptRevision = __SCRIPT_REVISION__;
  var yandexMusicHosts = ['music.yandex.ru', 'music.yandex.com', 'music.yandex.kz', 'music.yandex.by', 'music.yandex.ua'];

  function matchesRoot(host, root) {
    return host === root || host.slice(-(root.length + 1)) === '.' + root;
  }

  if (matchesRoot(hostname, 'youtube.com')) {
    provider = 'youtube';
  } else if (yandexMusicHosts.indexOf(hostname) !== -1) {
    provider = 'yandex-music';
  }

  if (!provider) {
    return;
  }

  function sanitizeLogText(value, maxLength) {
    return String(value === undefined || value === null ? '' : value)
      .replace(/[\u0000-\u001f\u007f]+/g, ' ')
      .trim()
      .slice(0, maxLength);
  }

  function reportClientLog(level, action, message) {
    try {
      if (typeof GM_xmlhttpRequest !== 'function') {
        return;
      }
      var payload = {
        provider: provider,
        level: sanitizeLogText(level, 16).toLowerCase(),
        action: sanitizeLogText(action, 64).toLowerCase(),
        message: sanitizeLogText(message, 1000),
        loaderVersion: loaderVersion,
        scriptRevision: scriptRevision
      };
      GM_xmlhttpRequest({
        method: 'POST',
        url: baseUrl + '/api/YouTube/cookies/userscript/client-log',
        headers: { 'Content-Type': 'application/json' },
        data: JSON.stringify(payload),
        onerror: function () {},
        ontimeout: function () {}
      });
    } catch (e) {}
  }

  var heartbeatIntervalMs = 300000;
  var lastHeartbeatAt = 0;

  function sendHeartbeat(reason) {
    try {
      if (typeof GM_xmlhttpRequest !== 'function') {
        return;
      }
      lastHeartbeatAt = Date.now();
      var payload = {
        provider: provider,
        level: 'info',
        action: 'heartbeat',
        message: 'Userscript активен (' + reason + ').',
        loaderVersion: loaderVersion,
        scriptRevision: scriptRevision
      };
      GM_xmlhttpRequest({
        method: 'POST',
        url: baseUrl + '/api/YouTube/cookies/userscript/client-log',
        headers: { 'Content-Type': 'application/json' },
        data: JSON.stringify(payload),
        onerror: function () {},
        ontimeout: function () {}
      });
    } catch (e) {}
  }

  sendHeartbeat('startup');
  try {
    setInterval(function () {
      sendHeartbeat('interval');
    }, heartbeatIntervalMs);
  } catch (e) {}
  try {
    window.addEventListener('focus', function () {
      if (Date.now() - lastHeartbeatAt >= heartbeatIntervalMs) {
        sendHeartbeat('focus');
      }
    });
  } catch (e) {}

  function notify(text) {
    try {
      if (typeof GM_notification === 'function') {
        GM_notification({
          title: 'MARS Cookies',
          text: sanitizeLogText(text, 500),
          timeout: 8000
        });
      }
    } catch (e) {}
  }

  var started = false;

  function reportGmCookieUnavailable(reason) {
    if (started) {
      return;
    }
    started = true;
    reportClientLog('error', 'gm-cookie-unavailable', reason);
    notify('MARS: GM_cookie недоступен или запрещён. Скрипт синхронизации cookies не запущен.');
  }

  function __marsRunBody() {
__MARS_BODY__
  }

  function start() {
    if (typeof GM_cookie === 'undefined' || !GM_cookie || typeof GM_cookie.list !== 'function') {
      reportGmCookieUnavailable('GM_cookie API недоступен');
      return;
    }
    var settled = false;
    var timer = setTimeout(function () {
      if (settled) {
        return;
      }
      settled = true;
      reportGmCookieUnavailable('GM_cookie не ответил на проверку');
    }, 10000);
    try {
      GM_cookie.list({ url: location.href }, function (cookies, error) {
        if (settled) {
          return;
        }
        settled = true;
        clearTimeout(timer);
        if (error) {
          reportGmCookieUnavailable('GM_cookie запрещён: ' + String(error));
          return;
        }
        started = true;
        __marsRunBody();
      });
    } catch (e) {
      if (!settled) {
        settled = true;
        clearTimeout(timer);
        reportGmCookieUnavailable('Ошибка GM_cookie: ' + String(e));
      }
    }
  }

  start();
})();
""";

    public static string BuildUserscript(
        string baseUrl,
        string environmentName,
        string content,
        int revision
    )
    {
        ArgumentNullException.ThrowIfNull(content);

        if (
            !Uri.TryCreate(baseUrl.Trim().TrimEnd('/'), UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || string.IsNullOrWhiteSpace(uri.Host)
        )
        {
            throw new ArgumentException("Invalid public base URL.", nameof(baseUrl));
        }

        var normalizedBaseUrl = uri.GetLeftPart(UriPartial.Authority).TrimEnd('/');
        var host = uri.Host;
        // Идентичность userscript в Tampermonkey/Violentmonkey — @name + @namespace:
        // окружение и публичный адрес держат dev- и prod-копии разными скриптами.
        var name =
            $"MARS Cookies Sync Loader ({BuildEnvironmentLabel(environmentName)} · {uri.Authority})";
        var scriptNamespace = $"https://github.com/RXDCODX/MARS/{uri.Authority}";
        var baseUrlJson = JsonSerializer.Serialize(normalizedBaseUrl);
        var revisionText = revision.ToString(CultureInfo.InvariantCulture);
        var metadataVersion = $"{LoaderVersion}.{revisionText}";

        var template = UserscriptTemplateText
            .Replace("__NAME__", name, StringComparison.Ordinal)
            .Replace("__NAMESPACE__", scriptNamespace, StringComparison.Ordinal)
            .Replace("__METADATA_VERSION__", metadataVersion, StringComparison.Ordinal)
            .Replace("__HOST__", host, StringComparison.Ordinal)
            .Replace("__BASE_URL_JSON__", baseUrlJson, StringComparison.Ordinal)
            .Replace("__BASE_URL__", normalizedBaseUrl, StringComparison.Ordinal)
            .Replace("__LOADER_VERSION__", LoaderVersion, StringComparison.Ordinal)
            .Replace("__SCRIPT_REVISION__", revisionText, StringComparison.Ordinal);

        // Тело вставляем после подстановок, чтобы его маркеры и текст не искажались.
        var bodyIndex = template.IndexOf(BodyPlaceholder, StringComparison.Ordinal);

        return template[..bodyIndex] + content + template[(bodyIndex + BodyPlaceholder.Length)..];
    }

    private static string BuildEnvironmentLabel(string? environmentName)
    {
        var normalized = (environmentName ?? string.Empty).Trim();

        if (string.Equals(normalized, "Development", StringComparison.OrdinalIgnoreCase))
        {
            return "dev";
        }

        if (string.Equals(normalized, "Production", StringComparison.OrdinalIgnoreCase))
        {
            return "prod";
        }

        var label = new string(
            normalized
                .ToLowerInvariant()
                .Select(character =>
                    char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.'
                        ? character
                        : '-'
                )
                .ToArray()
        ).Trim('-');

        if (label.Length == 0)
        {
            return "unknown";
        }

        return label.Length <= 32 ? label : label[..32];
    }
}
