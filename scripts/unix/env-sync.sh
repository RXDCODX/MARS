#!/usr/bin/env bash
#
# Сверка и пересборка файлов окружения .env.development / .env.production.
#
# Шаблоны .env.development.example и .env.production.example лежат в git и
# обновляются вместе с кодом. Реальные файлы .env.development и .env.production в
# git не попадают: в них секреты стенда. Отставший файл не ломает compose сразу —
# он поднимает стенд с пустым портом, а docker на пустом порту выдаёт случайный
# хост-порт. Снаружи это выглядит как работающий стенд.
#
# check только читает и печатает имена ключей: отсутствующие, лишние и дубликаты.
# Он никогда не создаёт и не изменяет файлы. Интерактивно после отчёта скрипт
# предлагает пересобрать расходящийся файл (или создать отсутствующий).
#
# sync создаёт отсутствующий файл из шаблона и корневого .constants. Значения
# .constants авторитетны и дописываются блоком в конец файла. Существующий файл
# sync пересобирает построчно по шаблону: комментарии, пустые строки и порядок
# ключей (а значит, и номера строк) остаются шаблонными, а значения берутся из
# реального файла. Ключи, которых в шаблоне нет, сохраняются и дописываются в
# конец под отдельным заголовком. Перед заменой делается <файл>.bak, запись идёт
# через временный файл и атомарную подмену; права существующего файла
# сохраняются.
#
# Значения не печатаются никогда: это секреты стенда. Наружу выходят только имена
# ключей, счётчики и имена файлов. Поэтому пересборка существующего файла требует
# явного --force: в CI и в конвейере подтвердить её некому.
#
# Алгоритм разбора и пересборки живёт в одном файле scripts/env_sync.py: обёртки
# PowerShell и bash ничего не разбирают сами, иначе две реализации разошлись бы
# молча.
#
# Опции:
#   --action check|sync   check (по умолчанию) — только отчёт; sync — создать или
#                         пересобрать файл
#   --env dev|prod|all    среда; all (по умолчанию) — обе среды по очереди
#   --force               разрешить пересборку существующего файла (сначала .bak)
#   --help                эта справка

set -euo pipefail

MARS_SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck source=common.sh
. "$MARS_SCRIPT_DIR/common.sh"

action="check"
environment="all"
force="no"
action_set="no"
environment_set="no"

while [ $# -gt 0 ]; do
    case "$1" in
        --action)
            action="$2"
            action_set="yes"
            shift 2
            ;;
        --env)
            environment="$2"
            environment_set="yes"
            shift 2
            ;;
        --force)
            force="yes"
            shift
            ;;
        --help)
            mars_help "$0"
            exit 0
            ;;
        *)
            fail "Неизвестная опция: $1"
            ;;
    esac
done

# Оболочка проверяет значения до диалога, поэтому приведение регистра идёт
# раньше проверок: `--env Dev` не должен уходить в Python как есть (его choices
# регистрозависимы), но и не должен падать только из-за регистра.
action="$(printf '%s' "$action" | tr '[:upper:]' '[:lower:]')"
environment="$(printf '%s' "$environment" | tr '[:upper:]' '[:lower:]')"

case "$action" in
    check|sync) ;;
    *) fail "Неизвестное действие: $action. Допустимо: check, sync." ;;
esac

case "$environment" in
    dev|prod|all) ;;
    *) fail "Неизвестная среда: $environment. Допустимо: dev, prod, all." ;;
esac

cd "$(mars_root_or_die "$MARS_SCRIPT_DIR")"

python="$(python_cmd)"

# Действие и среда спрашиваются только когда не заданы явно: скрипт зовут из CI и
# из конвейера, и диалог ждал бы там нажатия клавиши вечно.
if [ "$action_set" = "no" ] && mars_is_interactive; then
    action="$(mars_read_choice "Действие с файлами окружения" "Check" no \
        "Check|Только проверить .env по шаблону" \
        "Sync|Создать/пересобрать .env с сохранением значений")"
fi

if [ "$environment_set" = "no" ] && mars_is_interactive; then
    environment="$(mars_read_choice "Окружение" "all" no \
        "dev|.env.development" \
        "prod|.env.production" \
        "all|Оба окружения")"
fi

case "$action" in
    Check|check) action="check" ;;
    Sync|sync) action="sync" ;;
    *) fail "Неизвестное действие: $action. Допустимо: check, sync." ;;
esac

if [ "$environment" = "all" ]; then
    environments="dev prod"
else
    environments="$environment"
fi

# env_file печатает имя реального файла среды.
env_file() {
    case "$1" in
        dev) printf '%s' '.env.development' ;;
        *) printf '%s' '.env.production' ;;
    esac
}

# env_template печатает имя шаблона среды: preflight проверяет его до записи.
env_template() {
    case "$1" in
        dev) printf '%s' '.env.development.example' ;;
        *) printf '%s' '.env.production.example' ;;
    esac
}

if [ "$action" = "check" ]; then
    # Неинтерактивно шаблоны сверяет ОДИН агрегирующий вызов: код `--env all`
    # включает и расхождение шаблонов, поэтому суммарный сигнал, обещанный
    # README, действительно существует. Пофайловый цикл оставлен только
    # интерактивному пути: он ведёт диалоги, а итоговый код всё равно берётся
    # из одного агрегирующего вызова после них.
    if ! mars_is_interactive; then
        if "$python" scripts/env_sync.py check --root . --env "$environment"; then
            exit 0
        else
            exit $?
        fi
    fi

    status=0
    dev_status=0
    prod_status=0

    # Сначала отчёт по всем средам: он нужен только чтобы решить, что
    # спрашивать. Отчёт по одной среде не включает расхождение шаблонов и на
    # итог не влияет.
    for item in $environments; do
        item_status=0

        # `if !` обязателен: при set -e голый ненулевой код оборвал бы цикл до
        # разбора остальных сред.
        if ! "$python" scripts/env_sync.py check --root . --env "$item"; then
            item_status=1
        fi

        case "$item" in
            dev) dev_status="$item_status" ;;
            *) prod_status="$item_status" ;;
        esac
    done

    # Шаблоны проверяются до любого диалога и до любой записи. Для all нужны
    # оба: иначе отсутствующий prod-шаблон обнаружился бы после пересборки dev.
    templates_present="yes"

    for item in $environments; do
        if [ ! -f "$(env_template "$item")" ]; then
            templates_present="no"
        fi
    done

    if [ "$templates_present" = "no" ]; then
        note "Шаблон отсутствует: создание и пересборка отменены, файлы не тронуты."
        status=1
    else
        sync_failed="no"

        for item in $environments; do
            case "$item" in
                dev) item_status="$dev_status" ;;
                *) item_status="$prod_status" ;;
            esac

            if [ "$item_status" -eq 0 ]; then
                continue
            fi

            file="$(env_file "$item")"

            if [ -f "$file" ]; then
                if mars_confirm \
                    "Пересоздать $file с сохранением значений?" \
                    "no" \
                    "Будет сделан .bak; значения сохранятся."; then
                    if ! "$python" scripts/env_sync.py sync --root . --env "$item" --force; then
                        sync_failed="yes"
                    fi
                fi
            else
                if mars_confirm "Создать $file из шаблона?" "yes" ""; then
                    if ! "$python" scripts/env_sync.py sync --root . --env "$item"; then
                        sync_failed="yes"
                    fi
                fi
            fi
        done

        if [ "$sync_failed" = "yes" ]; then
            status=1
        else
            # Успешная пересборка снимает прежний «сломанный» статус: код
            # берётся из повторного агрегирующего вызова, а не из отчёта до
            # исправления. Отказ пользователя оставляет расхождение, и
            # повторная проверка честно вернёт 1.
            if "$python" scripts/env_sync.py check --root . --env "$environment"; then
                status=0
            else
                status=1
            fi
        fi
    fi

    exit "$status"
fi

# Preflight для sync: при отсутствии шаблона цикл записи не начинается вовсе,
# поэтому `--env all` не оставит dev пересобранным без prod.
templates_present="yes"

for item in $environments; do
    if [ ! -f "$(env_template "$item")" ]; then
        templates_present="no"
    fi
done

if [ "$templates_present" = "no" ]; then
    fail "Шаблон отсутствует: окружение $environment не будет изменено."
fi

# Preflight перезаписи до первой записи: для all создание отсутствующего dev не
# должно начаться, если существующий prod всё равно требует подтверждения.
# Иначе `--env all` оставлял бы частичный результат.
existing=""

for item in $environments; do
    if [ -f "$(env_file "$item")" ]; then
        existing="$existing $item"
    fi
done

force_flag=""

if [ -n "$existing" ] && [ "$force" = "no" ]; then
    if ! mars_is_interactive; then
        names=""

        for item in $existing; do
            names="$names $(env_file "$item")"
        done

        fail "Файлы окружения уже существуют:$names. Передайте --force, чтобы пересобрать их с сохранением значений: без этого env-sync не трогает секреты в CI и в конвейере."
    fi

    for item in $existing; do
        file="$(env_file "$item")"

        if ! mars_confirm \
            "Пересобрать $file?" \
            "no" \
            "Будет сделан .bak; значения сохранятся, комментарии и порядок строк возьмутся из шаблона."; then
            note "Пересборка отменена: файлы не тронуты."
            exit 1
        fi
    done

    force_flag="--force"
elif [ "$force" = "yes" ]; then
    force_flag="--force"
fi

# Один вызов генератора на весь набор: он сам атомарно проверяет все среды до
# записи, а обёртка больше не создаёт файлы по одному.
# force_flag намеренно без кавычек: пустая строка должна исчезнуть из
# аргументов, а не стать пустым аргументом.
# shellcheck disable=SC2086
if ! "$python" scripts/env_sync.py sync --root . --env "$environment" $force_flag; then
    fail "env-sync sync завершился с ошибкой."
fi
