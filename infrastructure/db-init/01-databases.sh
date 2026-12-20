#!/usr/bin/env bash
#
# Изолированные базы данных MARS: одна база на сервис.
#
# Запускается в двух местах: официальным entrypoint'ом postgres на пустом томе
# (/docker-entrypoint-initdb.d) и одноразовым сервисом db-init при каждом `up`.
# Скрипт идемпотентен: недостающие роли и базы создаются, пароли существующих
# ролей приводятся к окружению, гранты обновляются. Поэтому том, созданный до
# появления очередного сервиса, больше не требует ручного вмешательства.
#
# Модель доступа: на каждую базу — своя роль с входом, и она же владелец базы.
# Владелец нужен сервису по существу: EF Core создаёт схемы и таблицы при
# применении миграций, и сделать это может только владелец. Логины разделены,
# поэтому REVOKE CONNECT FROM PUBLIC — не формальность: без него любой, у кого
# есть учётка, подключился бы к чужой базе.
#
# Пароли приходят только из окружения контейнера. Ни один пароль и ни одна
# строка подключения не хранится в репозитории.
#
# Схемы намеренно не создаются: их создаёт EF Core согласно HasDefaultSchema()
# в коде. Дублирование списка схем здесь означало бы разойтись с ним при
# первом же изменении.

set -euo pipefail

log() { printf '[db-init] %s\n' "$*"; }
fail() { printf '[db-init] ОШИБКА: %s\n' "$*" >&2; exit 1; }

ADMIN_ROLE="${POSTGRES_USER:-mars}"

# "<база>|<роль>|<переменная с паролем>". Имя роли совпадает с именем базы:
# оно однозначно указывает сервис-владелец в pg_roles и в логах.
DATABASES=(
  "mars_twitch|mars_twitch|MARS_TWITCH_PASSWORD"
  "mars_waifu|mars_waifu|MARS_WAIFU_PASSWORD"
  "mars_chat|mars_chat|MARS_CHAT_PASSWORD"
  "mars_media|mars_media|MARS_MEDIA_PASSWORD"
  "mars_scoreboard|mars_scoreboard|MARS_SCOREBOARD_PASSWORD"
  "mars_mediastorage|mars_mediastorage|MARS_MEDIASTORAGE_PASSWORD"
  "mars_admin|mars_admin|MARS_ADMIN_PASSWORD"
  "mars_alerts|mars_alerts|MARS_ALERTS_PASSWORD"
  "mars_videos365|mars_videos365|MARS_VIDEOS365_PASSWORD"
  "mars_shikimori|mars_shikimori|MARS_SHIKIMORI_PASSWORD"
  "mars_settings|mars_settings|MARS_SETTINGS_PASSWORD"
  "mars_steam|mars_steam|MARS_STEAM_PASSWORD"
  "mars_tekken|mars_tekken|MARS_TEKKEN_PASSWORD"
  "mars_commands|mars_commands|MARS_COMMANDS_PASSWORD"
  "mars_youtube|mars_youtube|MARS_YOUTUBE_PASSWORD"
)

# Проверяем пароли до любых изменений: частично созданный стек баз хуже, чем
# явная ошибка на старте.
for entry in "${DATABASES[@]}"; do
  pw_var="${entry##*|}"
  # Косвенное раскрытие берётся через printenv, а не ${!pw_var:-}: bash
  # считает ${!var} некорректным, если переменная не задана вообще, а задать
  # пустой пароль нельзя — на этом падал весь стек, ни одна база сервиса не
  # создавалась, и гейт «частично созданный стек хуже явной ошибки» срабатывал
  # на самой проверке, а не на создании.
  password="$(printenv "$pw_var" 2>/dev/null || true)"
  if [ -z "$password" ]; then
    fail "не задана переменная ${pw_var} (пароль для ${entry%%|*})"
  fi
done

# Скрипт выполняется на каждом `up`, поэтому существующие базы по умолчанию не
# трогаются: только недостающее создаётся и пароли приводятся к окружению.
# Удаление и пересоздание — явное решение MARS_DB_INIT_RESET.
RESET="${MARS_DB_INIT_RESET:-false}"
case "$RESET" in
  true | TRUE | 1 | yes | YES)
    log 'MARS_DB_INIT_RESET=true: существующие базы будут пересозданы'
    ;;
  *)
    RESET=false
    log 'существующие базы сохраняются (MARS_DB_INIT_RESET не задан)'
    ;;
esac

log "administrator role: ${ADMIN_ROLE}"

for entry in "${DATABASES[@]}"; do
  db="${entry%%|*}"
  rest="${entry#*|}"
  role="${rest%%|*}"
  pw_var="${rest##*|}"
  password="$(printenv "$pw_var" 2>/dev/null || true)"

  log "provisioning ${db} (role ${role})"

  if [ "$RESET" = true ]; then
    # Отключаем живые подключения только перед удалением: иначе DROP DATABASE
    # падает с "database is being accessed by other users". На обычном `up`
    # подключения работающих сервисов не трогаем.
    psql -v ON_ERROR_STOP=1 --quiet --username "$ADMIN_ROLE" --dbname postgres <<EOSQL
      SELECT pg_terminate_backend(pid)
      FROM pg_stat_activity
      WHERE datname = '${db}'
        AND pid <> pg_backend_pid();
EOSQL
    psql -v ON_ERROR_STOP=1 --quiet --username "$ADMIN_ROLE" --dbname postgres <<EOSQL
      DROP DATABASE IF EXISTS "${db}";
EOSQL
  fi

  # Существование роли и базы проверяется отдельно: CREATE ROLE / CREATE DATABASE
  # нельзя выполнять внутри DO-блока, а роль пересоздавать нельзя — она владелец
  # уже существующей базы. Пароль передаётся через -v: psql сам экранирует
  # кавычки и обратные слэши в значении :'pw'.
  role_exists=$(psql -v ON_ERROR_STOP=1 --quiet --tuples-only --no-align \
    --username "$ADMIN_ROLE" --dbname postgres \
    -c "SELECT 1 FROM pg_roles WHERE rolname = '${role}'")

  if [ "$role_exists" = "1" ]; then
    # Пароль роли в существующем томе мог остаться от старого окружения —
    # приводим его к текущему значению, иначе сервис упадёт на 28P01.
    psql -v ON_ERROR_STOP=1 --quiet --username "$ADMIN_ROLE" --dbname postgres \
      --set=pw="$password" <<EOSQL
      ALTER ROLE "${role}" WITH LOGIN PASSWORD :'pw';
EOSQL
  else
    log "  роль ${role} отсутствует — создаётся"
    psql -v ON_ERROR_STOP=1 --quiet --username "$ADMIN_ROLE" --dbname postgres \
      --set=pw="$password" <<EOSQL
      CREATE ROLE "${role}" WITH LOGIN PASSWORD :'pw'
        NOSUPERUSER NOCREATEDB NOCREATEROLE INHERIT NOREPLICATION;
EOSQL
  fi

  db_exists=$(psql -v ON_ERROR_STOP=1 --quiet --tuples-only --no-align \
    --username "$ADMIN_ROLE" --dbname postgres \
    -c "SELECT 1 FROM pg_database WHERE datname = '${db}'")

  if [ "$db_exists" = "1" ]; then
    log "  ${db} уже существует — создание пропущено, гранты обновляются"
  else
    log "  база ${db} отсутствует — создаётся"
    psql -v ON_ERROR_STOP=1 --quiet --username "$ADMIN_ROLE" --dbname postgres <<EOSQL
      CREATE DATABASE "${db}" OWNER "${role}";
EOSQL
  fi

  # CONNECT выдан PUBLIC по умолчанию — именно поэтому сервис из другой базы
  # подключился бы к чужой без всякой аутентификации. Убираем и выдаём
  # обратно только владельцу. TEMP оставляем: временные таблицы сервису
  # не мешают, а лишний GRANT ничего не стоит.
  psql -v ON_ERROR_STOP=1 --quiet --username "$ADMIN_ROLE" --dbname postgres <<EOSQL
    REVOKE ALL ON DATABASE "${db}" FROM PUBLIC;
    GRANT CONNECT, TEMPORARY ON DATABASE "${db}" TO "${role}";
EOSQL

  # USAGE на public нужен ровно на время переноса данных из legacy: одноразовые
  # seed-миграции читают staging-таблицы из этой схемы и удаляют их после
  # проверки количества строк. Ни CREATE, ни других прав на public не даём —
  # сам дамп разворачивает администратор, а после переноса схема пуста и
  # миграции на чистом развёртывании ничего не делают.
  psql -v ON_ERROR_STOP=1 --quiet --username "$ADMIN_ROLE" --dbname "${db}" <<EOSQL
    GRANT USAGE ON SCHEMA public TO "${role}";
EOSQL

done

# Отчёт: состав баз и фактические ACL. У каждой базы в datacl должно быть
# ровно два элемента (владелец и CONNECT владельцу) и ни одного '=T/' (PUBLIC) —
# это проверка, что изоляция действительно применилась, а не только записана
# в скрипте.
psql -v ON_ERROR_STOP=1 --username "$ADMIN_ROLE" --dbname postgres <<'EOSQL'
\echo '--- MARS databases ---'
SELECT datname,
       pg_catalog.pg_get_userbyid(datdba) AS owner,
       coalesce(array_to_string(datacl, ' '), '(default)') AS acl
FROM pg_database
WHERE datname LIKE 'mars\_%'
ORDER BY datname;

\echo '--- roles ---'
SELECT rolname, rolcanlogin, rolsuper, rolinherit
FROM pg_roles
WHERE rolname LIKE 'mars\_%'
ORDER BY rolname;
EOSQL

log 'done'
