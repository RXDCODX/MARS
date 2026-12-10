#!/usr/bin/env bash
#
# Проверяет, что dev-стенд собирает и запускает готовый publish-артефакт.
#
# Dev-сервисы используют стадию final (multi-stage build внутри
# docker compose build) и исполняют ENTRYPOINT образа. Исходники в контейнер
# не монтируются, SDK внутри нет: компиляции на старте нет, гонок за общие
# obj/bin тоже. Скрипт падает, если кто-то вернёт bind-mount ./:/src,
# монтирование под /src, command с dotnet run/build/watch или stub-стадию
# FROM … AS dev в Dockerfile.
#
# Использование:
#   ./scripts/unix/check-dev-volumes.sh
#   ./scripts/unix/check-dev-volumes.sh --compose docker-compose.dev.yml
#
# Опции:
#   --compose FILE      dev compose-файл с проверяемым набором сервисов
#   --help              эта справка

set -euo pipefail

MARS_SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck source=common.sh
. "$MARS_SCRIPT_DIR/common.sh"

compose="docker-compose.dev.yml"

while [ $# -gt 0 ]; do
    case "$1" in
        --compose) compose="$2"; shift 2 ;;
        --help) mars_help "$0"; exit 0 ;;
        *) fail "Неизвестная опция: $1" ;;
    esac
done

cd "$(mars_root_or_die "$MARS_SCRIPT_DIR")"

python="$(python_cmd)"
"$python" scripts/check_dev_volumes.py --root . --compose "$compose"
