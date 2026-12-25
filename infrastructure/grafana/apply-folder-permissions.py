#!/usr/bin/env python3
"""Выдаёт роли Viewer право View на папку дашбордов Grafana.

Зачем: в этой сборке Grafana (10.2.0) базовые права роли Viewer на дашборды
не применяются — пользователь с ролью Viewer получает 403 на
`dashboards:read`, `/api/search` для него пуст. Явный ACL папки это лечит,
но держать его в голове и применять руками нельзя: том `grafana_data`
пересоздаётся, и доступ снова пропадает.

Сервис `grafana-acl` в docker-compose запускает этот скрипт один раз после
старта Grafana. Скрипт идемпотентен: повторный запуск перезаписывает тот же
ACL, переключает Alertmanager на внешний и обновляет правила логирования.

Переменные окружения:
  GRAFANA_URL        — внутренний адрес, по умолчанию http://grafana:3000
  GRAFANA_ADMIN_USER — логин администратора, по умолчанию admin
  GRAFANA_ADMIN_PASSWORD — пароль администратора (обязателен)
  GRAFANA_FOLDER     — имя папки с дашбордами, по умолчанию MARS
  GRAFANA_ROLE       — роль, которой выдаётся доступ, по умолчанию Viewer
  GRAFANA_PUBLIC_URL — внешний адрес Grafana для ссылок Explore
  MARS_LOG_ALERT_PERIOD — окно правил журнала и диапазон Explore (по умолчанию 12h)
"""

from __future__ import annotations

import http.cookiejar
import json
import os
import re
import sys
import time
import urllib.error
import urllib.parse
import urllib.request

URL = os.environ.get("GRAFANA_URL", "http://grafana:3000/grafana").rstrip("/")
USER = os.environ.get("GRAFANA_ADMIN_USER", "admin")
PASSWORD = os.environ.get("GRAFANA_ADMIN_PASSWORD", "")
FOLDER = os.environ.get("GRAFANA_FOLDER", "MARS")
ROLE = os.environ.get("GRAFANA_ROLE", "Viewer")
PUBLIC_URL = (
    os.environ.get("GRAFANA_PUBLIC_URL", "http://localhost:6001/grafana/").rstrip("/")
    + "/"
)
# Маркер успешного применения ACL: его проверяет healthcheck контейнера.
MARKER = os.environ.get("GRAFANA_ACL_MARKER", "/tmp/acl-applied")


def parse_log_alert_period(raw: str) -> tuple[str, int]:
    """Период в формате Prometheus: 12h, 30m, 1d; возвращает строку и секунды."""
    value = (raw or "").strip().lower()

    if not re.fullmatch(r"(?:[0-9]+[smhd])+", value):
        raise SystemExit(
            f"Некорректный MARS_LOG_ALERT_PERIOD={raw!r}: ожидается формат вроде 12h, 30m или 1d."
        )

    seconds = 0
    for amount, unit in re.findall(r"([0-9]+)([smhd])", value):
        multiplier = {"s": 1, "m": 60, "h": 3600, "d": 86400}[unit]
        seconds += int(amount) * multiplier

    if seconds <= 0:
        raise SystemExit(
            f"Некорректный MARS_LOG_ALERT_PERIOD={raw!r}: период должен быть больше нуля."
        )

    return value, seconds


LOG_ALERT_PERIOD, LOG_ALERT_PERIOD_SECONDS = parse_log_alert_period(
    os.environ.get("MARS_LOG_ALERT_PERIOD", "12h")
)

VIEW_PERMISSION = 1

ALERT_GROUP = "MARS logs"
EXPLORE_RANGE = {"from": f"now-{LOG_ALERT_PERIOD}", "to": "now"}
CONTAINER_PLACEHOLDER = "__MARS_CONTAINER__"
LEVEL_PLACEHOLDER = "__MARS_LEVEL__"
CATEGORY_PLACEHOLDER = "__MARS_CATEGORY__"


class GrafanaError(RuntimeError):
    """Ошибка запроса к Grafana с сохранённым телом ответа."""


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
            try:
                parsed = json.loads(body)
            except json.JSONDecodeError:
                parsed = body
            return response.status, parsed
    except urllib.error.HTTPError as error:
        body = error.read().decode(errors="replace")
        # Редиректы мы не преследуем (см. _NoRedirect): 3xx для нас успех,
        # тело может быть пустым.
        if 300 <= error.code < 400:
            return error.code, {}
        detail = f": {body}" if body else ""
        raise GrafanaError(
            f"{method} {path}: HTTP {error.code}{detail}"
        ) from None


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
        {
            "alertmanagersChoice": "external",
            "external_alertmanager_uid": "alertmanager",
        },
    )
    if status not in (200, 201, 202, 204):
        raise SystemExit(f"Не удалось переключить Alertmanager на external: HTTP {status}")

    status, config = request(opener, "GET", "/api/v1/ngalert/admin_config")
    if status != 200:
        raise SystemExit(f"GET /api/v1/ngalert/admin_config: HTTP {status}: {config}")
    choice = config.get("alertmanagersChoice") if isinstance(config, dict) else None
    external_uid = config.get("external_alertmanager_uid") if isinstance(config, dict) else None
    if choice != "external":
        raise SystemExit(
            f"Alertmanager не переключён на external: alertmanagersChoice={choice!r}"
        )
    if external_uid is not None and external_uid != "alertmanager":
        raise SystemExit(
            "Alertmanager переключён не на тот datasource: "
            f"external_alertmanager_uid={external_uid!r}"
        )


def existing_alert_rules(opener) -> list:
    status, data = request(opener, "GET", "/api/v1/provisioning/alert-rules")
    if status != 200:
        detail = ""
        if isinstance(data, dict) and data.get("message"):
            detail = f": {data['message']}"
        elif isinstance(data, str) and data:
            detail = f": {data}"
        raise GrafanaError(
            f"GET /api/v1/provisioning/alert-rules: HTTP {status}{detail}"
        )
    if isinstance(data, list):
        return data
    if isinstance(data, dict):
        return data.get("alertRules", data.get("items", [])) or []
    return []


def rule_uid(title: str) -> str:
    return title.lower().replace(" ", "-")


def explore_url_template() -> str:
    query = (
        f'{{container="{CONTAINER_PLACEHOLDER}", '
        f'level="{LEVEL_PLACEHOLDER}", '
        f'category="{CATEGORY_PLACEHOLDER}"}}'
    )
    left = {
        "datasource": "loki",
        "queries": [
            {
                "refId": "A",
                "datasource": {"type": "loki", "uid": "loki"},
                "expr": query,
                "queryType": "range",
                "editorMode": "code",
            }
        ],
        "range": dict(EXPLORE_RANGE),
    }
    encoded = urllib.parse.quote(json.dumps(left, separators=(",", ":")), safe="")
    encoded = encoded.replace(
        CONTAINER_PLACEHOLDER, "{{ urlquery $labels.container }}"
    )
    encoded = encoded.replace(LEVEL_PLACEHOLDER, "{{ urlquery $labels.level }}")
    encoded = encoded.replace(CATEGORY_PLACEHOLDER, "{{ urlquery $labels.category }}")
    return f"{PUBLIC_URL}explore?left={encoded}"


def alert_rule_payload(folder_uid: str, title: str, expr: str, summary: str) -> dict:
    return {
        "uid": rule_uid(title),
        "title": title,
        "folderUID": folder_uid,
        "ruleGroup": ALERT_GROUP,
        "noDataState": "OK",
        "execErrState": "OK",
        "for": "0s",
        "condition": "C",
        "annotations": {
            "summary": summary,
            "description": (
                f"За {LOG_ALERT_PERIOD} записей уровня Error/Fatal: "
                "{{ $labels.container }} ({{ $labels.category }}): "
                f"{{{{ $values.B }}}}. "
                f"Grafana Explore: {explore_url_template()}"
            ),
        },
        "labels": {"severity": "critical", "alert_type": "log"},
        "data": [
            {
                "refId": "A",
                "queryType": "range",
                "relativeTimeRange": {"from": LOG_ALERT_PERIOD_SECONDS, "to": 0},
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
                    "type": "reduce",
                    "expression": "A",
                    "reducer": "last",
                    "refId": "B",
                },
            },
            {
                "refId": "C",
                "queryType": "__expr__",
                "relativeTimeRange": {"from": 0, "to": 0},
                "datasourceUid": "__expr__",
                "model": {
                    "type": "threshold",
                    "expression": "B",
                    "conditions": [
                        {"evaluator": {"type": "gt", "params": [0]}}
                    ],
                    "refId": "C",
                },
            },
        ],
    }


def seed_alert_rules(opener, folder_uid: str) -> None:
    rules = existing_alert_rules(opener)
    existing = {
        (rule.get("folderUID"), rule.get("uid"))
        for rule in rules
        if isinstance(rule, dict)
    }

    definitions = [
        (
            "MarsLogError",
            'sum by (container, level, category) (count_over_time({container!="telegram", level=~"Error|Fatal"}'
            f"[{LOG_ALERT_PERIOD}]))",
            "Ошибки в журнале {{ $labels.container }} ({{ $labels.category }}): "
            f"{{{{ $values.B }}}} за {LOG_ALERT_PERIOD}",
        ),
        (
            "MarsTelegramFatalLog",
            'sum by (container, level, category) (count_over_time({container="telegram", level="Fatal"}'
            f"[{LOG_ALERT_PERIOD}]))",
            "Fatal в журнале {{ $labels.container }} ({{ $labels.category }}): "
            f"{{{{ $values.B }}}} за {LOG_ALERT_PERIOD}",
        ),
    ]

    for title, expr, summary in definitions:
        uid = rule_uid(title)
        payload = alert_rule_payload(folder_uid, title, expr, summary)
        headers = {"X-Disable-Provenance": "true"}

        if (folder_uid, uid) in existing:
            status, _ = request(
                opener,
                "PUT",
                f"/api/v1/provisioning/alert-rules/{uid}",
                payload,
                headers=headers,
            )
            if status not in (200, 202):
                raise SystemExit(f"Не удалось обновить правило {title}: HTTP {status}")
            continue

        status, _ = request(
            opener,
            "POST",
            "/api/v1/provisioning/alert-rules",
            payload,
            headers=headers,
        )
        if status not in (200, 201, 202):
            raise SystemExit(f"Не удалось создать правило {title}: HTTP {status}")


def main() -> None:
    if not PASSWORD:
        raise SystemExit("GRAFANA_ADMIN_PASSWORD не задан")

    opener = build_opener()
    try:
        wait_for_grafana(opener)
        login(opener)
        uid = find_folder(opener)
        apply_acl(opener, uid)
        configure_alertmanager(opener)
        seed_alert_rules(opener, uid)

        status, permissions = request(opener, "GET", f"/api/folders/{uid}/permissions")
        if status != 200:
            raise GrafanaError(f"GET /api/folders/{uid}/permissions: HTTP {status}")
        granted = [
            item
            for item in permissions
            if item.get("role") == ROLE and item.get("permission") == VIEW_PERMISSION
        ]
        if not granted:
            raise SystemExit("ACL записан, но не подтверждён при чтении")
    except GrafanaError as error:
        raise SystemExit(f"Ошибка Grafana: {error}") from None

    with open(MARKER, "w", encoding="utf-8") as marker:
        marker.write(f"{FOLDER}:{ROLE}\n")

    print(f"ok: {ROLE} -> View на папку {FOLDER!r} ({uid})", flush=True)


if __name__ == "__main__":
    main()
