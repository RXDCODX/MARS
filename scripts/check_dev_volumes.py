#!/usr/bin/env python3
"""Checks docker-compose.dev.yml for the "prebuilt dev" invariant.

Dev-сервисы запускают тот же publish-артефакт, что и прод: образ собирается
стадией ``final`` (multi-stage build внутри ``docker compose build``), а
контейнер только исполняет ``dotnet MARS.<Service>.Host.dll`` из ENTRYPOINT.
Исходники в контейнер не монтируются, SDK внутри нет, поэтому:

* нет bind-mount репозитория (``./:/src``) и монтирований под ``/src``;
* нет ``command``, собирающих приложение (``dotnet run``/``build``/``watch``);
* Dockerfile не содержит stub-стадии ``FROM … AS dev``.

Проверка падает, если кто-то вернёт один из этих признаков: тогда dev снова
начнёт компилироваться в контейнере и разойдётся с прод-образом.

Usage:
  python3 scripts/check_dev_volumes.py --root .
  python3 scripts/check_dev_volumes.py --root . --compose docker-compose.dev.yml
"""

from __future__ import annotations

import argparse
import os
import re
import sys

DOTNET_COMMAND_RE = re.compile(r"\b(dotnet\s+(run|watch|build|publish))\b")
SRC_MOUNT_RE = re.compile(r":/src(/|\b)")
DEV_STAGE_RE = re.compile(r"^FROM\s+\S+\s+AS\s+dev\s*$", re.IGNORECASE)


def fail(msg: str) -> "None":
    sys.stderr.write(f"    x {msg}\n")
    sys.exit(1)


def load_text(path: str) -> str:
    with open(path, "r", encoding="utf-8") as f:
        return f.read()


def parse_services(compose_path: str):
    """Возвращает {service: {"lines": [...], "build_target": str|None}}."""
    lines = load_text(compose_path).splitlines()
    services: dict[str, dict] = {}
    current = None
    in_services = False
    for line in lines:
        if re.match(r"^services:\s*$", line):
            in_services = True
            continue
        if in_services and re.match(r"^[a-zA-Z]", line):
            in_services = False
        if not in_services:
            continue
        m = re.match(r"^  ([a-z0-9-]+):\s*$", line)
        if m:
            current = m.group(1)
            services[current] = {"lines": [], "build_target": None}
            continue
        if current is None:
            continue
        services[current]["lines"].append(line)
        t = re.match(r"^\s+target:\s*(\S+)\s*$", line)
        if t:
            services[current]["build_target"] = t.group(1)
    return services


def check_compose(compose_path: str) -> list[str]:
    problems = []
    services = parse_services(compose_path)
    if not services:
        fail(f"в {compose_path} не найдено ни одного сервиса")

    for name, meta in services.items():
        body = "\n".join(meta["lines"])
        target = meta["build_target"]

        if target is not None and target != "final":
            problems.append(
                f"{name}: build.target={target}, ожидается final "
                "(dev обязан использовать готовый publish-артефакт)"
            )
        for line in meta["lines"]:
            stripped = line.strip()
            if stripped.startswith("- ") and SRC_MOUNT_RE.search(stripped):
                problems.append(f"{name}: монтирует исходники в /src ({stripped})")
            if re.search(r"\./:/src", stripped):
                problems.append(f"{name}: bind-mount репозитория ({stripped})")
            if stripped.startswith("command:") and DOTNET_COMMAND_RE.search(stripped):
                problems.append(
                    f"{name}: command собирает приложение ({stripped}) — "
                    "запуск должен идти из ENTRYPOINT образа"
                )
        if '"dotnet"' in body and "command:" in body:
            problems.append(f"{name}: command переопределяет запуск dotnet")
    return problems


def check_dockerfiles(root: str) -> list[str]:
    problems = []
    for base, dirs, names in os.walk(os.path.join(root, "src")):
        if "node_modules" in base:
            continue
        if "Dockerfile" not in names:
            continue
        path = os.path.join(base, "Dockerfile")
        rel = os.path.relpath(path, root).replace("\\", "/")
        for no, line in enumerate(load_text(path).splitlines(), start=1):
            if DEV_STAGE_RE.match(line):
                problems.append(f"{rel}:{no}: stub-стадия 'FROM … AS dev' больше не нужна")
    return problems


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("--root", default=".")
    ap.add_argument("--compose", default="docker-compose.dev.yml")
    args = ap.parse_args()

    root = os.path.abspath(args.root)
    compose_path = args.compose
    if not os.path.isabs(compose_path):
        compose_path = os.path.join(root, compose_path)

    print("    - проверяю prebuilt dev-инвариант (final-образ, без /src, без dotnet build)")

    problems = check_compose(compose_path) + check_dockerfiles(root)
    if problems:
        sys.stderr.write(f"    x несоответствия в {os.path.basename(compose_path)}:\n")
        for p in problems:
            sys.stderr.write(f"      - {p}\n")
        sys.stderr.write(
            "\n    Причина: dev-сервисы должны запускать готовый publish-артефакт,\n"
            "    а не собирать bind-mounted исходники внутри контейнера.\n"
        )
        sys.exit(1)

    print("    ok: dev-сервисы запускают publish-артефакт, исходники не монтируются")


if __name__ == "__main__":
    main()
