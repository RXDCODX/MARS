#!/usr/bin/env bash
#
# Сборка решения, restore и publish — теми же командами, что и в CI.
#
# Точное соответствие обязательно: `dotnet build MARS.slnx -c Release` из
# ci.yml и локальный `dotnet build -c Debug` проверяют разное. В частности,
# предупреждения компиляции становятся ошибками только в Release:
# TreatWarningsAsErrors задан в каждом .csproj, а Debug-сборка CI не
# проверяет.
#
# Примеры:
#   ./scripts/unix/build.sh                                  собрать всё решение
#   ./scripts/unix/build.sh --project MARS.Gateway --configuration Debug
#   ./scripts/unix/build.sh --action publish --project MARS.Gateway
#
# Опции:
#   --action restore|build|publish   что делать (по умолчанию build)
#   --project ИМЯ                    каталог сервиса из src/ или путь к .csproj
#   --configuration Debug|Release    конфигурация (по умолчанию Release)
#   --no-restore                     не восстанавливать пакеты
#   --help                           эта справка

set -euo pipefail

MARS_SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck source=common.sh
. "$MARS_SCRIPT_DIR/common.sh"

action="build"
action_set="no"
project=""
project_set="no"
configuration="Release"
configuration_set="no"
no_restore="no"

while [ $# -gt 0 ]; do
    case "$1" in
        --action)
            action="$2"
            action_set="yes"
            shift 2
            ;;
        --project)
            project="$2"
            project_set="yes"
            shift 2
            ;;
        --configuration)
            configuration="$2"
            configuration_set="yes"
            shift 2
            ;;
        --no-restore) no_restore="yes"; shift ;;
        --help) mars_help "$0"; exit 0 ;;
        *) fail "Неизвестная опция: $1" ;;
    esac
done

cd "$(mars_root_or_die "$MARS_SCRIPT_DIR")"

# service_projects печатает каталоги src/MARS.*/ со своим .csproj того же имени.
# Это и есть сервисы, которые можно собрать или опубликовать поимённо.
service_projects() {
    local directory name

    for directory in src/*/; do
        name="$(basename "$directory")"

        case "$name" in
            MARS.*)
                if [ -f "src/$name/$name.csproj" ]; then
                    printf '%s\n' "$name"
                fi
                ;;
        esac
    done | sort
}

# Интерактивный выбор: спрашиваем только то, чего нет в вызове. Явно переданные
# параметры, не-TTY и MARS_NONINTERACTIVE оставляют поведение прежним — ни одного
# вопроса.
if mars_is_interactive; then
    if [ "$action_set" != "yes" ]; then
        action="$(mars_read_choice "Что сделать?" "build" "no" \
            "restore|Восстановить NuGet-пакеты" \
            "build|Собрать решение или проект" \
            "publish|Опубликовать проект в publish/")"
    fi

    if [ "$configuration_set" != "yes" ]; then
        configuration="$(mars_read_choice "Конфигурация" "Release" "no" \
            "Debug|Отладочная сборка" \
            "Release|Оптимизированная сборка")"
    fi

    if [ "$project_set" != "yes" ] && { [ "$action" = "build" ] || [ "$action" = "publish" ]; }; then
        options=()
        while IFS= read -r name; do
            options+=("$name")
        done < <(service_projects)

        if [ "${#options[@]}" -eq 0 ]; then
            fail "В src/ не найдено ни одного проекта MARS.* — выбирать не из чего."
        fi

        displays=()
        for name in "${options[@]}"; do
            displays+=("$name|проект сервиса")
        done

        if [ "$action" = "publish" ]; then
            # Публиковать решение целиком нечего: только сервисы, с «своим» вводом.
            project="$(mars_read_choice "Какой проект публиковать?" "" "yes" "${displays[@]}")"
        else
            # «всё решение» — пустой project: ниже собирается MARS.slnx.
            solution_display="всё решение (MARS.slnx)|собрать всё решение"
            selection="$(mars_read_choice "Что собирать?" "всё решение (MARS.slnx)" "no" "$solution_display" "${displays[@]}")"

            if [ "$selection" = "всё решение (MARS.slnx)" ]; then
                project=""
            else
                project="$selection"
            fi
        fi
    fi
fi

need_cmd dotnet "Нужен .NET SDK версии из global.json (10.0.x)."

if [ "$action" = "publish" ] && [ -z "$project" ]; then
    fail "Для publish нужен --project: публиковать решение целиком нечего."
fi

step "Действие: $action, конфигурация: $configuration"

if [ "$action" = "restore" ]; then
    run_or_fail dotnet "Восстановление пакетов" restore MARS.slnx
    exit 0
fi

if [ "$action" = "build" ]; then
    # Отдельный restore перед сборкой нужен не для красоты: без него
    # `dotnet build` сам запускает restore, но неявно, и его ошибка выглядит
    # как ошибка компиляции — а это разные диагностики.
    if [ "$no_restore" != "yes" ]; then
        info "Восстановление пакетов"
        run_or_fail dotnet "Восстановление пакетов" restore MARS.slnx
    fi

    info "Сборка MARS.slnx"

    if [ "$no_restore" = "yes" ]; then
        run_or_fail dotnet "Сборка решения" build MARS.slnx -c "$configuration" --no-restore
    else
        run_or_fail dotnet "Сборка решения" build MARS.slnx -c "$configuration"
    fi

    ok "Решение собрано."
    exit 0
fi

if [ "$action" = "publish" ]; then
    project_file="$(resolve_project_file "$project")"
    project_name="$(basename "$project_file" .csproj)"

    info "Публикация $project_name в publish/$project_name"

    if [ "$no_restore" = "yes" ]; then
        run_or_fail dotnet "Публикация $project_name" \
            publish "$project_file" -c "$configuration" -o "publish/$project_name" --no-restore
    else
        run_or_fail dotnet "Публикация $project_name" \
            publish "$project_file" -c "$configuration" -o "publish/$project_name"
    fi

    ok "Опубликовано в publish/$project_name (каталог publish/ в .gitignore)."
    exit 0
fi

fail "Неизвестное действие: $action. Ожидалось restore, build или publish."
