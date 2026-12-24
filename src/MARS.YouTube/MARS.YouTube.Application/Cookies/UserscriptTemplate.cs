using System.Text.Json;
using static MARS.Shared.Constants.YouTube.UserscriptTemplateConstants;

namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Встроенный редактируемый скрипт синхронизации cookies и загрузчик для Tampermonkey.
/// </summary>
public static class UserscriptTemplate
{
    private const string LoaderTemplate = """
// ==UserScript==
// @name         __NAME__
// @namespace    __NAMESPACE__
// @version      __VERSION__
// @description  Загружает редактируемый скрипт синхронизации cookies MARS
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
  var loaderVersion = '__VERSION__';
  var providerRoots = {
    "youtube": ["youtube.com", "google.com", "googlevideo.com"],
    "yandex-music": ["yandex.ru", "yandex.com", "yandex.net", "yandex.kz", "yandex.by", "yandex.ua"]
  };
  var hostname = String(location.hostname || '').toLowerCase();
  var provider = null;
  var scriptRevision = null;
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

  function loadRuntime() {
    try {
      GM_xmlhttpRequest({
        method: 'GET',
        url: baseUrl + '/api/YouTube/cookies/userscript-runtime',
        headers: { 'Accept': 'application/json' },
        timeout: 30000,
        onload: function (response) {
          try {
            if (response.status < 200 || response.status >= 300) {
              fallbackRuntime('HTTP ' + response.status);
              return;
            }
            var envelope = JSON.parse(response.responseText || '{}');
            if (
              !envelope ||
              !envelope.success ||
              !envelope.result ||
              typeof envelope.result.content !== 'string' ||
              typeof envelope.result.revision !== 'number'
            ) {
              fallbackRuntime('некорректный ответ');
              return;
            }
            writeCache(envelope.result);
            executeBody(envelope.result);
          } catch (e) {
            fallbackRuntime('ошибка разбора ответа');
          }
        },
        onerror: function () {
          fallbackRuntime('сетевая ошибка');
        },
        ontimeout: function () {
          fallbackRuntime('таймаут');
        }
      });
    } catch (e) {
      fallbackRuntime('ошибка запроса');
    }
  }

  function readCache() {
    try {
      var raw = GM_getValue('mars_cookies_runtime_cache_v1', null);
      if (!raw) {
        return null;
      }
      var parsed = typeof raw === 'string' ? JSON.parse(raw) : raw;
      if (parsed && typeof parsed.content === 'string' && typeof parsed.revision === 'number') {
        return { revision: parsed.revision, content: parsed.content };
      }
    } catch (e) {}
    return null;
  }

  function writeCache(runtime) {
    try {
      GM_setValue('mars_cookies_runtime_cache_v1', JSON.stringify({
        revision: runtime.revision,
        content: runtime.content
      }));
    } catch (e) {}
  }

  function fallbackRuntime(reason) {
    var cached = readCache();
    if (cached) {
      reportClientLog('warning', 'runtime-cache-fallback', 'Не удалось загрузить актуальный скрипт: ' + reason + '. Использована сохранённая копия.');
      executeBody(cached);
      return;
    }
    reportClientLog('error', 'runtime-unavailable', 'Не удалось загрузить скрипт и нет кэша: ' + reason);
    notify('MARS: не удалось загрузить скрипт синхронизации cookies и нет сохранённой копии.');
  }

  var trustedScriptPolicy = null;
  var trustedTypesDiagnostics = 'tt=not-checked';

  function errorBrief(error) {
    var text = String(error && error.message ? error.message : error);
    return sanitizeLogText(text, 160);
  }

  function toTrustedScript(source) {
    var text = String(source);
    var api = null;
    try {
      if (typeof unsafeWindow !== 'undefined' && unsafeWindow && unsafeWindow.trustedTypes && typeof unsafeWindow.trustedTypes.createPolicy === 'function') {
        api = unsafeWindow.trustedTypes;
        trustedTypesDiagnostics = 'source=unsafeWindow';
      }
    } catch (e) {
      trustedTypesDiagnostics = 'unsafeWindow-failed:' + errorBrief(e);
    }
    if (!api) {
      try {
        if (typeof trustedTypes !== 'undefined' && trustedTypes && typeof trustedTypes.createPolicy === 'function') {
          api = trustedTypes;
          trustedTypesDiagnostics += ',source=global';
        }
      } catch (e) {
        trustedTypesDiagnostics += ',global-failed:' + errorBrief(e);
      }
    }
    if (!api) {
      trustedTypesDiagnostics += ',api=absent,uw=' + (typeof unsafeWindow);
      return text;
    }
    try {
      if (!trustedScriptPolicy) {
        trustedScriptPolicy = api.createPolicy('mars-cookies-userscript-' + Date.now(), {
          createScript: function (value) {
            return String(value);
          }
        });
        trustedTypesDiagnostics += ',policy=created';
      }
      var trusted = trustedScriptPolicy.createScript(text);
      trustedTypesDiagnostics += ',script=' + (typeof trusted === 'string' ? 'string' : typeof trusted);
      return trusted;
    } catch (e) {
      trustedTypesDiagnostics += ',policy-failed:' + errorBrief(e);
      return text;
    }
  }

  function executeBody(runtime) {
    scriptRevision = Number(runtime.revision);
    var source = String(runtime.content);
    var stage = 'newFunction';
    try {
      var parameterNames = [
        'GM_cookie',
        'GM_xmlhttpRequest',
        'GM_getValue',
        'GM_setValue',
        'GM_notification',
        'GM_registerMenuCommand',
        'baseUrl',
        'loaderVersion',
        'scriptRevision',
        'provider',
        'hostname',
        'providerRoots',
        'reportClientLog'
      ];
      var factory;
      try {
        factory = new Function(
          ...parameterNames,
          toTrustedScript(source)
        );
      } catch (createError) {
        // CSP YouTube требует TrustedScript для eval/Function; новый Function
        // может быть недоступен в песочнице, тогда собираем его через eval.
        stage = 'eval';
        var wrapper = '(function(' + parameterNames.join(',') + '){\n' + source + '\n})';
        try {
          factory = eval(toTrustedScript(wrapper));
        } catch (evalError) {
          stage = 'pageEval';
          var pageWindow = typeof unsafeWindow !== 'undefined' ? unsafeWindow : null;
          var pageEval = pageWindow && pageWindow.eval;
          if (typeof pageEval !== 'function') {
            throw new Error('newFunction=' + errorBrief(createError) + '; eval=' + errorBrief(evalError) + '; pageEval=unavailable');
          }
          factory = pageEval(toTrustedScript(wrapper));
        }
      }
      stage = 'factoryCall';
      factory(
        GM_cookie,
        GM_xmlhttpRequest,
        GM_getValue,
        GM_setValue,
        GM_notification,
        GM_registerMenuCommand,
        baseUrl,
        loaderVersion,
        scriptRevision,
        provider,
        hostname,
        providerRoots,
        reportClientLog
      );
    } catch (error) {
      var detail = sanitizeLogText(errorBrief(error) + ' [' + stage + '; ' + trustedTypesDiagnostics + ']', 1000);
      reportClientLog('error', 'runtime-exec-failed', detail);
      notify('MARS: ошибка выполнения скрипта синхронизации cookies: ' + detail);
    }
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
        loadRuntime();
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

    public static string BuildLoader(string baseUrl, string environmentName)
    {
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

        return LoaderTemplate
            .Replace("__NAME__", name, StringComparison.Ordinal)
            .Replace("__NAMESPACE__", scriptNamespace, StringComparison.Ordinal)
            .Replace("__VERSION__", LoaderVersion, StringComparison.Ordinal)
            .Replace("__HOST__", host, StringComparison.Ordinal)
            .Replace("__BASE_URL_JSON__", baseUrlJson, StringComparison.Ordinal)
            .Replace("__BASE_URL__", normalizedBaseUrl, StringComparison.Ordinal);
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
