# Общие помощники скриптов scripts/unix.
#
# Файл только подключается (source). `set -euo pipefail` здесь намеренно НЕ
# задаётся: каждый скрипт включает его сам, а common.sh, подключённый к
# существующей оболочке, не должен молча менять её настройки.
#
# Общее у всех скриптов одно: корень ищется вверх по дереву от каталога
# скрипта, а не берётся из текущего каталога. Скрипты зовут и из корня, и из
# Makefile, и из произвольного места, а путь, зашитый в скрипт, сломался бы
# при первом же клоне у другого человека.
#
# Требования к bash — 3.2 (то, что стоит в macOS по умолчанию): нет
# ассоциативных массивов, нет ${var,,}, нет mapfile и нет `wait -n`.
#
# Источник правды по составу репозитория — сам репозиторий: тестовые проекты
# берутся из каталога tests/, образы для публикации — из матрицы
# release-microservices.yml. Второй список в скрипте разошёлся бы с первым
# при первом же добавлении сервиса, и разошёлся бы молча.

# --- Цвета -----------------------------------------------------------------
# Цвета выключаются без терминала и по NO_COLOR: иначе escape-последовательности
# попадают в лог CI и в перенаправленный вывод.

if [ -t 1 ] && [ -z "${NO_COLOR:-}" ]; then
    C_RESET=$'\033[0m'
    C_STEP=$'\033[36m'
    C_INFO=$'\033[90m'
    C_OK=$'\033[32m'
    C_NOTE=$'\033[33m'
    C_FAIL=$'\033[31m'
else
    C_RESET=""
    C_STEP=""
    C_INFO=""
    C_OK=""
    C_NOTE=""
    C_FAIL=""
fi

step() {
    printf '\n%s==> %s%s\n' "$C_STEP" "$1" "$C_RESET"
}

info() {
    printf '    %s%s%s\n' "$C_INFO" "$1" "$C_RESET"
}

ok() {
    printf '    %s%s%s\n' "$C_OK" "$1" "$C_RESET"
}

note() {
    printf '    %s! %s%s\n' "$C_NOTE" "$1" "$C_RESET"
}

# fail печатает в stderr и завершает скрипт. Именно fail, а не `echo` + `return`:
# сообщение должно быть и в stdout конвейера, и видно в CI.

fail() {
    printf '%s    x %s%s\n' "$C_FAIL" "$1" "$C_RESET" >&2
    exit 1
}

# mars_help печатает шапку скрипта: комментарии от второй строки до `set -euo`.
# Справка не дублируется текстом отдельно, иначе она разошлась бы ровно там,
# где пришлось бы читать.

mars_help() {
    awk 'NR > 1 && /^set -euo/ { exit } NR > 1 { sub(/^# ?/, ""); print }' "$1"
}

# --- Корень репозитория ----------------------------------------------------

mars_find_root() {
    local dir="$1"

    while [ -n "$dir" ] && [ "$dir" != "/" ]; do
        if [ -f "$dir/MARS.slnx" ]; then
            printf '%s' "$dir"
            return 0
        fi

        dir="$(dirname "$dir")"
    done

    return 1
}

mars_root_or_die() {
    local root

    if ! root="$(mars_find_root "${1:-.}")"; then
        fail "Корень репозитория не найден вверх по дереву от ${1:-.}. Ожидался файл MARS.slnx."
    fi

    printf '%s' "$root"
}

# --- Внешние команды -------------------------------------------------------

need_cmd() {
    local name="$1"
    local hint="${2:-}"

    if command -v "$name" >/dev/null 2>&1; then
        return 0
    fi

    if [ -n "$hint" ]; then
        fail "Команда '$name' не найдена в PATH. $hint"
    fi

    fail "Команда '$name' не найдена в PATH."
}

# run печатает вывод программы и возвращает её код. Отдельная функция нужна,
# чтобы не писать `|| true` в вызывающем коде: stderr программы при `set -e`
# иначе обрывает скрипт раньше, чем будет показан её код, — то есть ровно там,
# где помощь нужнее всего.

run() {
    local file="$1"
    shift

    set +e
    "$file" "$@" 2>&1
    local exit=$?
    set -e

    return "$exit"
}

# run_or_fail печатает вывод и завершает скрипт на ненулевом коде.

run_or_fail() {
    local file="$1"
    shift
    local description="$1"
    shift

    local exit=0
    run "$file" "$@" || exit=$?

    if [ "$exit" -ne 0 ]; then
        fail "$description не удалась (код $exit)."
    fi
}

# --- Состав репозитория ----------------------------------------------------

# test_projects печатает имена тестовых проектов.
#
# Источник правды — каталог tests/, а не матрица ci.yml: проект, забытый в
# матрице, выпал бы и из списка, и это было бы не видно.
#
# MARS.ClientUi.Tests исключается: это навигационные тесты клиента на
# Playwright, им нужен поднятый стенд и образ с браузерами. Локально они
# гоняются через e2e.sh, в матрицу tests в ci.yml они тоже не входят.

test_projects() {
    local directory name

    for directory in tests/*/; do
        name="$(basename "$directory")"

        case "$name" in
            *.Tests)
                if [ -f "tests/$name/$name.csproj" ] && [ "$name" != "MARS.ClientUi.Tests" ]; then
                    printf '%s\n' "$name"
                fi
                ;;
        esac
    done | sort
}

resolve_test_project() {
    local name="$1"
    local available

    available="$(test_projects)"

    if printf '%s\n' "$available" | grep -qx -- "$name"; then
        printf '%s' "$name"
        return 0
    fi

    # printf без кавычек: список имён нужен через пробел, а не как один аргумент.
    fail "Нет такого тестового проекта: $name. Доступны: $(printf '%s ' $available)(MARS.ClientUi.Tests гоняет e2e.sh — ему нужен стенд)."
}

# resolve_project_file ищет .csproj по имени каталога в src/ и tests/.
#
# Службы в src/ и тесты в tests/ называются одинаково (MARS.Gateway и
# MARS.Gateway.Tests), поэтому достаточно совпадения по имени каталога. Путь
# принимается и явно — на случай нестандартного расположения.

resolve_project_file() {
    local name="$1"

    case "$name" in
        *.csproj)
            if [ -f "$name" ]; then
                printf '%s' "$name"
                return 0
            fi

            fail "Файл проекта не найден: $name"
            ;;
    esac

    if [ -f "src/$name/$name.csproj" ]; then
        printf '%s' "src/$name/$name.csproj"
        return 0
    fi

    if [ -f "tests/$name/$name.csproj" ]; then
        printf '%s' "tests/$name/$name.csproj"
        return 0
    fi

    fail "Проект '$name' не найден. Ожидался src/$name/$name.csproj. Имя указывается без пути и без .csproj."
}

# release_services печатает матрицу публикации как `service<TAB>project<TAB>dockerfile`.
#
# Список намеренно не зашит в скрипт. Матрица workflow — единственное место,
# где решено, какие образы публикуются: состав совпадает с набором сервисов
# с build в docker-compose.yml, включая videos365. Зашитый список однажды
# опубликовал бы лишний образ или, что хуже, промолчал бы про забытый.
#
# awk, а не grep: строка матрицы — это три поля подряд, и собирать их по
# одному ключу значило бы разбирать YAML.

release_services() {
    awk '
        /^[[:space:]]*-[[:space:]]*service:[[:space:]]*/ {
            if (service != "") {
                print service "\t" project "\t" dockerfile
            }
            service = $3
            project = ""
            dockerfile = "Dockerfile"
            next
        }
        /^[[:space:]]+project:[[:space:]]*/ && service != "" {
            project = $2
            next
        }
        /^[[:space:]]+dockerfile:[[:space:]]*/ && service != "" {
            dockerfile = $2
            next
        }
        END {
            if (service != "") {
                print service "\t" project "\t" dockerfile
            }
        }
    ' .github/workflows/release-microservices.yml
}

# show_release_services печатает матрицу человекочитаемо.

show_release_services() {
    local service project dockerfile

    release_services | while IFS=$'\t' read -r service project dockerfile; do
        [ -n "$project" ] || fail "Строка матрицы '$service' не объявляет project."

        printf '    %-16s %-24s %s\n' "$service" "$project" "$dockerfile"
    done
}

# select_release_services отбирает строки по именам сервисов. Пустой список
# означает «все сервисы»: перечислять 15 имён руками — источник опечаток.

select_release_services() {
    local wanted="$*"
    local all
    local service

    all="$(release_services)"

    if [ -z "$wanted" ]; then
        printf '%s\n' "$all"
        return 0
    fi

    for service in $wanted; do
        if ! printf '%s\n' "$all" | cut -f1 | grep -qx -- "$service"; then
            fail "В матрице публикации нет сервиса: $service. Доступны: $(printf '%s\n' "$all" | cut -f1 | tr '\n' ' ')"
        fi
    done

    printf '%s\n' "$all" | awk -F'\t' -v wanted="$wanted" '
        BEGIN { count = split(wanted, names, " ") }
        {
            for (i = 1; i <= count; i++) {
                if ($1 == names[i]) { print; break }
            }
        }
    '
}

# --- Инфраструктура --------------------------------------------------------

# compose_args печатает аргументы `docker compose --env-file … -f …` для одного
# режима стенда: local, dev, e2e или release.
#
# Режим — именованный, а не набор независимых переключателей: файл окружения и
# compose-файл выбираются одним значением. Это не совпадение: в
# docker-compose.dev.yml стоит ASPNETCORE_ENVIRONMENT=Development (сервисы читают
# appsettings.Development.json), а в docker-compose.yml — Production. Секреты среды
# обязаны соответствовать той же среде, поэтому отдельного переключателя профиля
# здесь нет: разъехаться могут только два переключателя подряд, а он один.
#
# --env-file обязателен: compose сам читает дефолтный .env, которого в репозитории
# больше нет, молча взял бы значения по умолчанию из ${ПЕРЕМЕННАЯ:-} и поднял стенд
# на пустых паролях.
#
# Каждый режим — ровно один -f: entrypoint подключает базу через include, поэтому
# цепочка оверрайдов не может разъехаться. Прямой `docker compose up` берёт только
# базу и dev-сборку (dotnet run) молча не включает.

compose_args() {
    case "${1:-local}" in
        dev)
            printf '%s' "--env-file .env.development -f docker-compose.dev.yml"
            ;;
        e2e)
            printf '%s' "--env-file .env.production -f docker-compose.e2e.yml"
            ;;
        release)
            printf '%s' "--env-file .env.production -f docker-compose.release.yml"
            ;;
        *)
            printf '%s' "--env-file .env.production -f docker-compose.yml"
            ;;
    esac
}

# compose_container_ps печатает контейнеры проекта в заданном формате compose.
# Вызывающие просят «сервис=ID» (снимок до волны), «сервис=ID=состояние» (опрос)
# или «сервис=состояние» (диагностика ошибки волны). `-a` обязателен: без него
# ps показывает только работающие контейнеры, а перезапускающийся в это
# состояние не попадает.
compose_container_ps() {
    local mode="$1" format="$2"

    # shellcheck disable=SC2046
    docker compose $(compose_args "$mode") ps -a --format "$format" 2>/dev/null
}

# count_of service "a=1 b=2" печатает счётчик сервиса (0, если его нет).
# Bash 3.2 не умеет ассоциативных массивов, а счётчик наблюдений нужен по сервису.
count_of() {
    local name="$1" list="$2" pair

    for pair in $list; do
        if [ "${pair%%=*}" = "$name" ]; then
            printf '%s' "${pair#*=}"
            return 0
        fi
    done

    printf '0'
}

# compose_up_and_wait выполняет одну волну `up --wait` и снимает ожидание, если
# сервис ушёл в цикл перезапуска.
#
# `docker compose up -d --wait` считает готовым только здоровый контейнер.
# Контейнер с `restart: unless-stopped`, падающий при старте (например, образ
# собран без нужной сборки и процесс выходит с 139), готовым не станет никогда:
# `up --wait` молча ждёт весь --wait-timeout и падает общим «timed out» — без
# имени сервиса и без причины, а пользователь всё это время думает, что стенд
# поднимается.
#
# Поэтому ожидание не отдаётся целиком compose: он уходит в фон, а скрипт раз в
# пару секунд спрашивает `ps -a --format '{{.Service}}={{.ID}}={{.State}}'`.
# `-a` обязателен: без него ps показывает только работающие контейнеры, а
# перезапускающийся в это состояние не попадает (проверено на живом краш-лупе:
# без -a вывод пуст при коде 0).
#
# Два условия отсекают ложные срабатывания:
#   * сервис считается упавшим, только если его ID отличается от снимка до
#     волны — старый контейнер в restarting не виноват в падении новой волны;
#   * состояние должно наблюдаться два опроса подряд — одиночный перезапуск
#     (например, OOM на первом старте) не должен валить волну.
#
# Сравнение идёт только с сервисами текущей волны: контейнер, сломанный на
# прошлой волне, не должен валить каждую следующую.
compose_up_and_wait() {
    local mode="$1" wait_timeout="$2" label="$3" chunk="$4"
    local remove_orphans="${5:-}"
    local extra="" logs="" bad="" shown="" baseline="" baseline_ok="" pending=""
    local snapshot="" next="" fallen="" service="" entry="" state="" current_id="" baseline_id=""
    local states="" detail=""
    local count=0 waited=0 status=0 waiter

    if [ -n "$remove_orphans" ]; then
        extra="--remove-orphans"
    fi

    # В волне приложения chunk приходит с ведущим пробелом: в сообщении он не
    # нужен, а запятые читаются лучше пробелов.
    shown="$(printf '%s' "$chunk" | sed -e 's/^[[:space:]]*//' -e 's/[[:space:]][[:space:]]*/, /g')"

    # Снимок до `up`. Неудачный запрос оставляет baseline пустым, и тогда
    # сравнивается только состояние — как до появления снимка.
    if baseline="$(compose_container_ps "$mode" '{{.Service}}={{.ID}}')"; then
        baseline_ok="1"
    else
        baseline=""
    fi

    # shellcheck disable=SC2046
    docker compose $(compose_args "$mode") up -d --wait --wait-timeout "$wait_timeout" $extra $chunk &
    waiter=$!

    while kill -0 "$waiter" 2>/dev/null; do
        sleep 2

        # Процесс мог завершиться за время sleep — тогда опрос уже не нужен.
        kill -0 "$waiter" 2>/dev/null || break

        snapshot="$(compose_container_ps "$mode" '{{.Service}}={{.ID}}={{.State}}')" || snapshot=""
        next=""
        fallen=""

        for service in $chunk; do
            entry="$(printf '%s\n' "$snapshot" | grep -m1 "^$service=")" || entry=""
            state=""
            current_id=""

            if [ -n "$entry" ]; then
                current_id="$(printf '%s' "$entry" | cut -d= -f2)"
                state="$(printf '%s' "$entry" | cut -d= -f3)"
            fi

            state="$(printf '%s' "$state" | tr '[:upper:]' '[:lower:]')"

            if [ "$state" != "restarting" ]; then
                continue
            fi

            if [ -n "$baseline_ok" ]; then
                baseline_id="$(printf '%s\n' "$baseline" | grep -m1 "^$service=")" || baseline_id=""

                if [ -n "$baseline_id" ]; then
                    baseline_id="${baseline_id#*=}"

                    # Тот же ID, что до волны, — старый контейнер, ещё не
                    # пересозданный: ждать его в этой волне бессмысленно, но и
                    # винить волну не в чем.
                    if [ "$baseline_id" = "$current_id" ]; then
                        continue
                    fi
                fi
            fi

            # Одиночный перезапуск не авария: рвём ожидание на втором
            # наблюдении подряд, а не на первом.
            count="$(count_of "$service" "$pending")"
            count=$((count + 1))
            next="$next $service=$count"

            if [ "$count" -ge 2 ]; then
                fallen="$fallen $service"
            fi
        done

        pending="$next"

        [ -n "$fallen" ] || continue

        bad="$(printf '%s' "$fallen" | sed -e 's/^[[:space:]]*//' -e 's/[[:space:]][[:space:]]*/ /g')"

        # shellcheck disable=SC2046
        logs="$(docker compose $(compose_args "$mode") logs --tail 40 --no-color $bad 2>/dev/null)" || logs=""

        # Лог печатается ДО ожидания завершения: зависший compose не должен
        # прятать диагностику, ради которой всё и делалось.
        printf '\n%sПоследние строки лога (%s):%s\n' "$C_INFO" "$bad" "$C_RESET" >&2

        if [ -n "$logs" ]; then
            printf '%s\n' "$logs" >&2
        else
            printf '    лог получить не удалось\n' >&2
        fi

        kill "$waiter" 2>/dev/null || true

        # SIGTERM может не сработать (compose ждёт свой таймаут): не висим
        # бесконечно, через ~5 с добиваем.
        waited=0

        while kill -0 "$waiter" 2>/dev/null && [ "$waited" -lt 5 ]; do
            sleep 1
            waited=$((waited + 1))
        done

        if kill -0 "$waiter" 2>/dev/null; then
            kill -9 "$waiter" 2>/dev/null || true
        fi

        wait "$waiter" 2>/dev/null || true

        fail "docker compose up ($label; сервисы: $shown) прерван: контейнер ушёл в цикл перезапуска — $bad. Это цикл перезапуска, а не таймаут готовности: такой контейнер не станет готовым никогда. Смотрите: docker compose $(compose_args "$mode") logs --tail 40 $bad; docker ps -a"
    done

    wait "$waiter" || status=$?

    if [ "$status" -ne 0 ]; then
        # Состояния — как в PowerShell: имя сервиса без причины («завершился с
        # ошибкой») ничего не говорит, а `exited`/`restarting` объясняют, куда
        # смотреть. Неудачный запрос диагностики просто оставляет состояние
        # пустым и не мешает самому сообщению.
        states="$(compose_container_ps "$mode" '{{.Service}}={{.State}}')" || states=""
        detail=""

        for service in $chunk; do
            entry="$(printf '%s\n' "$states" | grep -m1 "^$service=")" || entry=""
            [ -n "$entry" ] || continue
            detail="${detail:+$detail; }$entry"
        done

        if [ -n "$detail" ]; then
            fail "docker compose up ($label; сервисы: $shown) завершился с ошибкой (код $status). Состояние контейнеров: $detail. Смотрите логи: docker compose $(compose_args "$mode") logs --tail 40 <service>; docker ps -a"
        fi

        fail "docker compose up ($label; сервисы: $shown) завершился с ошибкой (код $status). Смотрите логи: docker compose $(compose_args "$mode") logs --tail 40 <service>; docker ps -a"
    fi
}

compose_up_wave() {
    local mode="$1" wait_timeout="$2" wave="$3" chunk="$4" dry_run="$5"

    info "Волна $wave:$chunk"

    if [ "$dry_run" = "1" ]; then
        printf 'docker compose %s up -d --wait --wait-timeout %s%s\n' "$(compose_args "$mode")" "$wait_timeout" "$chunk"
    else
        compose_up_and_wait "$mode" "$wait_timeout" "волна $wave" "$chunk"
    fi
}

# Связка «роль Postgres : ключ пароля в файле окружения». `01-databases.sh`
# создаёт роли только на пустом томе, поэтому смена `MARS_<SERVICE>_PASSWORD`
# оставляет у роли старый пароль и валит сервис на 28P01. Сверка ниже это чинит.
MARS_DB_ROLE_PASSWORDS="mars_twitch:MARS_TWITCH_PASSWORD mars_waifu:MARS_WAIFU_PASSWORD mars_chat:MARS_CHAT_PASSWORD mars_media:MARS_MEDIA_PASSWORD mars_scoreboard:MARS_SCOREBOARD_PASSWORD mars_mediastorage:MARS_MEDIASTORAGE_PASSWORD mars_shikimori:MARS_SHIKIMORI_PASSWORD mars_settings:MARS_SETTINGS_PASSWORD mars_steam:MARS_STEAM_PASSWORD mars_commands:MARS_COMMANDS_PASSWORD mars_admin:MARS_ADMIN_PASSWORD mars_alerts:MARS_ALERTS_PASSWORD mars_videos365:MARS_VIDEOS365_PASSWORD"

# sync_database_passwords приводит пароли сервисных ролей к файлу окружения.
#
# Идемпотентные ALTER ROLE от суперпользователя; SQL идёт в psql через stdin, а
# не в аргументах процесса, чтобы пароли не попадали в список аргументов и логи.
# MARS_COMPOSE_DRY_RUN=1 печатает только факт сверки, без значений.
sync_database_passwords() {
    local mode="$1" env_file="$2"

    if [ ! -f "$env_file" ]; then
        note "Файл $env_file не найден — сверка паролей сервисных ролей пропущена."
        return 0
    fi

    local super_user super_pass
    super_user="$(env_value "$env_file" POSTGRES_USER)"
    [ -n "$super_user" ] || super_user="mars"
    # Пустой POSTGRES_PASSWORD в шаблоне означает дефолт compose (`:-mars`).
    super_pass="$(env_value "$env_file" POSTGRES_PASSWORD)"
    [ -n "$super_pass" ] || super_pass="mars"

    local sql="" pair role key value escaped
    for pair in $MARS_DB_ROLE_PASSWORDS; do
        role="${pair%%:*}"
        key="${pair#*:}"
        value="$(env_value "$env_file" "$key")"
        [ -n "$value" ] || continue
        escaped="$(printf '%s' "$value" | sed "s/'/''/g")"
        sql="${sql}ALTER ROLE \"$role\" PASSWORD '$escaped';"$'\n'
    done

    if [ -z "$sql" ]; then
        return 0
    fi

    if [ "${MARS_COMPOSE_DRY_RUN:-}" = "1" ]; then
        info "Сверка паролей сервисных ролей Postgres (dry-run) по $env_file."
        return 0
    fi

    # shellcheck disable=SC2046
    printf '%s' "$sql" | docker compose $(compose_args "$mode") exec -T -e "PGPASSWORD=$super_pass" postgres psql -U "$super_user" -d postgres -v ON_ERROR_STOP=1 -q -f -

    ok "Пароли сервисных ролей Postgres сверены с $env_file."
}

# compose_up_in_waves поднимает стенд волнами, а не одним `up` сразу.
#
# При одновременном старте все сервисы наперегонки резолвят имена (`postgres`,
# `rabbitmq`, ...) через встроенный DNS Docker (127.0.0.11). На свежесозданной
# сети он на короткое время отдаёт EAI_AGAIN, а мигратор делает лишь несколько
# быстрых попыток и падает с `Resource temporarily unavailable`. Волновой старт
# снижает burst: сначала инфраструктура и фоновые сервисы (--remove-orphans
# только здесь), затем приложение порциями по $wave_size.
#
# Порядок волн детерминирован порядком `docker compose config --services`; для
# тестов список можно подменить переменной MARS_COMPOSE_SERVICES (пробелы или
# запятые), чтобы не требовать Docker. MARS_COMPOSE_DRY_RUN=1 печатает команды
# вместо выполнения.
#
# Каждая волна идёт через compose_up_and_wait, а не одним блокирующим
# `up --wait`: сервис, ушедший в цикл перезапуска, не станет готовым никогда, и
# без собственного опроса стенд висел бы весь таймаут, а падал бы безымянным
# «завершился с ошибкой».
compose_up_in_waves() {
    local mode="${1:-release}"
    local wait_timeout="${2:-900}"
    local wave_size="${3:-4}"
    local env_file="${4:-}"
    local dry_run="${MARS_COMPOSE_DRY_RUN:-}"

    local all_services
    if [ -n "${MARS_COMPOSE_SERVICES:-}" ]; then
        all_services="$(printf '%s' "$MARS_COMPOSE_SERVICES" | tr ',;' '  ')"
    else
        # shellcheck disable=SC2046
        all_services="$(docker compose $(compose_args "$mode") config --services)"
    fi

    local infra="$MARS_INFRA_SERVICES $MARS_INFRA_BACKGROUND_SERVICES"
    local app_services="" service
    for service in $all_services; do
        case " $infra " in
            *" $service "*) ;;
            *) app_services="$app_services $service" ;;
        esac
    done

    if [ -z "$app_services" ]; then
        fail "Не удалось определить сервисы приложения: в списке только инфраструктура."
    fi

    info "Волна 1: инфраструктура ($infra)"

    if [ "$dry_run" = "1" ]; then
        printf 'docker compose %s up -d --wait --wait-timeout %s --remove-orphans %s\n' "$(compose_args "$mode")" "$wait_timeout" "$infra"
    else
        compose_up_and_wait "$mode" "$wait_timeout" "инфраструктура" "$infra" "1"
    fi

    # Сверка паролей ролей — после Postgres, но до первого сервиса приложения:
    # иначе сервис стартует с новым паролем, роль ещё со старым, и мигратор
    # падает на 28P01.
    if [ -n "$env_file" ]; then
        sync_database_passwords "$mode" "$env_file"
    fi

    local wave=2 chunk="" count=0
    for service in $app_services; do
        chunk="$chunk $service"
        count=$((count + 1))

        if [ "$count" -ge "$wave_size" ]; then
            compose_up_wave "$mode" "$wait_timeout" "$wave" "$chunk" "$dry_run"
            wave=$((wave + 1))
            chunk=""
            count=0
        fi
    done

    if [ -n "$chunk" ]; then
        compose_up_wave "$mode" "$wait_timeout" "$wave" "$chunk" "$dry_run"
    fi
}

# MARS_INFRA_SERVICES / MARS_INFRA_BACKGROUND_SERVICES — что поднимать сервису,
# запущенному НА ХОСТЕ, если инфраструктуры нет. Значения повторяют
# Dev__InfraServices/Dev__InfraBackgroundServices из scripts/local-launch.conf: там
# их читает C#-бутстрап (DevInfrastructureStarter), а здесь — `local --run`.
# Расхождение ловит тест, а не глаз.
#
# База и брокер блокирующие: без них сервис не стартует (миграции ждут базу ~50 с
# и падают). Наблюдаемость — фоном: недоступный образ Grafana не должен срывать
# запуск сервиса.
MARS_INFRA_SERVICES="postgres rabbitmq"
MARS_INFRA_BACKGROUND_SERVICES="tempo prometheus grafana loki alloy"
MARS_INFRA_WAIT_TIMEOUT=600

# ensure_env_file создаёт файл окружения (.env.development или .env.production) из
# его шаблона, если его ещё нет.
#
# Файлы окружений в git не попадают, а compose получает нужный флагом
# --env-file. Без этого шага стенд поднимается с пустыми паролями, а
# 01-databases.sh останавливается на первой проверке — и падает не с «нет
# пароля», а с невнятным сообщением Postgres.
#
# Существующий файл не перезаписывается: в нём настоящие секреты стенда, а
# шаблон содержит пустые значения. Шаблон копируется только в отсутствие файла, и
# то по шаблону той среды, которую запускают.
#
ensure_env_file() {
    environment=".env.production"

    if [ "${1:-}" = "dev" ]; then
        environment=".env.development"
    fi

    if [ -f "$environment" ]; then
        info "$environment уже есть — не трогаю."
        return 0
    fi

    if [ ! -f "$environment.example" ]; then
        fail "Нет шаблона $environment.example, из которого можно создать $environment."
    fi

    cp "$environment.example" "$environment"
    ok "Создан $environment из шаблона. Значения в нём — стендовые, секреты в нём пустые."
}

# env_value печатает значение переменной из файла окружения первым аргументом.
#
# Файлы окружений — это строки `КЛЮЧ=значение`, и часть значений зависит от среды:
# хостовый порт Gateway у стенда разработки (6001) и боевого (7001) разный.
# Читать его отсюда, а не печатать числом в сообщении, — единственный способ не
# соврать на одном из двух стендов.
#
# Отсутствующий ключ даёт пустую строку: шаблон мог обновиться уже после того, как
# файл окружения создали, и падать из-за этого на `ps` или `logs` было бы хуже,
# чем не показать порт вовсе.

env_value() {
    local line

    # tr -d '\r' обязателен: файлы окружений в репозитории с виндовыми
    # окончаниями строк, и без него значение уехало бы вместе с возвратом каретки
    # — `MARS_PORT_GATEWAY=7001\r`, что в сообщении выглядит как порт 7001, а
    # проверкой на целое число уже не является.
    line="$(grep -m 1 "^$2=" "$1" 2>/dev/null | tr -d '\r' || true)"

    if [ -z "$line" ]; then
        return 0
    fi

    printf '%s' "${line#*=}"
}

# env_keys печатает ИМЕНА переменных файла окружения: без значений и без
# комментариев.
#
# Наружу отсюда выходят только имена: значения файла окружения — секреты стенда, а
# сверять надо набор ключей.

env_keys() {
    sed -n 's/^\([A-Za-z_][A-Za-z0-9_]*\)=.*/\1/p' "$1"
}

# test_env_file_parity сверяет набор ключей файла окружения с его шаблоном и
# печатает отсутствующие.
#
# Файл окружения в git не попадает, а шаблон обновляется вместе с кодом. Отставший
# файл не ломает compose: он пишет «variable is not set. Defaulting to a blank
# string» и поднимает стенд с ПУСТЫМ портом, а docker на пустом порту выдаёт
# случайный хост-порт. Снаружи это выглядит как работающий стенд — и именно так
#
# Проверка стоит ДО compose и печатает имена отсутствующих ключей, а не значения:
# значения — секреты стенда, и их место в файле владельца.

test_env_file_parity() {
    local file="$1"
    local template="$2"
    local key
    local missing=""

    while IFS= read -r key; do
        if [ -n "$key" ] && ! grep -q "^$key=" "$file"; then
            missing="$missing $key"
        fi
    done < <(env_keys "$template")

    if [ -n "$missing" ]; then
        note "$file отстал от $template: нет ключей —$missing."
        note "На пустой переменной compose не падает: он поднимает стенд со случайным хост-портом. Перенесите ключи из шаблона."
    fi
}

# dotnet_tool_restore восстанавливает локальные инструменты репозитория.
#
# reportgenerator и csharpier лежат в .config/dotnet-tools.json, а не в
# системном наборе. На свежей клоне `dotnet csharpier` не найдётся, и скрипт
# падал бы на «инструмент не установлен» вместо сути дела.

dotnet_tool_restore() {
    run_or_fail dotnet "Восстановление локальных инструментов (dotnet tool restore)" \
        tool restore
}

# python_cmd печатает имя команды Python: python3 в linux, python в venv.

# mars_buildable_services печатает по одному сервису compose с build-контекстом.
# Список берётся из `docker compose config --format json`: compose сам знает,
# какие службы собираются, а какие тянутся готовым образом (postgres, rabbitmq
# и прочая инфраструктура). Параметры — аргументы compose (-f …).
mars_buildable_services() {
    local py
    py="$(python_cmd)"

    docker compose "$@" config --format json |
        "$py" -c 'import json,sys
data = json.load(sys.stdin)
names = [n for n, s in (data.get("services") or {}).items() if isinstance(s, dict) and "build" in s]
print("\n".join(names))'
}

python_cmd() {
    if command -v python3 >/dev/null 2>&1; then
        printf 'python3'
        return 0
    fi

    if command -v python >/dev/null 2>&1; then
        printf 'python'
        return 0
    fi

    fail "Не найден ни python3, ни python. Ими запускаются .github/scripts/coverage-gate.py и coverage-gaps.py — гейт покрытия без них не проверяется."
}

# git_owner печатает владельца репозитория из origin для имени образа
# ghcr.io/<owner>/mars-<service>.
#
# Поддерживаются обе формы: https://github.com/<owner>/<repo> и
# git@github.com:<owner>/<repo>.git. Владелец — предпоследний сегмент URL, а не
# имя репозитория: жадный `s,.*[:/],,` вырезал всё до последнего слэша и отдавал
# `mars` вместо `rxdcodx`, поэтому образы уезжали не в тот namespace. Регистр
# приводится к нижнему: так workflow публикует пакеты.

git_owner() {
    local url

    url="$(git remote get-url origin 2>/dev/null || true)"

    if [ -z "$url" ]; then
        return 0
    fi

    url="${url%.git}"
    url="${url%/}"

    # awk, а не sed: владелец — предпоследний сегмент, и для https://, и для
    # scp-подобного git@host:owner/repo.
    printf '%s' "$url" | awk -F'[/:]' '{ if (NF >= 2) print $(NF - 1) }' |
        tr '[:upper:]' '[:lower:]'
}

# --- Поиск по файлам -------------------------------------------------------

# Каталоги, которые не обходятся никогда: там копии исходников и артефакты, а
# совпадение в них ничего не значит. Исключение задаётся через prune, а не
# пост-фильтром: обход node_modules и .git дороже самой проверки.
#
# Список разделён пробелами и разворачивается в предикаты по одному на имя:
# после `-o` find ждёт новый предикат, а не голое слово, и запись вида
# `-name .git -o obj` заканчивается ошибкой «paths must precede expression».
MARS_SKIP_DIR='.git .opencode .mimocode .vs .vscode .idea .yarn obj bin node_modules TestResults coverage-local coverage-report graphify-out dist ui-dist secrets publish'

# search_files печатает подходящие файлы относительно $1 (корень поиска) по
# списку шаблонов $2 (`*.cs`, `Dockerfile`).

search_files() {
    local root="$1"
    shift

    local expression=()
    local skip=()
    local pattern

    for pattern in $MARS_SKIP_DIR; do
        skip+=(-name "$pattern" -o)
    done

    unset "skip[$((${#skip[@]} - 1))]"

    for pattern in "$@"; do
        expression+=(-name "$pattern" -o)
    done

    # Хвост «-o» снимается: после него условие кончается, и find ругается.
    unset "expression[$((${#expression[@]} - 1))]"

    # -type d перед -prune обязателен: иначе prune применялся бы к файлам.
    # Символические ссылки find по умолчанию не разворачивает, поэтому цикла
    # по ним не возникает.
    find "$root" \
        -type d \( "${skip[@]}" \) -prune -o \
        -type f \( "${expression[@]}" \) -print 2>/dev/null
}

# --- Интерактивный ввод ----------------------------------------------------
#
# Основной диалог рисует scripts/mars_prompt.py — одна реализация на обе
# платформы, как local_launch.py: две копии меню разошлись бы молча, а ловить
# это пришлось бы уже на чужой машине. Здесь поиск Python, временный файл
# результата и запасное нумерованное меню, если Python недоступен.
#
# Запасное меню печатает варианты в stderr, а выбранное значение — в stdout.
# Отмена в выборе или тексте (Esc/Ctrl-C), а в нумерованном меню ещё и Ctrl-D,
# завершает скрипт ненулевым кодом, а отмена подтверждения — это ответ «нет»:
# скрипт идёт по отрицательной ветке.

# mars_is_interactive: 0, если stdin — терминал и MARS_NONINTERACTIVE не
# выключает диалог.
#
# Проверка стоит до любого read и до запуска Python. В CI и в конвейере stdin —
# не терминал, и диалог ждал бы нажатия клавиши вечно; MARS_NONINTERACTIVE
# выключает его и при живом терминале, например в тестах.
#
# Диалог выключает любое непустое значение, кроме 0/false/no (регистр не важен);
# пустое и эти три «ложных» считаются «не задано»: их выставляет окружение CI, и
# выключенный ими диалог молча брал бы значение по умолчанию.

mars_noninteractive_env() {
    local value="${MARS_NONINTERACTIVE:-}"

    # Пробелы по краям обрезаются так же, как в Python и PowerShell: их
    # `strip()`/`Trim()` делают « 0 » и « false » незаданным значением. Иначе
    # bash выключил бы диалог там, где две другие платформы его оставляют.
    while [ "${value#[[:space:]]}" != "$value" ]; do
        value="${value#[[:space:]]}"
    done

    while [ "${value%[[:space:]]}" != "$value" ]; do
        value="${value%[[:space:]]}"
    done

    case "$(printf '%s' "$value" | tr '[:upper:]' '[:lower:]')" in
        '' | 0 | false | no)
            return 1
            ;;
        *)
            return 0
            ;;
    esac
}

mars_is_interactive() {
    if mars_noninteractive_env; then
        return 1
    fi

    if [ -t 0 ]; then
        return 0
    fi

    return 1
}

# mars_prompt_root печатает корень репозитория: scripts/unix -> scripts -> корень.
#
# Опора — MARS_SCRIPT_DIR, который каждый скрипт вычисляет от BASH_SOURCE. Если
# common.sh подключили напрямую, каталог берётся от самого файла, поэтому путь
# не зависит от текущего каталога.

mars_prompt_root() {
    local dir="${MARS_SCRIPT_DIR:-}"

    if [ -z "$dir" ]; then
        dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
    fi

    dirname "$(dirname "$dir")"
}

# mars_option_title ВАРИАНТ — заголовок варианта.
#
# Вариант задаётся как «Заголовок|Описание»: первый «|» отделяет заголовок,
# который возвращается и участвует в фильтре, от описания-подсказки. Ни
# заголовок, ни описание не должны содержать «|»; вариант без разделителя —
# это один заголовок.

mars_option_title() {
    local option="${1:-}"

    printf '%s' "${option%%|*}"
}

# mars_option_description ВАРИАНТ — описание после первого «|», иначе пусто.

mars_option_description() {
    local option="${1:-}"

    case "$option" in
        *"|"*)
            printf '%s' "${option#*|}"
            ;;
        *)
            printf ''
            ;;
    esac
}

# mars_option_prompt ВАРИАНТ — вариант для mars_prompt.py: «|» становится TAB.
#
# Генератор принимает «заголовок<TAB>описание» и возвращает только заголовок,
# поэтому описание не может стать выбранным значением.

mars_option_prompt() {
    local title=""
    local description=""
    title="$(mars_option_title "${1:-}")"
    description="$(mars_option_description "${1:-}")"

    if [ -n "$description" ]; then
        printf '%s\t%s' "$title" "$description"
    else
        printf '%s' "$title"
    fi
}

# mars_run_prompt ВЫХОД РЕЖИМ [АРГУМЕНТЫ...] запускает mars_prompt.py.
#
# Результат остаётся в файле ВЫХОД. Код 127 означает «Python не найден»:
# вызывающий в этом случае уходит в нумерованное меню. python_cmd зовётся в
# подоболочке, иначе его fail завершил бы весь скрипт вместо запасного пути.

mars_run_prompt() {
    local output="$1"
    shift

    local python=""
    python="$(python_cmd 2>/dev/null)" || python=""

    if [ -z "$python" ]; then
        return 127
    fi

    "$python" "$(mars_prompt_root)/scripts/mars_prompt.py" "$@" --output "$output"
}

# mars_read_choice_numbered — запасное меню, когда Python недоступен.
#
# Поведение то же, что у диалога: пустой ввод берёт вариант по умолчанию, а
# строка «своё значение» принимает произвольный текст. Вариант задаётся как
# «Заголовок|Описание»; в меню печатается «N. Заголовок — Описание», а
# возвращается только заголовок. Меню печатается в stderr, значение — в stdout;
# Ctrl-D (конец ввода) отменяет с кодом 130. Меню нужно только на машине без
# Python; штатный путь — mars_prompt.py.

mars_read_choice_numbered() {
    local title="${1:-}"
    local default="${2:-}"
    local allow_custom="${3:-no}"

    if [ "$#" -ge 3 ]; then
        shift 3
    else
        shift "$#"
    fi

    local -a options=("$@")
    local count="${#options[@]}"
    local index=0
    local default_index=0
    local default_title=""
    local suffix=""
    local option_title=""
    local option_description=""
    local label=""

    if [ -n "$default" ]; then
        default_title="$(mars_option_title "$default")"
    fi

    # Всё оформление идёт в stderr: stdout зарезервирован под одно выбранное
    # значение, иначе вызывающий получил бы меню вместо ответа.
    printf '\n==> %s\n' "$title" >&2

    for ((index = 0; index < count; index++)); do
        option_title="$(mars_option_title "${options[$index]}")"
        option_description="$(mars_option_description "${options[$index]}")"
        label="$option_title"

        if [ -n "$option_description" ]; then
            label="$option_title — $option_description"
        fi

        suffix=""

        if [ -n "$default_title" ] && [ "$option_title" = "$default_title" ]; then
            suffix=" (по умолчанию)"
            default_index="$index"
        fi

        printf '    %d. %s%s\n' "$((index + 1))" "$label" "$suffix" >&2
    done

    if [ "$allow_custom" = "yes" ]; then
        printf '    %d. ввести своё значение\n' "$((count + 1))" >&2
    fi

    while true; do
        local answer=""
        printf 'Выбор [%d]: ' "$((default_index + 1))" >&2

        # Конец ввода (Ctrl-D) — отмена, а не бесконечный цикл на пустом ответе.
        if ! IFS= read -r answer; then
            printf 'Отменено.\n' >&2
            return 130
        fi

        if [ -z "$answer" ]; then
            mars_option_title "${options[$default_index]}"
            return 0
        fi

        case "$answer" in
            *[!0-9]*)
                ;;
            *)
                if [ "$answer" -ge 1 ] && [ "$answer" -le "$count" ]; then
                    mars_option_title "${options[$((answer - 1))]}"
                    return 0
                fi

                if [ "$allow_custom" = "yes" ] && [ "$answer" -eq "$((count + 1))" ]; then
                    local custom=""
                    printf 'Введите значение: ' >&2

                    if ! IFS= read -r custom; then
                        printf 'Отменено.\n' >&2
                        return 130
                    fi

                    if [ -n "$custom" ]; then
                        printf '%s' "$custom"
                        return 0
                    fi
                fi
                ;;
        esac

        printf 'Введите номер из списка.\n' >&2
    done
}

# mars_read_choice ЗАГОЛОВОК DEFAULT ALLOW_CUSTOM("yes"|"no") ВАРИАНТ...
#
# Печатает выбранное значение в stdout. Вариант задаётся как
# «Заголовок|Описание» (первый «|» — разделитель; ни заголовок, ни описание не
# должны содержать «|»), без «|» — только заголовок. Наружу уходит заголовок
# (а для строки «своё значение» — введённый текст), описание — подсказка в
# диалоге.
#
# Неинтерактивно сразу отдаёт default, иначе первый вариант. На отмене
# (Esc/Ctrl-C) пишет «Отменено.» в stderr и возвращает 130: stdout остаётся
# пустым, а `set -e` обрывает присваивание вроде `x="$(mars_read_choice …)"`,
# вместо того чтобы взять текст-уведомление за выбранное значение.

mars_read_choice() {
    local title="${1:-}"
    local default="${2:-}"
    local allow_custom="${3:-no}"

    if [ "$#" -ge 3 ]; then
        shift 3
    else
        shift "$#"
    fi

    if [ "$#" -eq 0 ]; then
        fail "mars_read_choice: не передан ни один вариант."
    fi

    if ! mars_is_interactive; then
        if [ -n "$default" ]; then
            mars_option_title "$default"
        else
            mars_option_title "$1"
        fi

        return 0
    fi

    local output=""
    output="$(mktemp "${TMPDIR:-/tmp}/mars-choice.XXXXXX" 2>/dev/null)" || output=""

    if [ -n "$output" ]; then
        local status=0
        local -a arguments=(select --title "$title")

        if [ -n "$default" ]; then
            arguments+=(--default "$(mars_option_title "$default")")
        fi

        if [ "$allow_custom" = "yes" ]; then
            arguments+=(--allow-custom)
        fi

        local option=""
        for option in "$@"; do
            arguments+=(--option "$(mars_option_prompt "$option")")
        done

        mars_run_prompt "$output" "${arguments[@]}" || status=$?

        if [ "$status" -eq 3 ]; then
            rm -f "$output"
            printf 'Отменено.\n' >&2
            return 130
        fi

        if [ "$status" -eq 0 ] && [ -f "$output" ]; then
            local value=""
            value="$(cat "$output")"
            rm -f "$output"
            printf '%s' "$value"
            return 0
        fi

        rm -f "$output"
    fi

    mars_read_choice_numbered "$title" "$default" "$allow_custom" "$@"
}

# mars_read_text ЗАГОЛОВОК DEFAULT PLACEHOLDER — однострочный ввод.
#
# Печатает введённый текст. Пустой Enter даёт default, а без default — пустую
# строку: диалог не должен зависать на обязательном поле. На отмене —
# «Отменено.» в stderr и код 130, чтобы stdout остался пустым, а `set -e`
# прервал присваивание.

mars_read_text() {
    local title="${1:-}"
    local default="${2:-}"
    local placeholder="${3:-}"

    if ! mars_is_interactive; then
        printf '%s' "$default"
        return 0
    fi

    local output=""
    output="$(mktemp "${TMPDIR:-/tmp}/mars-text.XXXXXX" 2>/dev/null)" || output=""

    if [ -n "$output" ]; then
        local status=0
        local -a arguments=(text --title "$title" --allow-empty)

        if [ -n "$default" ]; then
            arguments+=(--default "$default")
        fi

        if [ -n "$placeholder" ]; then
            arguments+=(--placeholder "$placeholder")
        fi

        mars_run_prompt "$output" "${arguments[@]}" || status=$?

        if [ "$status" -eq 3 ]; then
            rm -f "$output"
            printf 'Отменено.\n' >&2
            return 130
        fi

        if [ "$status" -eq 0 ] && [ -f "$output" ]; then
            local value=""
            value="$(cat "$output")"
            rm -f "$output"
            printf '%s' "$value"
            return 0
        fi

        rm -f "$output"
    fi

    local answer=""
    printf '%s: ' "$title" >&2

    # Конец ввода — отмена, а не тихое значение по умолчанию.
    if ! IFS= read -r answer; then
        printf 'Отменено.\n' >&2
        return 130
    fi

    if [ -z "$answer" ]; then
        printf '%s' "$default"
    else
        printf '%s' "$answer"
    fi
}

# mars_confirm ЗАГОЛОВОК DEFAULT_YES("yes"|"no") MESSAGE — подтверждение.
#
# 0 — да, 1 — нет. Неинтерактивно сразу отдаёт default_yes. На отмене —
# «Отменено.» в stderr и код 1: отмена вопроса — это «нет» для сценария, но
# скрипт не обрывается на полпути и не выглядит упавшим.

mars_confirm() {
    local title="${1:-}"
    local default_yes="${2:-no}"
    local message="${3:-}"

    if ! mars_is_interactive; then
        if [ "$default_yes" = "yes" ]; then
            return 0
        fi

        return 1
    fi

    local output=""
    output="$(mktemp "${TMPDIR:-/tmp}/mars-confirm.XXXXXX" 2>/dev/null)" || output=""

    if [ -n "$output" ]; then
        local status=0
        local flag="no"

        if [ "$default_yes" = "yes" ]; then
            flag="yes"
        fi

        local -a arguments=(confirm --title "$title" --default "$flag")

        if [ -n "$message" ]; then
            arguments+=(--message "$message")
        fi

        mars_run_prompt "$output" "${arguments[@]}" || status=$?

        if [ "$status" -eq 3 ]; then
            rm -f "$output"
            printf 'Отменено.\n' >&2
            return 1
        fi

        if [ "$status" -eq 0 ] && [ -f "$output" ]; then
            local value=""
            value="$(cat "$output")"
            rm -f "$output"

            if [ "$value" = "yes" ]; then
                return 0
            fi

            return 1
        fi

        rm -f "$output"
    fi

    local answer=""
    printf '%s (д/н): ' "$title" >&2

    # Конец ввода — отмена вопроса, то есть «нет».
    if ! IFS= read -r answer; then
        printf 'Отменено.\n' >&2
        return 1
    fi

    if [ -z "$answer" ]; then
        if [ "$default_yes" = "yes" ]; then
            return 0
        fi

        return 1
    fi

    case "$answer" in
        д|да|y|yes|Y|Yes|YES) return 0 ;;
        *) return 1 ;;
    esac
}
