# Локальный стенд MARS

Как поднять MARS на своей машине в двух окружениях, где лежат хостовые порты, переменные окружения и базы данных, и как обратиться к admin-API. Источник истины: `docker-compose.yml`, `docker-compose.dev.yml`, `docker-compose.release.yml`, `.env.development.example`, `.env.production.example`, `scripts/windows/stack.ps1`, `scripts/unix/stack.sh`, `scripts/windows/ports.ps1`, `scripts/unix/ports.sh`, `infrastructure/db-init/01-databases.sh`, тесты `tests/MARS.Gateway.Tests/PortAllocationTests.cs` и `EnvironmentFilesTests.cs`.

## Окружения и compose

Окружений два, и каждое соответствует своему `ASPNETCORE_ENVIRONMENT`:

| Окружение | Compose | Файл окружения | Профиль |
|---|---|---|---|
| Разработка | `docker-compose.dev.yml` | `.env.development` | `Development`, `appsettings.Development.json` |
| Боевой стенд | `docker-compose.yml` | `.env.production` | `Production`, `appsettings.json` |

Реальные `.env.development` и `.env.production` в git не попадают. В репозитории лежат шаблоны `.env.development.example` и `.env.production.example`; набор ключей в них обязан совпадать, это проверяет `EnvironmentFilesTests`. Compose не читает файл окружения сам: его передают флагом `--env-file`. Без флага стенд поднимется на значениях по умолчанию, с пустыми паролями, и `db-init` остановится на первой проверке.

У compose-файлов по одной роли: `docker-compose.yml` служит базой, `docker-compose.dev.yml` подключает dev-режим, `docker-compose.release.yml` поднимает опубликованные образы GHCR, `docker-compose.e2e.yml` нужен сквозным тестам. Dev, release и e2e подключают базу через `include`.

Скрипты `stack` и `e2e` выбирают compose-файл и файл окружения одним переключателем: `-Dev` в PowerShell, `--dev` в bash. `stack` создаёт отсутствующий файл окружения из шаблона, существующий не перезаписывает и перед подъёмом сверяет набор ключей с шаблоном. Для сверки и пересборки файлов окружения есть `env-sync`. Карта всех скриптов и их отличий по платформам лежит в [`scripts/README.md`](../../scripts/README.md). Устройство сборки образов и пропуск неизменённых сервисов описаны в [Сборка Docker-образов](docker-build.md).

## Быстрый старт

Боевой стенд:

```bash
cp .env.production.example .env.production
# заполните секреты в .env.production
docker compose --env-file .env.production -f docker-compose.yml up -d --build
```

Стенд разработки:

```bash
cp .env.development.example .env.development
docker compose --env-file .env.development -f docker-compose.dev.yml up -d --build
```

Через скрипты:

```powershell
.\scripts\windows\stack.ps1 -Action Up
.\scripts\windows\stack.ps1 -Action Up -Dev
.\scripts\windows\stack.ps1 -Action Up -NoBuild
```

```bash
./scripts/unix/stack.sh --action up
./scripts/unix/stack.sh --action up --dev
./scripts/unix/stack.sh --action up --no-build
```

`stack up` собирает только изменившиеся образы: хэш входов хранится в метке `mars.build.inputs`, поэтому повторный запуск без правок кода не пересобирает неизменённые сервисы. Флаг `-ForceBuild`/`--force-build` пересобирает выбранное принудительно, `-NoBuild`/`--no-build` отключает сборку. Скрипт `deploy` опубликованные образы не собирает, он только скачивает и запускает их.

В обоих окружениях `client-ui` собирается в статический nginx-образ и живёт в контейнере `client-ui`, который не публикует порт наружу. В dev-режиме `stack` пересобирает образ клиента при `Up` и `Restart -Recreate`, если изменились его входы. При прямом вызове compose после правок фронтенда нужен `--build`.

Проверка после подъёма, боевой стенд открывает Gateway на `7001`:

```bash
docker compose --env-file .env.production -f docker-compose.yml ps
curl http://localhost:7001/health
curl http://localhost:7001/
```

## Хостовые порты

Хостовые порты задаёт одна переменная на среду, `MARS_PORT_BASE`, а сами значения лежат в явных строках `MARS_PORT_<СЕРВИС>` в шаблоне окружения. Номер строки в блоке задаёт смещение. Последние записи добавлены в конец блока намеренно: вставка в середину сдвинула бы порты уже работающего стенда.

У боевого стенда база `7001`, у стенда разработки `6001`, поэтому оба стенда могут работать на одной машине. Боевой стенд публикует наружу только Gateway. Стенд разработки публикует ещё сервисы, инфраструктуру и отдельные `MARS_PORT_*_GRPC` для локальных launch-профилей. В production gRPC-порты остаются во внутренней сети compose.

Compose не умеет складывать числа, поэтому сумму «база + номер» записывает скрипт `ports`. Он берёт `MARS_PORT_BASE` из файла и переписывает строки `MARS_PORT_*` в порядке их следования:

```powershell
.\scripts\windows\ports.ps1
.\scripts\windows\ports.ps1 -Check
```

```bash
./scripts/unix/ports.sh
./scripts/unix/ports.sh --check
```

По умолчанию скрипт обрабатывает оба шаблона среды; реальный файл окружения передаётся через `-Path`/`--path` явно. Чтобы сдвинуть стенд на другую базу, поменяйте `MARS_PORT_BASE` и запустите `ports`. Соответствие «ключ, номер, порт контейнера» охраняет тест `PortAllocationTests`.

## Переменные окружения

Полный список ключей с пояснениями лежит в шаблонах `.env.development.example` и `.env.production.example`. Значения хранятся только в реальных файлах окружения и в документацию не попадают. Основные группы ключей:

| Ключи | Назначение |
|---|---|
| `MARS_PORT_BASE`, `MARS_PORT_*` | Хостовые порты стенда; пересобираются скриптом `ports` |
| `POSTGRES_USER`, `POSTGRES_PASSWORD`, `POSTGRES_DB` | Суперпользователь контейнера `postgres`; сервисы MARS под ним не подключаются |
| `MARS_*_PASSWORD` | Пароль роли своей базы для каждого сервиса; скрипт инициализации останавливается, если хотя бы один пуст |
| `RABBITMQ_USER`, `RABBITMQ_PASSWORD` | Учётные данные брокера; гостевую учётную запись по умолчанию оставлять нельзя, RabbitMQ пускает её только с loopback |
| `SERVICE_API_KEY` | Общий ключ межсервисного обмена в заголовке `X-Api-Key`; в production обязателен |
| `GRAFANA_PASSWORD`, `GRAFANA_ROOT_URL`, `MARS_LOG_ALERT_PERIOD` | Администратор Grafana, публичный адрес Grafana за Gateway и период сводки алертов |
| `TWITCH_CLIENT_ID`, `TWITCH_SECRET`, `TWITCH_AUTH_REDIRECT_URI`, `TWITCH_AUTH_REQUEST_INTERVAL` | Twitch API и OAuth. Токены не задаются вручную: сервис получает их через OAuth и хранит в базе. `TWITCH_AUTH_REDIRECT_URI` обязателен для стенда, потому что браузер владельца не видит внутренний адрес контейнера |
| `TELEGRAM_BOT_TOKEN`, `TELEGRAM_ADMIN_ID`, `TELEGRAM_LOG_CHAT_ID` | Бот Telegram, получатели уведомлений и чат для алертов; пустое значение отключает уведомления, но сервис стартует |
| `TELEGRAM_API_ID`, `TELEGRAM_API_HASH`, `TELEGRAM_PHONE_NUMBER`, `TELEGRAM_2FA_PASSWORD`, `TELEGRAM_PROXY_*` | Клиент MTProto для `MARS.Telegram` и его прокси |
| `DISCORD_BOT_TOKEN`, `DISCORD_TTS_RELAY_TARGET_USER_ID`, `DISCORD_TTS_RELAY_TARGET_VOICE_CHANNEL_ID` | Бот Discord и цель голосового релея TTS; пустой токен или нулевые ID отключают интеграцию |
| `LAVALINK_PASSWORD` | Пароль аудио-узла Lavalink; значение одно для узла и `MARS.Discord`, подробности в [Lavalink — аудио-узел Discord](../services/lavalink.md) |
| `AUDIO_CONTROLLER_URL` | Адрес REST `MARS.AudioController` для контейнеров, подробности в [MARS.AudioController](../services/audio-controller.md) |
| `OBS_WEBSOCKET_PASSWORD` | Пароль OBS WebSocket v5, подробности в [MARS.OBS](../services/obs.md) |
| `MEDIA_GIT_ENABLED`, `MEDIA_GIT_REPOSITORY_URL`, `MEDIA_GIT_BRANCH`, `MEDIA_GIT_USERNAME`, `MEDIA_GIT_TOKEN`, `MEDIA_STORAGE_HOST_PATH`, `MEDIA_STORAGE__MAXUPLOAD_SIZEMB`, `MEDIA_STORAGE__TRASHRETENTIONDAYS` | Git-синхронизация и параметры медиа-хранилища; подробности в [Как получить токен для синхронизации хранилища](../services/media-storage-git-token.md) и [Локальный каталог MediaStorage](../services/media-storage-local-path.md) |
| `YTDLP_PROXY_URL`, `YTDLP_COOKIES_FILE` | Прокси и файл cookies для `yt-dlp`, подробности в [YouTube: yt-dlp, JS-рантайм и cookies](../services/youtube-yt-dlp.md) |
| `SHIKIMORI_CLIENT_NAME`, `SHIKIMORI_CLIENT_ID`, `SHIKIMORI_CLIENT_SECRET`, `SHIKIMORI_SITE` | Реквизиты приложения Shikimori API; пустые значения допустимы |
| `SPOTIFY_CLIENT_ID`, `SPOTIFY_CLIENT_SECRET` | Реквизиты Spotify Web API для заказа треков по ссылке; пустые значения отключают Spotify |
| `CONFIG365_SITE`, `CONFIG365_LOGIN`, `CONFIG365_PASSWORD`, `CONFIG365_TELEGRAM_CHANNEL_ID` | Конвейер `MARS.Videos365`; пустая или неполная конфигурация отключает воркер |
| `EGRESS_PROXY_SUB_URL`, `APPINSIGHTS_CONNECTION_STRING`, `SOUND_REQUEST_TRACK_CACHE_DB_SIZE_MB`, `SOUND_REQUEST_TRACK_CACHE_RAM_SIZE_MB` | Внешний прокси, Application Insights и кеш треков SoundRequest |

Сервис, запущенный на хосте (F5), в `Development` дозаполняет конфигурацию отсутствующими значениями из `.env.development` (запасной вариант `.env`). Уже заданные переменные окружения и параметры launch-профиля главнее. Имена переменных переводятся в ключи секций по сопоставлению из `docker-compose.yml`, например `TWITCH_CLIENT_ID` становится `Twitch:ClientId`. В контейнерах файл окружения не читается: в образ он не попадает по `.dockerignore`, значения приходят переменными окружения. Профиль запуска на хосте собирает скрипт `local`.

Пароли ролей попадают в строки подключения, поэтому видны в `docker inspect` и `docker compose config`. В коде есть поддержка `Password_FILE` для подключения docker secrets; для боевого развёртывания механизм стоит заменить.

## Доступ к admin-API

Admin-API закрыт ключом `SERVICE_API_KEY`. Без ключа возвращается `401`.

```bash
curl -H "X-Api-Key: $SERVICE_API_KEY" http://localhost:7001/api/RootState
```

## Базы данных

На каждый сервис с базой выделены своя база и своя роль с тем же именем. Роли и базы приводит к окружению скрипт `infrastructure/db-init/01-databases.sh`: на пустом томе его выполняет entrypoint контейнера `postgres`, а на существующем томе одноразовый сервис `db-init` при каждом `up`. Сервисы с базой ждут завершения `db-init`.

| База | Сервис |
|---|---|
| `mars_twitch` | `MARS.TwitchCore` |
| `mars_waifu` | `MARS.WaifuGacha` |
| `mars_chat` | `MARS.Telegram` |
| `mars_media` | `MARS.SoundRequest` |
| `mars_commands` | `MARS.Commands` |
| `mars_scoreboard` | `MARS.Scoreboard` |
| `mars_mediastorage` | `MARS.MediaStorage` |
| `mars_admin` | `MARS.Admin` |
| `mars_alerts` | `MARS.Alerts` |
| `mars_videos365` | `MARS.Videos365` |
| `mars_shikimori` | `MARS.Shikimori` |
| `mars_settings` | `MARS.Settings` |
| `mars_steam` | `MARS.Steam` |
| `mars_tekken` | `MARS.Tekken` |
| `mars_youtube` | `MARS.YouTube` |

Схемы создаёт EF Core при применении миграций, скрипт инициализации их не трогает. Роль владеет своей базой, потому что создавать схемы и таблицы может только владелец. Доступ к базе для остальных ролей закрыт через `REVOKE CONNECT ... FROM PUBLIC`. У сервисов без своей базы (`Gateway`, `Discord`, `OBS`, `TTS` и другие) строки подключения нет, и проверка `postgresql` в health check не регистрируется.

Скрипт идемпотентен: повторный прогон не ломает существующие данные. Пересоздать базы с потерей данных можно только явно, переменной `MARS_DB_INIT_RESET`.

Миграции применяются синхронно до старта приложения, а `IMarsSchemaReady<T>` позволяет фоновым службам дождаться готовности схемы; подробности в [Архитектурные инварианты сервисов](../architecture/runtime-invariants.md).

## Сборка, тесты и скрипты

Устройство тестов, MTP-фильтры, покрытие и клиентские проверки описаны в [Тестирование и покрытие кода](testing.md); правила разработки — в [`AGENTS.md`](../../AGENTS.md), карта скриптов и платформенные отличия — в [`scripts/README.md`](../../scripts/README.md).
