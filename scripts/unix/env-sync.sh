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
# sync создаёт отсутствующий файл из шаблона. Существующий файл он пересобирает
# построчно по шаблону: комментарии, пустые строки и порядок ключей (а значит, и
# номера строк) остаются шаблонными, а значения берутся из реального файла.
# Ключи, которых в шаблоне нет, сохраняются и дописываются в конец под отдельным
# заголовком. Перед заменой делается <файл>.bak, запись идёт через временный файл
# и атомарную подмену.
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
    action="$(mars_read_choice "Действие с файлами окружения" "Check" no 'Check' 'Sync')"
fi

if [ "$environment_set" = "no" ] && mars_is_interactive; then
    environment="$(mars_read_choice "Окружение" "all" no 'dev' 'prod' 'all')"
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
    status=0
    dev_status=0
    prod_status=0

    # Сначала отчёт по всем средам. Код Python-check пофайловый: 0 значит «этот
    # файл в порядке», а не «шаблоны сошлись».
    for item in $environments; do
        item_status=0

        # `if !` обязателен: при set -e голый ненулевой код оборвал бы цикл до
        # разбора остальных сред.
        if ! "$python" scripts/env_sync.py check --root . --env "$item"; then
            item_status=1
            status=1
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

    if mars_is_interactive; then
        if [ "$templates_present" = "no" ]; then
            note "Шаблон отсутствует: создание и пересборка отменены, файлы не тронуты."
            status=1
        else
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
                            status=1
                        fi
                    fi
                else
                    if mars_confirm "Создать $file из шаблона?" "yes" ""; then
                        if ! "$python" scripts/env_sync.py sync --root . --env "$item"; then
                            status=1
                        fi
                    fi
                fi
            done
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

for item in $environments; do
    file="$(env_file "$item")"
    force_flag=""

    if [ -f "$file" ] && [ "$force" = "no" ]; then
        if ! mars_is_interactive; then
            fail "Файл $file уже существует. Передайте --force, чтобы пересобрать его с сохранением значений: без этого env-sync не трогает секреты в CI и в конвейере."
        fi

        if ! mars_confirm \
            "Пересобрать $file?" \
            "no" \
            "Будет сделан .bak; значения сохранятся, комментарии и порядок строк возьмутся из шаблона."; then
            continue
        fi

        force_flag="--force"
    elif [ "$force" = "yes" ]; then
        force_flag="--force"
    fi

    # force_flag намеренно без кавычек: пустая строка должна исчезнуть из
    # аргументов, а не стать пустым аргументом.
    # shellcheck disable=SC2086
    if ! "$python" scripts/env_sync.py sync --root . --env "$item" $force_flag; then
        fail "env-sync sync завершился с ошибкой."
    fi
done
