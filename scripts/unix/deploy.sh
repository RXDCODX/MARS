#!/usr/bin/env bash
#
# Развёртывание стенда MARS из опубликованных образов GHCR.
#
# Использует deploy/docker-compose.release.yml как override поверх корневого
# docker-compose.yml: вместо сборки из исходников подставляются образы
# ghcr.io/<owner>/mars-<service>:<tag>. Это единственный путь развёртывания
# релиза; stack образы не тянет и всегда собирает исходники.
#
# Тег версии обязателен и берётся только из --tag или переменной MARS_IMAGE_TAG;
# если ни того, ни другого нет — ошибка. Шаблон с зашитым тегом не читается:
# раньше пустой deploy молча поднимал старый v0.0.1.
#
# Примеры:
#   ./scripts/unix/deploy.sh --tag v1.2.3
#   ./scripts/unix/deploy.sh --action pull --tag v1.2.3
#
# Опции:
#   --action pull|up   что сделать (по умолчанию up)
#   --tag ТЕГ          тег образов; без него — MARS_IMAGE_TAG
#   --registry ХОСТ    корень registry (по умолчанию ghcr.io)
#   --owner ИМЯ        владелец пакетов (по умолчанию из origin)
#   --wait-timeout N   сколько секунд ждать готовности up --wait
#   --help             эта справка

set -euo pipefail

MARS_SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck source=common.sh
. "$MARS_SCRIPT_DIR/common.sh"

action="up"
tag=""
registry="ghcr.io"
owner=""
wait_timeout=900

while [ $# -gt 0 ]; do
    case "$1" in
        --action) action="$2"; shift 2 ;;
        --tag) tag="$2"; shift 2 ;;
        --registry) registry="$2"; shift 2 ;;
        --owner) owner="$2"; shift 2 ;;
        --wait-timeout) wait_timeout="$2"; shift 2 ;;
        --help) mars_help "$0"; exit 0 ;;
        *) fail "Неизвестная опция: $1" ;;
    esac
done

action_lower="$(printf '%s' "$action" | tr '[:upper:]' '[:lower:]')"

cd "$(mars_root_or_die "$MARS_SCRIPT_DIR")"

if [ -z "$tag" ]; then
    tag="${MARS_IMAGE_TAG:-}"
fi

if [ -z "$tag" ]; then
    fail "Не задан тег образов. Укажите --tag v1.2.3 или переменную окружения MARS_IMAGE_TAG; значение по умолчанию не подставляется."
fi

if [ -z "$owner" ]; then
    owner="$(git_owner)"

    if [ -z "$owner" ]; then
        owner="rxdcodx"
    fi
fi

export MARS_IMAGE_REGISTRY="${registry}/${owner}"
export MARS_IMAGE_TAG="${tag}"

info "Registry: ${registry}/${owner}, tag: ${tag}"

compose_files=(
    --env-file .env.production
    -f docker-compose.yml
    -f deploy/docker-compose.release.yml
)

case "$action_lower" in
    pull)
        docker compose "${compose_files[@]}" pull
        ;;
    up)
        docker compose "${compose_files[@]}" pull
        # --remove-orphans обязателен: контейнеры, оставшиеся от прошлой
        # раскладки, иначе продолжают занимать имена и порты. Сборки здесь нет —
        # release-override сбрасывает build у всех приложений.
        docker compose "${compose_files[@]}" up -d --wait --wait-timeout "$wait_timeout" --remove-orphans
        ;;
    *)
        fail "Неизвестное действие: $action (ожидается pull или up)"
        ;;
esac
