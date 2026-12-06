#!/usr/bin/env bash
#
# Проверяет, что в docker-compose.dev.yml у каждого dev-сервиса есть obj/bin
# volume mounts для всех проектов в замыкании ProjectReference.
#
# Dev-контейнер монтирует ./:/src и собирает исходники через dotnet watch/build.
# Если у какого-то проекта нет отдельного named volume для obj/bin, контейнеры
# перезаписывают артефакты друг друга — и это не безобидно: GenerateDepsFile,
# AssemblyAttributes, locked dll и polling watcher ломаются на общих файлах.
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
