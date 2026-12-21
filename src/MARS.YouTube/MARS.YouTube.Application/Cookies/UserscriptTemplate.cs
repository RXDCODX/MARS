using System.Text.Json;

namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Встроенный редактируемый скрипт синхронизации cookies и загрузчик для Tampermonkey.
/// </summary>
public static class UserscriptTemplate
{
    private const string LoaderVersion = "1.1.2";

    private const string DefaultBody = """
(function () {
  'use strict';
  var roots = providerRoots && providerRoots[provider] ? providerRoots[provider] : [];
  var lastHashKey = 'mars_cookies_last_hash_' + provider;
  var inFlight = false;

  function sanitizeText(value, maxLength) {
    return String(value === undefined || value === null ? '' : value)
      .replace(/[\u0000-\u001f\u007f]+/g, ' ')
      .trim()
      .slice(0, maxLength);
  }

  function report(level, action, message) {
    try {
      if (typeof reportClientLog === 'function') {
        reportClientLog(level, action, sanitizeText(message, 1000));
      }
    } catch (e) {}
  }

  function notifyUser(text) {
    try {
      if (typeof GM_notification === 'function') {
        GM_notification({
          title: 'MARS Cookies',
          text: sanitizeText(text, 500),
          timeout: 6000
        });
      }
    } catch (e) {}
  }

  function listCookies(details) {
    return new Promise(function (resolve, reject) {
      try {
        if (typeof GM_cookie === 'undefined' || !GM_cookie || typeof GM_cookie.list !== 'function') {
          reject(new Error('GM_cookie unavailable'));
          return;
        }
        GM_cookie.list(details, function (cookies, error) {
          if (error) {
            reject(new Error(String(error)));
          } else {
            resolve(Array.isArray(cookies) ? cookies : []);
          }
        });
      } catch (e) {
        reject(e);
      }
    });
  }

  function readAllowedCookies() {
    if (!roots.length) {
      return Promise.resolve({ cookies: [], errors: [] });
    }
    var cookies = [];
    var errors = [];
    var chain = Promise.resolve();
    roots.forEach(function (root) {
      chain = chain.then(function () {
        return listCookies({ domain: root }).then(function (items) {
          items.forEach(function (item) {
            cookies.push(item);
          });
        }).catch(function (error) {
          errors.push(String(error));
        });
      });
    });
    return chain.then(function () {
      return { cookies: cookies, errors: errors };
    });
  }

  function isAllowedDomain(domain) {
    var host = String(domain || '').toLowerCase().replace(/^\.+/, '');
    return roots.some(function (root) {
      return host === root || host.slice(-(root.length + 1)) === '.' + root;
    });
  }

  function isValidName(value) {
    return typeof value === 'string' && value.length > 0 && !/[\s\u0000-\u001f\u007f]/.test(value);
  }

  function buildNetscape(cookies) {
    var byKey = Object.create(null);
    var order = [];
    cookies.forEach(function (cookie) {
      if (!cookie) return;
      var name = cookie.name === undefined || cookie.name === null ? '' : String(cookie.name);
      var value = cookie.value === undefined || cookie.value === null ? '' : String(cookie.value);
      if (!isValidName(name) || /[\u0000-\u001f\u007f]/.test(value)) return;
      var rawDomain = cookie.domain ? String(cookie.domain).toLowerCase() : '';
      if (!rawDomain || !isAllowedDomain(rawDomain)) return;
      var hostOnly = cookie.hostOnly === true;
      var domain = rawDomain.replace(/^\.+/, '');
      if (!hostOnly) domain = '.' + domain;
      var path = cookie.path ? String(cookie.path) : '/';
      if (path.length === 0 || path.charAt(0) !== '/' || /[\u0000-\u001f\u007f]/.test(path)) return;
      var secure = cookie.secure === true;
      var httpOnly = cookie.httpOnly === true;
      var expiration = 0;
      if (!cookie.session && typeof cookie.expirationDate === 'number' && isFinite(cookie.expirationDate)) {
        expiration = Math.max(0, Math.floor(cookie.expirationDate));
      }
      var dedupeKey = (domain.charAt(0) === '.' ? domain.slice(1) : domain) + '\n' + path + '\n' + name;
      if (!byKey[dedupeKey]) order.push(dedupeKey);
      byKey[dedupeKey] = {
        name: name,
        value: value,
        domain: domain,
        hostOnly: hostOnly,
        path: path,
        secure: secure,
        httpOnly: httpOnly,
        expiration: expiration
      };
    });
    if (!order.length) return '';
    var lines = ['# Netscape HTTP Cookie File'];
    order.forEach(function (key) {
      var item = byKey[key];
      lines.push(
        (item.httpOnly ? '#HttpOnly_' : '')
          + item.domain + '\t'
          + (item.hostOnly ? 'FALSE' : 'TRUE') + '\t'
          + item.path + '\t'
          + (item.secure ? 'TRUE' : 'FALSE') + '\t'
          + item.expiration + '\t'
          + item.name + '\t'
          + item.value
      );
    });
    return lines.join('\n') + '\n';
  }

  function hashText(text) {
    var hash = 2166136261;
    for (var i = 0; i < text.length; i++) {
      hash ^= text.charCodeAt(i);
      hash = Math.imul(hash, 16777619);
    }
    return (hash >>> 0).toString(16);
  }

  function getStoredHash() {
    try {
      return GM_getValue(lastHashKey, '') || '';
    } catch (e) {
      return '';
    }
  }

  function setStoredHash(hash) {
    try {
      GM_setValue(lastHashKey, hash);
    } catch (e) {}
  }

  function postSync(jar) {
    return new Promise(function (resolve) {
      try {
        GM_xmlhttpRequest({
          method: 'POST',
          url: baseUrl + '/api/YouTube/cookies/' + encodeURIComponent(provider) + '/sync',
          headers: { 'Content-Type': 'text/plain;charset=utf-8' },
          data: jar,
          timeout: 30000,
          onload: function (response) {
            resolve({ status: response.status, body: response.responseText });
          },
          onerror: function () {
            resolve({ status: 0, body: '' });
          },
          ontimeout: function () {
            resolve({ status: 0, body: '' });
          }
        });
      } catch (e) {
        resolve({ status: 0, body: '' });
      }
    });
  }

  function parseResponse(response) {
    var parsed = null;
    try {
      parsed = JSON.parse(response.body || '{}');
    } catch (e) {}
    var result = parsed && parsed.result ? parsed.result : null;
    return {
      httpStatus: response.status,
      success: !!(parsed && parsed.success),
      outcome: result && typeof result.outcome === 'string' ? result.outcome : '',
      message: sanitizeText((result && result.message) || (parsed && parsed.errorMessage) || '', 500)
    };
  }

  function checkAndSync(force) {
    if (inFlight) return Promise.resolve();
    inFlight = true;
    var snapshotHash = '';
    return readAllowedCookies().then(function (readResult) {
      if (!readResult.cookies.length) {
        if (readResult.errors.length) {
          report('warning', 'cookie-list-failed', 'Не удалось прочитать cookies: ' + readResult.errors.join('; '));
        } else {
          report('info', 'no-cookies', 'Подходящих cookies для ' + provider + ' не найдено.');
        }
        return;
      }
      var jar = buildNetscape(readResult.cookies);
      if (!jar) {
        report('warning', 'invalid-cookies', 'Не удалось сериализовать cookies для ' + provider + '.');
        return;
      }
      snapshotHash = hashText(jar);
      if (!force && snapshotHash === getStoredHash()) {
        return;
      }
      return postSync(jar).then(function (response) {
        var parsed = parseResponse(response);
        if (parsed.httpStatus === 429) {
          report('warning', 'sync-rate-limited', 'Синхронизация cookies временно ограничена по частоте.');
          if (force) notifyUser('Синхронизация cookies ограничена по частоте. Попробуйте позже.');
          return;
        }
        if (parsed.httpStatus >= 200 && parsed.httpStatus < 300 && parsed.success) {
          setStoredHash(snapshotHash);
          report('info', 'sync-succeeded', 'Cookies синхронизированы.');
          if (force) notifyUser('Cookies MARS синхронизированы и проверены.');
          return;
        }
        if (parsed.httpStatus >= 200 && parsed.httpStatus < 300) {
          var outcome = String(parsed.outcome || 'failed').toLowerCase().replace(/[^a-z0-9-]+/g, '-').slice(0, 48);
          if (outcome === 'rejected' || outcome === 'verification-unavailable') {
            setStoredHash(snapshotHash);
          }
          var level = outcome === 'storage-unavailable' ? 'error' : 'warning';
          report(level, 'sync-' + outcome, parsed.message || ('Синхронизация завершилась: ' + outcome));
          if (force) notifyUser('MARS cookies: ' + (parsed.message || outcome));
          return;
        }
        report(response.status === 0 ? 'error' : 'warning', 'sync-failed', 'Сетевая ошибка или HTTP ' + response.status + ' при синхронизации cookies.');
        if (force) notifyUser('Не удалось синхронизировать cookies MARS (HTTP ' + response.status + ').');
      });
    }).catch(function (error) {
      report('error', 'sync-error', sanitizeText(error && error.message ? error.message : error, 500));
      if (force) notifyUser('Ошибка синхронизации cookies MARS.');
    }).then(function () {
      inFlight = false;
    }, function () {
      inFlight = false;
    });
  }

  try {
    if (typeof GM_registerMenuCommand === 'function') {
      GM_registerMenuCommand('Синхронизировать cookies MARS', function () {
        checkAndSync(true);
      });
    }
  } catch (e) {}
  try {
    window.addEventListener('focus', function () {
      checkAndSync(false);
    });
  } catch (e) {}
  try {
    setInterval(function () {
      checkAndSync(false);
    }, 60000);
  } catch (e) {}
  checkAndSync(false);
})();
""";

    private const string LoaderTemplate = """
// ==UserScript==
// @name         MARS Cookies Sync Loader
// @namespace    https://github.com/RXDCODX/MARS
// @version      __VERSION__
// @description  Загружает редактируемый скрипт синхронизации cookies MARS
// @match        https://*.youtube.com/*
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
        message: sanitizeLogText(message, 1000)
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
    var scriptRevision = Number(runtime.revision);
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

    public static string BuildLoader(string baseUrl)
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
        var baseUrlJson = JsonSerializer.Serialize(normalizedBaseUrl);

        return LoaderTemplate
            .Replace("__VERSION__", LoaderVersion, StringComparison.Ordinal)
            .Replace("__HOST__", host, StringComparison.Ordinal)
            .Replace("__BASE_URL_JSON__", baseUrlJson, StringComparison.Ordinal)
            .Replace("__BASE_URL__", normalizedBaseUrl, StringComparison.Ordinal);
    }
}
