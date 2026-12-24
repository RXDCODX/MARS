#!/usr/bin/env bash
#
# Развёртывание стенда MARS из опубликованных образов GHCR.
#
# Использует docker-compose.release.yml как entrypoint: база подключена через
# include, а вместо сборки из исходников подставляются образы
# ghcr.io/<owner>/mars-<service>:<tag>. Это единственный путь развёртывания
# релиза; stack образы не тянет и всегда собирает исходники.
#
# Скрипт поднимает стенд из опубликованных образов. Действие Pull обновляет
# образы из реестра (`--policy always`), а Up качает только отсутствующие
# (`--policy missing`): у `docker compose pull` по умолчанию политика `always`,
# и он каждый раз ходит в GHCR за всеми тегами, даже когда локальные digest
# совпадают.
#
# Стенд поднимается волнами: сначала инфраструктура, затем приложение порциями по
# 4 сервиса. Одновременный старт всех сервисов перегружает встроенный DNS Docker
# (127.0.0.11) и мигратор падает с EAI_AGAIN / «Resource temporarily unavailable».
# Роли, базы и их пароли приводит к .env.production сервис db-init: он выполняется
# при каждом `up` до первого сервиса с БД (depends_on service_completed_successfully).
#
# Волна обрывается сразу, если её контейнер ушёл в цикл перезапуска: скрипт
# печатает последние строки его лога и называет сервис, а не ждёт весь
# --wait-timeout.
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
#   --wait-timeout N   сколько секунд ждать готовности up --wait (по умолчанию 1800)
#   --help             эта справка

set -euo pipefail

MARS_SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck source=common.sh
. "$MARS_SCRIPT_DIR/common.sh"

action="up"
tag=""
registry="ghcr.io"
owner=""
wait_timeout=1800
action_set="no"

while [ $# -gt 0 ]; do
    case "$1" in
        --action) action="$2"; action_set="yes"; shift 2 ;;
        --tag) tag="$2"; shift 2 ;;
        --registry) registry="$2"; shift 2 ;;
        --owner) owner="$2"; shift 2 ;;
        --wait-timeout) wait_timeout="$2"; shift 2 ;;
        --help) mars_help "$0"; exit 0 ;;
        *) fail "Неизвестная опция: $1" ;;
    esac
done

cd "$(mars_root_or_die "$MARS_SCRIPT_DIR")"

# Действие спрашивается только когда не задано явно: скрипт зовут из CI и из
# конвейера, и диалог ждал бы там нажатия клавиши вечно.
if [ "$action_set" = "no" ] && mars_is_interactive; then
    action="$(mars_read_choice "Действие развёртывания" "up" no \
        "pull|Обновить образы из GHCR" \
        "up|Скачать недостающие образы и поднять стенд")"
fi

action_lower="$(printf '%s' "$action" | tr '[:upper:]' '[:lower:]')"

if [ -z "$tag" ]; then
    tag="${MARS_IMAGE_TAG:-}"
fi

# Тег выбирается из локальных git-тегов: набирать версию руками — источник
# опечаток, а произвольный тег остаётся доступен строкой «ввести своё значение».
if [ -z "$tag" ] && mars_is_interactive; then
    tags=()

    while IFS= read -r tag_line; do
        if [ -n "$tag_line" ]; then
            tags+=("$tag_line")
        fi
    done < <(git tag --list 2>/dev/null || true)

    if [ "${#tags[@]}" -gt 0 ]; then
        tag_options=()

        for tag_line in "${tags[@]}"; do
            # Git-тег может содержать `|`; разделитель меню разорвал бы его, и
            # тег молча стал бы обрезанным. Такой тег в списке не показываем —
            # он остаётся доступен явным --tag.
            case "$tag_line" in
                *"|"*) continue ;;
            esac

            tag_options+=("$tag_line|git-тег")
        done

        if [ "${#tag_options[@]}" -gt 0 ]; then
            tag="$(mars_read_choice "Тег образов" "" yes "${tag_options[@]}")"
        else
            tag="$(mars_read_text "Тег образов (например v1.2.3)" "" "")"
        fi
    else
        tag="$(mars_read_text "Тег образов (например v1.2.3)" "" "")"
    fi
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
        docker compose $(compose_args release) pull --policy always
        ;;
    up)
        docker compose $(compose_args release) pull --policy missing
        # Волновой старт: сначала инфраструктура, затем приложение порциями.
        # --remove-orphans выполняется только в первой волне. Сборки здесь нет —
        # release-entrypoint сбрасывает build у всех приложений.
        compose_up_in_waves release "$wait_timeout" 4
        ;;
    *)
        fail "Неизвестное действие: $action (ожидается pull или up)"
        ;;
esac
