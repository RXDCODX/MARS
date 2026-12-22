#!/usr/bin/env python3
"""Выдаёт роли Viewer право View на папку дашбордов Grafana.

Зачем: в этой сборке Grafana (10.2.0) базовые права роли Viewer на дашборды
не применяются — пользователь с ролью Viewer получает 403 на
`dashboards:read`, `/api/search` для него пуст. Явный ACL папки это лечит,
но держать его в голове и применять руками нельзя: том `grafana_data`
пересоздаётся, и доступ снова пропадает.

Сервис `grafana-acl` в docker-compose запускает этот скрипт один раз после
старта Grafana. Скрипт идемпотентен: повторный запуск просто перезаписывает
тот же ACL.

Переменные окружения:
  GRAFANA_URL        — внутренний адрес, по умолчанию http://grafana:3000
  GRAFANA_ADMIN_USER — логин администратора, по умолчанию admin
  GRAFANA_ADMIN_PASSWORD — пароль администратора (обязателен)
  GRAFANA_FOLDER     — имя папки с дашбордами, по умолчанию MARS
  GRAFANA_ROLE       — роль, которой выдаётся доступ, по умолчанию Viewer
"""

from __future__ import annotations

import http.cookiejar
import json
import os
import sys
import time
import urllib.error
import urllib.request

URL = os.environ.get("GRAFANA_URL", "http://grafana:3000/grafana").rstrip("/")
USER = os.environ.get("GRAFANA_ADMIN_USER", "admin")
PASSWORD = os.environ.get("GRAFANA_ADMIN_PASSWORD", "")
FOLDER = os.environ.get("GRAFANA_FOLDER", "MARS")
ROLE = os.environ.get("GRAFANA_ROLE", "Viewer")
PUBLIC_URL = os.environ.get("GRAFANA_PUBLIC_URL", "http://localhost:6001/grafana/").rstrip("/") + "/"
# Маркер успешного применения ACL: его проверяет healthcheck контейнера.
MARKER = os.environ.get("GRAFANA_ACL_MARKER", "/tmp/acl-applied")

VIEW_PERMISSION = 1


class _NoRedirect(urllib.request.HTTPRedirectHandler):
    """Не ходим по редиректам: Grafana уводит на root_url.

    `POST /login` без `X-Requested-With` отвечает 302 на абсолютный root_url
    (`http://localhost:6001/grafana/` — адрес хоста, которого внутри сети нет),
    и urllib падал с ECONNREFUSED. Нам важен только результат логина и кука.
    """

    def redirect_request(self, req, fp, code, msg, headers, newurl):  # noqa: D102
        return None


def build_opener() -> urllib.request.OpenerDirector:
    jar = http.cookiejar.CookieJar()
    # Docker Desktop прокидывает в контейнер HTTP_PROXY/HTTPS_PROXY, и urllib
    # по умолчанию гонит через них даже внутренние адреса: запрос к
    # http://grafana:3000 уходил в egress-прокси и падал с ECONNREFUSED.
    # Обращаемся к Grafana напрямую, мимо прокси.
    no_proxy = urllib.request.ProxyHandler({})
    return urllib.request.build_opener(
        no_proxy, _NoRedirect(), urllib.request.HTTPCookieProcessor(jar)
    )


def request(opener, method: str, path: str, payload=None, headers=None):
    data = None if payload is None else json.dumps(payload).encode()
    merged_headers = {
        "Content-Type": "application/json",
        "Accept": "application/json",
        # Grafana отвечает JSON вместо редиректа, если запрос «аяксовый».
        "X-Requested-With": "XMLHttpRequest",
    }
    if headers:
        merged_headers.update(headers)
    req = urllib.request.Request(
        f"{URL}{path}",
        data=data,
        method=method,
        headers=merged_headers,
    )
    try:
        with opener.open(req, timeout=15) as response:
            body = response.read().decode() or "{}"
            return response.status, json.loads(body)
    except urllib.error.HTTPError as error:
        # Редиректы мы не преследуем (см. _NoRedirect): 3xx для нас успех,
        # тело может быть пустым.
        if 300 <= error.code < 400:
            return error.code, {}
        raise


def wait_for_grafana(opener) -> None:
    last = None
    for _ in range(60):
        try:
            status, _ = request(opener, "GET", "/api/health")
            if status == 200:
                return
        except Exception as error:  # noqa: BLE001 - ждём любой сбой старта
            last = error
        time.sleep(2)
    raise SystemExit(f"Grafana не ответила за 120 с: {last}")


def login(opener) -> None:
    status, _ = request(opener, "POST", "/login", {"user": USER, "password": PASSWORD})
    if status not in (200, 302):
        raise SystemExit(f"Логин {USER} не удался: HTTP {status}")


def find_folder(opener) -> str:
    last = None
    for _ in range(60):
        status, folders = request(opener, "GET", "/api/folders")
        if status == 200:
            for folder in folders:
                if folder.get("title") == FOLDER:
                    return folder["uid"]
        last = f"HTTP {status}"
        time.sleep(2)
    raise SystemExit(f"Папка {FOLDER!r} не найдена: {last}")


def apply_acl(opener, uid: str) -> None:
    status, _ = request(
        opener,
        "POST",
        f"/api/folders/{uid}/permissions",
        {"items": [{"role": ROLE, "permission": VIEW_PERMISSION}]},
    )
    if status != 200:
        raise SystemExit(f"Не удалось выдать {ROLE} доступ к папке {FOLDER!r}: HTTP {status}")


def configure_alertmanager(opener) -> None:
    status, _ = request(
        opener,
        "POST",
        "/api/v1/ngalert/admin_config",
        {"alertmanagersChoice": "external"},
    )
    if status not in (200, 202, 204):
        raise SystemExit(f"Не удалось переключить Alertmanager на external: HTTP {status}")


def existing_alert_rules(opener) -> list:
    status, data = request(opener, "GET", "/api/v1/provisioning/alert-rules")
    if status != 200:
        return []
    if isinstance(data, list):
        return data
    if isinstance(data, dict):
        return data.get("alertRules", data.get("items", [])) or []
    return []


def alert_rule_payload(folder_uid: str, title: str, expr: str, summary: str) -> dict:
    return {
        "uid": title.lower().replace(" ", "-"),
        "title": title,
        "folderUID": folder_uid,
        "ruleGroup": "MARS logs",
        "noDataState": "OK",
        "execErrState": "OK",
        "for": "0s",
        "condition": "B",
        "annotations": {
            "summary": summary,
            "description": (
                f"За последнюю минуту записей уровня Error/Fatal: {{{{ $value }}}}. "
                f"Grafana Explore: {PUBLIC_URL}explore"
            ),
        },
        "labels": {"severity": "critical", "alert_type": "log"},
        "data": [
            {
                "refId": "A",
                "queryType": "range",
                "relativeTimeRange": {"from": 120, "to": 0},
                "datasourceUid": "loki",
                "model": {
                    "expr": expr,
                    "refId": "A",
                    "queryType": "range",
                },
            },
            {
                "refId": "B",
                "queryType": "__expr__",
                "relativeTimeRange": {"from": 0, "to": 0},
                "datasourceUid": "__expr__",
                "model": {
                    "type": "classic_conditions",
                    "expression": "A",
                    "conditions": [
                        {
                            "type": "query",
                            "evaluator": {"type": "gt", "params": [0]},
                            "operator": {"type": "and"},
                            "query": {"params": ["A"]},
                            "reducer": {"type": "last"},
                        }
                    ],
                    "refId": "B",
                },
            },
        ],
    }


def seed_alert_rules(opener, folder_uid: str) -> None:
    rules = existing_alert_rules(opener)
    existing_titles = {rule.get("title") for rule in rules}

    definitions = [
        (
            "MarsLogError",
            'sum by (container, level, category) (count_over_time({container!="telegram", level=~"Error|Fatal"}[1m]))',
            "Ошибки в журнале {{ $labels.container }} ({{ $labels.category }}): {{ $value }} за 1m",
        ),
        (
            "MarsTelegramFatalLog",
            'sum by (container, level, category) (count_over_time({container="telegram", level="Fatal"}[1m]))',
            "Fatal в журнале telegram: {{ $value }} за 1m",
        ),
    ]

    for title, expr, summary in definitions:
        if title in existing_titles:
            continue
        payload = alert_rule_payload(folder_uid, title, expr, summary)
        status, _ = request(
            opener,
            "POST",
            "/api/v1/provisioning/alert-rules",
            payload,
            headers={"X-Disable-Provenance": "true"},
        )
        if status not in (200, 201, 202):
            raise SystemExit(f"Не удалось создать правило {title}: HTTP {status}")


def main() -> None:
    if not PASSWORD:
        raise SystemExit("GRAFANA_ADMIN_PASSWORD не задан")

    opener = build_opener()
    wait_for_grafana(opener)
    login(opener)
    uid = find_folder(opener)
    apply_acl(opener, uid)
    configure_alertmanager(opener)
    seed_alert_rules(opener, uid)

    status, permissions = request(opener, "GET", f"/api/folders/{uid}/permissions")
    granted = [
        item for item in permissions if item.get("role") == ROLE and item.get("permission") == VIEW_PERMISSION
    ]
    if not granted:
        raise SystemExit("ACL записан, но не подтверждён при чтении")

    with open(MARKER, "w", encoding="utf-8") as marker:
        marker.write(f"{FOLDER}:{ROLE}\n")

    print(f"ok: {ROLE} -> View на папку {FOLDER!r} ({uid})", flush=True)


if __name__ == "__main__":
    main()
