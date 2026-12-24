using MARS.Shared.Constants.YouTube;

namespace MARS.Shared.Constants.YouTube;

public static class UserscriptTemplateConstants
{
    public const string LoaderVersion = "1.1.4";

    public const string DefaultBody = """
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
        var headers = {
          'Content-Type': 'text/plain;charset=utf-8',
          'X-MARS-Loader-Version': String(loaderVersion || '')
        };
        if (scriptRevision !== null && scriptRevision !== undefined) {
          headers['X-MARS-Script-Revision'] = String(scriptRevision);
        }
        GM_xmlhttpRequest({
          method: 'POST',
          url: baseUrl + '/api/YouTube/cookies/' + encodeURIComponent(provider) + '/sync',
          headers: headers,
          data: jar,
          timeout: 120000,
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

  function collectCapabilities() {
    var capabilities = [];
    try {
      if (typeof GM_cookie !== 'undefined' && GM_cookie && typeof GM_cookie.list === 'function') {
        capabilities.push('gm-cookie');
      }
    } catch (e) {}
    try {
      if (typeof GM_xmlhttpRequest === 'function') {
        capabilities.push('gm-xmlhttp-request');
      }
    } catch (e) {}
    try {
      if (typeof GM_getValue === 'function') {
        capabilities.push('gm-get-value');
      }
    } catch (e) {}
    try {
      if (typeof GM_setValue === 'function') {
        capabilities.push('gm-set-value');
      }
    } catch (e) {}
    try {
      if (typeof GM_notification === 'function') {
        capabilities.push('gm-notification');
      }
    } catch (e) {}
    try {
      if (typeof GM_registerMenuCommand === 'function') {
        capabilities.push('gm-register-menu-command');
      }
    } catch (e) {}
    try {
      if (typeof unsafeWindow !== 'undefined') {
        capabilities.push('unsafe-window');
      }
    } catch (e) {}
    return capabilities;
  }

  var heartbeatInFlight = false;
  var lastHeartbeatAt = 0;
  var heartbeatThrottleMs = 5000;
  var heartbeatIntervalMs = 15000;

  function postHeartbeat() {
    if (heartbeatInFlight) return;
    try {
      if (typeof GM_xmlhttpRequest !== 'function') return;
      heartbeatInFlight = true;
      var payload = {
        provider: provider,
        loaderVersion: loaderVersion,
        scriptRevision: scriptRevision,
        capabilities: collectCapabilities()
      };
      GM_xmlhttpRequest({
        method: 'POST',
        url: baseUrl + '/api/YouTube/cookies/userscript/heartbeat',
        headers: { 'Content-Type': 'application/json' },
        data: JSON.stringify(payload),
        timeout: 15000,
        onload: function (response) {
          heartbeatInFlight = false;
          try {
            if (response.status < 200 || response.status >= 300) return;
            var parsed = JSON.parse(response.responseText || '{}');
            if (parsed && parsed.success && parsed.result && parsed.result.syncRequested === true) {
              checkAndSync(true);
            }
          } catch (e) {}
        },
        onerror: function () {
          heartbeatInFlight = false;
        },
        ontimeout: function () {
          heartbeatInFlight = false;
        },
        onabort: function () {
          heartbeatInFlight = false;
        }
      });
    } catch (e) {
      heartbeatInFlight = false;
    }
  }

  function triggerHeartbeat() {
    var now = Date.now();
    if (now - lastHeartbeatAt < heartbeatThrottleMs) return;
    lastHeartbeatAt = now;
    postHeartbeat();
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
      triggerHeartbeat();
    });
  } catch (e) {}
  try {
    document.addEventListener('visibilitychange', function () {
      if (document.visibilityState === 'visible') {
        triggerHeartbeat();
      }
    });
  } catch (e) {}
  try {
    setInterval(function () {
      checkAndSync(false);
    }, 60000);
  } catch (e) {}
  try {
    setInterval(function () {
      triggerHeartbeat();
    }, heartbeatIntervalMs);
  } catch (e) {}
  checkAndSync(false);
  triggerHeartbeat();
})();
""";
}
