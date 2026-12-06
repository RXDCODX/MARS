#!/usr/bin/env bash
#
# Развёртывание стенда MARS из опубликованных образов GHCR.
#
# Использует docker-compose.release.yml как entrypoint: база подключена через
# include, а вместо сборки из исходников подставляются образы
# ghcr.io/<owner>/mars-<service>:<tag>. Это единственный путь развёртывания
# релиза; stack образы не тянет и всегда собирает исходники.
#
# Стенд поднимается волнами: сначала инфраструктура, затем приложение порциями по
# 4 сервиса. Одновременный старт всех сервисов перегружает встроенный DNS Docker
# (127.0.0.11) и мигратор падает с EAI_AGAIN / «Resource temporarily unavailable».
# Между волнами пароли сервисных ролей Postgres сверяются с .env.production
# идемпотентными ALTER ROLE: смена MARS_*_PASSWORD иначе не доходит до
# существующей БД и сервис падает на 28P01.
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

# Один entrypoint вместо цепочки оверрайдов: база подключена через include.
# shellcheck disable=SC2046
case "$action_lower" in
    pull)
        docker compose $(compose_args release) pull
        ;;
    up)
        docker compose $(compose_args release) pull
        # Волновой старт: сначала инфраструктура, затем приложение порциями.
        # --remove-orphans выполняется только в первой волне. Сборки здесь нет —
        # release-entrypoint сбрасывает build у всех приложений.
        compose_up_in_waves release "$wait_timeout" 4 .env.production
        ;;
    *)
        fail "Неизвестное действие: $action (ожидается pull или up)"
        ;;
esac
