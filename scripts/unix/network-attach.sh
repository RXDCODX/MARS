#!/usr/bin/env bash
#
# Подключает внешний контейнер mihomo к сети активного стенда MARS.
#
# Сеть стенда теперь своя у каждого проекта (<project>_mars-network), а не одна
# общая mars-network: иначе одинаковые псевдонимы служб разрешались в контейнеры
# чужого стенда. Плата за изоляцию — внешний контейнер egress-прокси (mihomo)
# больше не оказывается в сети автоматически: его нужно подключить к тому
# проекту, которому нужен прокси.
#
# Скрипт идемпотентен: уже подключённый контейнер — не ошибка, а сообщение.
# Конфиг и секреты mihomo живут вне репозитория.
#
# Примеры:
#   ./scripts/unix/network-attach.sh
#   ./scripts/unix/network-attach.sh --mode dev
#
# Опции:
#   --mode local|dev|release   какой стенд: local/release — mars-prod, dev — mars-dev
#   --container ИМЯ            имя контейнера egress-прокси (по умолчанию mihomo)
#   --help                     эта справка

set -euo pipefail

MARS_SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck source=common.sh
. "$MARS_SCRIPT_DIR/common.sh"

mode="local"
container="mihomo"
mode_set="no"
container_set="no"

while [ $# -gt 0 ]; do
    case "$1" in
        --mode) mode="$2"; mode_set="yes"; shift 2 ;;
        --container) container="$2"; container_set="yes"; shift 2 ;;
        --help) mars_help "$0"; exit 0 ;;
        *) fail "Неизвестная опция: $1" ;;
    esac
done

cd "$(mars_root_or_die "$MARS_SCRIPT_DIR")"

# Стенд и контейнер спрашиваются только когда не заданы явно: скрипт зовут из
# CI и из конвейера, и диалог ждал бы там нажатия клавиши вечно.
if [ "$mode_set" = "no" ] && mars_is_interactive; then
    mode="$(mars_read_choice "Какой стенд" "local" no \
        "local|Локальный стенд (mars-prod)" \
        "dev|Стенд разработки (mars-dev)" \
        "release|Стенд из опубликованных образов")"
fi

if [ "$container_set" = "no" ] && mars_is_interactive; then
    if command -v docker >/dev/null 2>&1; then
        containers=()

        while IFS= read -r name; do
            if [ -n "$name" ]; then
                containers+=("$name")
            fi
        done < <(docker ps --format '{{.Names}}' 2>/dev/null || true)

        if [ "${#containers[@]}" -gt 0 ]; then
            container_options=()

            for name in "${containers[@]}"; do
                container_options+=("$name|запущенный контейнер")
            done

            container="$(mars_read_choice "Имя контейнера egress-прокси" "mihomo" yes "${container_options[@]}")"
        else
            container="$(mars_read_text "Имя контейнера egress-прокси" "mihomo" "")"
        fi
    else
        container="$(mars_read_text "Имя контейнера egress-прокси" "mihomo" "")"
    fi
fi

need_cmd docker "Нужен Docker: сеть принадлежит compose-проекту."

if [ "$mode" = "dev" ]; then
    project="mars-dev"
else
    project="mars-prod"
fi

network="${project}_mars-network"

if ! docker inspect --type container "$container" >/dev/null 2>&1; then
    fail "Контейнер '$container' не найден. Поднимите egress-прокси или укажите --container."
fi

if ! docker network inspect "$network" >/dev/null 2>&1; then
    fail "Сеть '$network' не найдена. Сначала поднимите стенд: ./scripts/unix/stack.sh --action up."
fi

if output="$(docker network connect "$network" "$container" 2>&1)"; then
    ok "$container подключён к $network."
else
    case "$output" in
        *"already exists"*)
            info "$container уже подключён к $network."
            ;;
        *)
            fail "Не удалось подключить $container к $network: $output"
            ;;
    esac
fi
