#!/usr/bin/env bash
#
# Стенд на docker compose: поднять, погасить, посмотреть логи.
#
# Обёртка над compose с осмысленными действиями вместо длинных строк. Тонкости,
# которые она держит:
#
#   - docker-compose.dev.yml подключается только с --dev. Он переименован из
#     override намеренно, чтобы обычный `docker compose up` не подхватывал
#     dev-сборку (dotnet run) молча. В dev-режиме client-ui тоже собирается как
#     обычный статический nginx-образ и пересобирается автоматически при
#     up/recreate;
#   - up собирает только изменившиеся образы по умолчанию: compose собирает
#     образ только тогда, когда его нет, и после правки кода молча запускал
#     предыдущую сборку, а безусловный build гонял все сервисы на каждом
#     запуске. Хэш входов Dockerfile хранится в метке образа
#     mars.build.inputs; неизменённые образы пропускаются. --force-build
#     (или устаревший --build) пересобирает всё выбранное, --no-build —
#     явный отказ от сборки;
#   - up всегда с --wait: compose возвращается, когда контейнеры запустились, а
#     не когда готовы. Без него следующий шаг (или разработчик) полезет в
#     Gateway, который ещё не слушает; --remove-orphans удаляет контейнеры
#     сервисов, уже удалённых из compose;
#   - .env.development (или .env.production без --dev) создаётся из своего шаблона,
#     если его нет: без него compose берёт значения по умолчанию, стенд
#     поднимается с пустыми паролями, а 01-databases.sh останавливается на первой
#     проверке. Существующий файл не перезаписывается — в нём настоящие секреты
#     стенда;
#   - down -v сносит Docker-тома с базами и инфраструктурой. Медиа подключаются
#     отдельным bind mount через обязательный MEDIA_STORAGE_HOST_PATH и этой
#     командой не удаляются — их резервную копию делайте отдельно.
#
# Наружу открыт Gateway (панель egress-proxy доступна по /egress/ui/ на его порту); порт Gateway берётся из общей схемы хостовых
# портов (MARS_PORT_GATEWAY = MARS_PORT_BASE + 0): у боевого стенда 7001, у стенда
# разработки 6001. Инфраструктуру наружу выпускает только dev-оверрайд
# (MARS_PORT_POSTGRES, MARS_PORT_RABBITMQ, MARS_PORT_GRAFANA и прочие), а не
# постоянные числа.
#
# Примеры:
#   ./scripts/unix/stack.sh --action up
#   ./scripts/unix/stack.sh --action up --dev
#   ./scripts/unix/stack.sh --action logs --service gateway
#   ./scripts/unix/stack.sh --action down --volumes
#
# Опции:
#   --action up|down|remove|restart|logs|ps|pull|config   что сделать (по умолчанию up)
#   --service ИМЯ                                    ограничить сервисами
#   --dev                                            стенд разработки: dev-оверрайд, сборка и запуск в контейнерах
#   --force-build                                   собирать выбранные образы принудительно
#   --build                                         (устарело) синоним --force-build
#   --no-build                                      не пересобирать образы при up/restart
#   --volumes                                        снести тома при down
#   --wait-timeout N                                 сколько ждать готовности
#   --tail N                                         строк логов
#   --dry-run                                        напечатать команду compose и выйти
#   --help                                           эта справка

set -euo pipefail

MARS_SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck source=common.sh
. "$MARS_SCRIPT_DIR/common.sh"

action="up"
services=""
mode="local"
build="no"
force_build="no"
no_build="no"
volumes="no"
recreate="no"
dry_run="no"
wait_timeout=900
tail=200
action_set="no"
service_set="no"

while [ $# -gt 0 ]; do
    case "$1" in
        --action) action="$2"; action_set="yes"; shift 2 ;;
        --service) services="$services $2"; service_set="yes"; shift 2 ;;
        --dev) mode="dev"; shift ;;
        --build) build="yes"; shift ;;
        --force-build) force_build="yes"; shift ;;
        --no-build) no_build="yes"; shift ;;
        --volumes) volumes="yes"; shift ;;
        --recreate) recreate="yes"; shift ;;
        --dry-run) dry_run="yes"; shift ;;
        --wait-timeout) wait_timeout="$2"; shift 2 ;;
        --tail) tail="$2"; shift 2 ;;
        --help) mars_help "$0"; exit 0 ;;
        *) fail "Неизвестная опция: $1" ;;
    esac
done

if [ "$build" = "yes" ]; then
    force_build="yes"
fi

if [ "$force_build" = "yes" ] && [ "$no_build" = "yes" ]; then
    fail "Опции --force-build/--build и --no-build взаимоисключающие."
fi

cd "$(mars_root_or_die "$MARS_SCRIPT_DIR")"

# Действие и сервисы спрашиваются только когда не заданы явно: скрипт зовут из
# CI, из конвейера и из IDE, и диалог ждал бы там нажатия клавиши вечно.
services_from_compose() {
    awk '
        /^services:[[:space:]]*$/ { inside = 1; next }
        inside && /^[A-Za-z]/ { exit }
        inside && /^  [A-Za-z0-9_-]+:[[:space:]]*$/ {
            name = $1
            gsub(/\r/, "", name)
            sub(/:$/, "", name)
            if (name != "build" && name != "healthcheck" && name != "networks" && name != "dns") {
                print name
            }
        }
    ' docker-compose.yml
}

if [ "$action_set" = "no" ] && mars_is_interactive; then
    action="$(mars_read_choice "Действие со стендом" "up" no \
        "up|Поднять стенд и дождаться готовности" \
        "down|Погасить стенд, тома сохранить" \
        "remove|Удалить контейнеры, тома сохранить" \
        "restart|Перезапустить контейнеры" \
        "logs|Смотреть логи (follow)" \
        "ps|Список контейнеров стенда" \
        "pull|Скачать недостающие образы" \
        "config|Напечатать итоговый compose-конфиг")"
fi

if [ "$service_set" = "no" ] && mars_is_interactive; then
    case "$action" in
        logs|restart|remove|ps)
            service_choices=("все сервисы|без ограничения")

            for service in $(services_from_compose); do
                service_choices+=("$service|сервис compose")
            done

            service_choice="$(mars_read_choice "Сервис" "все сервисы" yes "${service_choices[@]}")"

            if [ "$service_choice" = "все сервисы" ]; then
                services=""
            else
                services="$service_choice"
            fi
            ;;
    esac
fi

if [ "$volumes" = "yes" ] && mars_is_interactive; then
    mars_confirm "Снести Docker-тома?" no "Базы и инфраструктура будут пересозданы." || volumes="no"
fi

if [ "$mode" = "dev" ]; then
    label="dev (containers)"
else
    label="production"
fi

step "compose: $action, стенд $label"

# Сборка — поведение по умолчанию: хэш входов в метке образа пропускает
# неизменённые сервисы, а `--no-build` — явный отказ для случая «образы уже
# собраны».
build_images="yes"
if [ "$no_build" = "yes" ]; then
    build_images="no"
fi

if [ "$dry_run" = "yes" ]; then
    dry_arguments="$action"
    if [ "$action" = "pull" ]; then
        # У `docker compose pull` политика по умолчанию `always`: без явного
        # missing он каждый раз проверяет реестр, даже если образ уже есть.
        dry_arguments="pull --policy missing"
    elif [ "$action" = "up" ]; then
        dry_arguments="up -d --remove-orphans"
        dry_arguments="$dry_arguments --wait --wait-timeout $wait_timeout"
    fi
    # Сборка идёт отдельным шагом по одному сервису — показать и её.
    dry_env_file=".env.development"
    [ "$mode" = "local" ] && dry_env_file=".env.production"

    if [ "$build_images" = "yes" ] &&
        { [ "$action" = "up" ] || { [ "$action" = "restart" ] && [ "$recreate" = "yes" ]; }; }; then
        if [ -n "$services" ]; then
            # Явный список печатается всегда: он уже задан, docker и
            # `compose config` для него не нужны, а реальный запуск создаёт файл
            # среды через ensure_env_file до сборки.
            dry_build_targets="$services"
        elif [ -f "$dry_env_file" ]; then
            # Автоопределение идёт через `docker compose config --format json`,
            # а compose с --env-file падает на отсутствующем файле среды (он в
            # .gitignore, и на чистом клоне его нет). В dry-run docker не нужен,
            # поэтому без файла печатается только команда up.
            dry_build_targets="$(mars_buildable_services $(compose_args "$mode"))"
        else
            dry_build_targets=""
        fi

        for dry_build_target in $dry_build_targets; do
            printf 'docker compose %s build %s\n' "$(compose_args "$mode")" "$dry_build_target"
        done
    fi

    printf 'docker compose %s %s\n' "$(compose_args "$mode")" "$dry_arguments"
    exit 0
fi

need_cmd docker "Нужен Docker: стенд живёт в контейнерах."

# Файл среды нужен любой команде compose, а не только `up`: с --env-file compose
# падает с «couldn't find env file» на отсутствующем файле, то есть `logs` и `ps`
# перестают работать, когда среду не поднимали этой машине.
ensure_env_file "$mode"

# Паритет ключей проверяется ДО compose: на пустой переменной compose не падает, а
# поднимает стенд со случайным хост-портом (matoi, пять gRPC-портов, в бою —
# Gateway вместо 7001). Отставший файл окружения — тихая поломка, и увидеть её надо
# здесь, а не при разборе «почему Gateway не на 6001».
if [ -f "$environment.example" ]; then
    test_env_file_parity "$environment" "$environment.example"
fi

case "$action" in
    up)
        # --wait и без --build тоже нужен: сервисы поднимаются по
        # service_healthy, и на холодном томе postgres это минуты.
        arguments=(up -d --remove-orphans)

        [ "$recreate" = "yes" ] && arguments+=(--force-recreate)

        arguments+=(--wait --wait-timeout "$wait_timeout")
        ;;
    down)
        arguments=(down)

        if [ "$volumes" = "yes" ]; then
            note "Docker-тома будут снесены: базы пересоздаются. MEDIA_STORAGE_HOST_PATH не удаляется."
            arguments+=(-v)
        fi
        ;;
    remove)
        # Удаляет контейнеры, но тома не трогает: анонимные тома баз
        # остаются, следующий `up` поднимет стенд на прежних данных.
        note "Контейнеры будут удалены, тома сохранятся."
        arguments=(rm -f)
        ;;
    restart)
        if [ "$recreate" = "yes" ]; then
            arguments=(up -d --remove-orphans)
            arguments+=(--force-recreate --wait --wait-timeout "$wait_timeout")
        else
            arguments=(restart)
        fi
        ;;
    logs) arguments=(logs --no-color --follow --tail "$tail") ;;
    ps) arguments=(ps) ;;
    pull) arguments=(pull --policy missing) ;;
    config) arguments=(config) ;;
    *) fail "Неизвестное действие: $action." ;;
esac

# Имена сервисов идут после команды compose, а не перед ней:
# `docker compose -f … gateway up` — это «сервис gateway и подкоманда up», а
# compose ждёт подкоманду сразу после -f.

# Сборка идёт отдельным шагом и по одному сервису: `up --build` уходит в bake,
# где Docker Desktop не укладывается в дедлайн BuildKit
# ("Internal: context deadline exceeded"), хотя код собирается.
if [ "$build_images" = "yes" ] &&
    { [ "$action" = "up" ] || { [ "$action" = "restart" ] && [ "$recreate" = "yes" ]; }; }; then
    build_args=()
    if [ -n "${MARS_BUILD_PROXY_URL:-}" ]; then
        # Оба регистра: apt/git читают нижний, .NET/NuGet — верхний.
        build_args+=(
            --build-arg "HTTP_PROXY=$MARS_BUILD_PROXY_URL"
            --build-arg "HTTPS_PROXY=$MARS_BUILD_PROXY_URL"
            --build-arg "http_proxy=$MARS_BUILD_PROXY_URL"
            --build-arg "https_proxy=$MARS_BUILD_PROXY_URL"
            --build-arg "NO_PROXY=127.0.0.1,localhost,::1"
            --build-arg "no_proxy=127.0.0.1,localhost,::1"
        )
    fi

    if [ -n "$services" ]; then
        build_targets="$services"
    else
        build_targets="$(mars_buildable_services $(compose_args "$mode"))"
    fi

    plan_file=""
    if [ -n "$build_targets" ]; then
        plan_file="$(mktemp "${TMPDIR:-/tmp}/mars-build-plan.XXXXXX")"
        mars_compose_build_plan $(compose_args "$mode") > "$plan_file" || true
        trap 'rm -f "$plan_file"' EXIT
    fi

    for build_target in $build_targets; do
        image="$(awk -F '\t' -v s="$build_target" '$1==s {print $2; exit}' "$plan_file" 2>/dev/null || true)"
        hash="$(awk -F '\t' -v s="$build_target" '$1==s {print $3; exit}' "$plan_file" 2>/dev/null || true)"

        if [ "$force_build" != "yes" ] && [ -n "$image" ] && [ -n "$hash" ]; then
            label="$(docker image inspect "$image" --format '{{index .Config.Labels "mars.build.inputs"}}' 2>/dev/null || true)"
            if [ "$label" = "$hash" ]; then
                info "Сборка: $build_target — актуален, пропуск"
                continue
            fi
        fi

        step "Сборка: $build_target"
        if [ -n "$hash" ]; then
            if [ "${#build_args[@]}" -gt 0 ]; then
                run_or_fail docker "compose build $build_target" compose $(compose_args "$mode") build "${build_args[@]}" --build-arg "MARS_BUILD_INPUTS_HASH=$hash" "$build_target"
            else
                run_or_fail docker "compose build $build_target" compose $(compose_args "$mode") build --build-arg "MARS_BUILD_INPUTS_HASH=$hash" "$build_target"
            fi
        elif [ "${#build_args[@]}" -gt 0 ]; then
            run_or_fail docker "compose build $build_target" compose $(compose_args "$mode") build "${build_args[@]}" "$build_target"
        else
            run_or_fail docker "compose build $build_target" compose $(compose_args "$mode") build "$build_target"
        fi
    done
fi

# shellcheck disable=SC2086
run_or_fail docker "compose $action" compose $(compose_args "$mode") "${arguments[@]}" $services

if [ "$action" = "up" ]; then
    gateway_port="$(env_value "$environment" MARS_PORT_GATEWAY)"

    if [ -z "$gateway_port" ]; then
        fail "$environment не содержит MARS_PORT_GATEWAY. Пересоздайте файл из шаблона: схема хостовых портов появилась позже, и стенд поднялся бы на пустом порту."
    fi

    ok "Стенд готов. Наружу открыт Gateway: http://localhost:$gateway_port (панель egress-proxy: http://localhost:$gateway_port/egress/ui/)"
    info "Логи одного сервиса: ./scripts/unix/stack.sh --action logs --service gateway"
elif [ "$action" = "down" ]; then
    ok "Стенд погашен."
elif [ "$action" = "remove" ]; then
    ok "Контейнеры удалены, тома сохранены."
fi
