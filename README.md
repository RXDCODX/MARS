# MARS — микросервисы

Распределённая система на .NET 11: отдельные сервисы, общие контракты и
платформенные библиотеки; межсервисное взаимодействие — через RabbitMQ, внутренний
REST и gRPC.
Основная HTTP-точка входа — Gateway (`MARS_PORT_GATEWAY`): `7001` на боевом
стенде и `6001` на стенде разработки.

Указатель по документации проекта — [docs/README.md](docs/README.md).

Монолитная архитектура вынесена в отдельный репозиторий [`MARS_old`](https://github.com/RXDCODX/MARS_old).

## Структура

Каталоги отражают физическое разбиение проектов. Имена runtime-сервисов и
имена папок не всегда совпадают — это особенно важно для Twitch.

```
.
├── src/
│   ├── MARS.Admin/
│   │   ├── MARS.Admin.Api/                      Admin API (runtime ID: MARS.Admin)
│   │   ├── MARS.Admin.Application/
│   │   ├── MARS.Admin.Domain/
│   │   ├── MARS.Admin.Infrastructure.Shikimori/
│   │   └── MARS.Admin.Infrastructure.Postgres/
│   ├── MARS.Alerts/
│   │   ├── MARS.Alerts.Api/                     Alerts API
│   │   ├── MARS.Alerts.Application/
│   │   ├── MARS.Alerts.Application.TwitchMessages/
│   │   ├── MARS.Alerts.Application.TwitchRewards/
│   │   ├── MARS.Alerts.Infrastructure/
│   │   └── MARS.Alerts.Presentation.Overlay/
│   ├── MARS.Modules.Alerts/
│   │   ├── MARS.Modules.Alerts.Application.Adhd/
│   │   └── MARS.Modules.Alerts.Infrastructure.Postgres/
│   ├── MARS.Platform/
│   │   ├── MARS.Platform.Infrastructure.Http/
│   │   ├── MARS.Platform.Infrastructure.Development/
│   │   ├── MARS.Platform.Infrastructure.Hosting/
│   │   ├── MARS.Platform.Infrastructure.RabbitMq/
│   │   ├── MARS.Platform.Infrastructure.Observability.Logging/
│   │   ├── MARS.Platform.Infrastructure.Observability.Telemetry/
│   │   ├── MARS.Platform.Infrastructure.Postgres/
│   │   └── MARS.Platform.Infrastructure.Web.AspNetCore/
│   ├── MARS.Shared/
│   │   ├── MARS.Shared.Contracts/               REST-, protobuf- и RabbitMQ-контракты
│   │   └── MARS.Shared.Kernel/                  общие доменные примитивы и типы
│   ├── MARS.Telegram/
│   │   ├── MARS.Telegram.Api.Rest/
│   │   ├── MARS.Telegram.Application/
│   │   ├── MARS.Telegram.Domain/
│   │   ├── MARS.Telegram.Host/                  host сервиса MARS.Telegram
│   │   ├── MARS.Telegram.Infrastructure.GooglePhotos/
│   │   ├── MARS.Telegram.Infrastructure.MTProto/
│   │   └── MARS.Telegram.Infrastructure.Postgres/
│   ├── MARS.Twitch/
│   │   ├── MARS.Twitch.Api/
│   │   ├── MARS.Twitch.Application/
│   │   ├── MARS.Twitch.Domain/
│   │   ├── MARS.Twitch.Host/                    host сервиса MARS.TwitchCore
│   │   └── MARS.Twitch.Infrastructure/
│   ├── MARS.Gateway/                            YARP: HTTP-вход и Swagger-агрегатор
│   ├── MARS.ClientUi/                           React + Vite: сайт, админка и оверлеи
│   ├── MARS.WaifuGacha/
│   ├── MARS.AudioController/                    Windows-only сервис управления аудио на хосте
│   ├── MARS.Commands/
│   ├── MARS.Discord/
│   ├── MARS.MediaStorage/
│   ├── MARS.OBS/
│   ├── MARS.Scoreboard/
│   ├── MARS.Shikimori/
│   ├── MARS.SoundRequest/
│   ├── MARS.TTS/
│   └── MARS.Videos365/
```

## Быстрый старт

```bash
# боевой стенд: docker-compose.yml, ASPNETCORE_ENVIRONMENT=Production
cp .env.production.example .env.production   # заполнить секреты
docker compose --env-file .env.production -f docker-compose.yml up -d --build

# стенд разработки: docker-compose.dev.yml (подключает базу через include),
# ASPNETCORE_ENVIRONMENT=Development
cp .env.development.example .env.development
docker compose --env-file .env.development -f docker-compose.dev.yml up -d --build

# В dev-режиме client-ui публикуется тем же статическим nginx-образом, что и в
# production; отдельного Vite/HMR в контейнере больше нет. При запуске через
# stack клиентский образ пересобирается автоматически; при прямом вызове compose
# используйте --build после изменения frontend-кода.
```

Файл по умолчанию `.env` compose не читает: переменные приходят только из
переданного `--env-file`. Без флага стенд поднимется на значениях по умолчанию,
то есть на пустых паролях, и `db-init` остановится на первой проверке. Тот же
выбор делают скрипты — по переключателю `-Dev`:

```powershell
.\scripts\windows\stack.ps1 -Action Up          # боевой стенд, сборка образов
.\scripts\windows\stack.ps1 -Action Up -Dev     # стенд разработки
.\scripts\windows\stack.ps1 -Action Up -NoBuild # образы уже собраны
```

`stack up` собирает только изменившиеся образы: хэш входов Dockerfile хранится
в метке `mars.build.inputs`, поэтому повторный запуск без правок кода не гоняет
`docker compose build` для неизменённых сервисов. `-ForceBuild`/`--force-build`
пересобирает выбранное принудительно, `-NoBuild`/`--no-build` отключает сборку.
`deploy` — единственный путь запуска опубликованных образов, и он никогда не
собирает. Релизный workflow и локальный `release Images` тоже переиспользуют
неизменённые с прошлого релиза образы по этому же хэшу входов, а `deploy` при
смене релизного тега пересоздаёт контейнеры приложений с новым тегом (слои
переиспользованного образа повторно не скачиваются). Устройство кэша сборки,
переиспользование релиза и быстрая пересборка одного сервиса описаны в
[docs/development/docker-build.md](docs/development/docker-build.md).

Стек поднимается на 25 сервисов. Проверка (боевой стенд, Gateway на `7001`):

```bash
docker compose ps                          # все должны быть healthy
curl http://localhost:7001/health          # Gateway
curl http://localhost:7001/               # клиент: оверлеи, админка и сайт
```

Наружу боевой стенд открывает только Gateway на `7001`.
Стенд разработки (`-Dev`,
база `6001`) публикует ещё и все сервисы с инфраструктурой — чтобы оба стенда
жили на одной машине и не спорили за порты. У каждого стенда своя сеть
(`mars-prod_mars-network` и `mars-dev_mars-network`): общая `mars-network` раньше
позволяла одинаковым псевдонимам служб разрешаться в контейнеры чужого стенда.
Внешний egress-прокси `mihomo` подключается к нужному проекту явно —
`scripts/windows/network-attach.ps1` или `scripts/unix/network-attach.sh`. Клиент собирается в тот же
статический nginx-образ (Node → Vite production build → nginx) и живёт в
контейнере `client-ui`, который не публикует порт наружу; маршрут `spa` в
`appsettings.json` отдаёт его с корня. В dev-режиме образ client-ui
пересобирается автоматически при `Up` и `Restart -Recreate`, если выбран этот
сервис или не указаны другие сервисы; Vite/HMR в контейнере больше нет.

### Хостовые порты

Порты задаёт одна переменная на среду — `MARS_PORT_BASE`, а сами значения лежат в
явных `MARS_PORT_<СЕРВИС>` в шаблоне окружения. Номер строки и есть смещение:

```text
MARS_PORT_BASE=6001        # стенд разработки
MARS_PORT_GATEWAY=6001     # base + 0
MARS_PORT_TWITCH_CORE=6002 # base + 1
...
MARS_PORT_ALLOY=6026       # base + 25
MARS_PORT_TWITCH_CORE_GRPC=6028 # base + 27
...
MARS_PORT_EGRESS_PROXY=6040 # base + 39
```

Последние записи добавлены в конец блока намеренно: порядок строк — это и
есть нумерация, и вставка в середину сдвинула бы порты уже работающего стенда.
для host-run Telegram, а `MARS_PORT_*_GRPC` — отдельные h2c-порты сервисов для
локальных launch-профилей. Через боевой стенд эти порты наружу не публикуются.

Арифметики compose не умеет, поэтому сумму «база + номер» записывает за человека
скрипт `ports`: он берёт базу из файла и переписывает `MARS_PORT_*` в порядке
следования. Сдвинуть стенд на другую базу значит поменять одну строку и запустить
его:

```powershell
.\scripts\windows\ports.ps1            # пересобрать шаблоны
.\scripts\windows\ports.ps1 -Check     # только проверить
```

Соответствие «ключ → номер → порт контейнера» охраняет тест
`PortAllocationTests`; ошибётся он, а не `docker compose up` на середине.

## Наблюдаемость

Grafana остаётся основным интерфейсом наблюдаемости, а главная страница
`MARS.ClientUi` (маршрут `/`) — внутренней операционной панелью: она читает
метрики Prometheus и статусы контейнеров через Admin, журнал бизнес-активностей
из Loki и ссылается на дашборды Grafana. Полный журнал доступен на `/activity`.

| Панель | Источник | Внутри сети | Хост (стенд разработки) | Чем наполняется |
|---|---|---|---|---|
| Метрики | Prometheus | `9090` | `6023` | скрапит `/metrics` сервисов и принимает производные метрики трейсов от Tempo |
| Логи | Loki | `3100` | `6025` | Alloy принимает OTLP-логи приложений и читает stdout инфраструктуры |
| Трейсы | Tempo | `3200` | `6020` | сервисы шлют OTLP на `Otlp__Endpoint` (`tempo:4317`) |
| UI | Grafana | `3000` | `6024` | дашборды `mars-services`, `mars-logs`, `mars-overview` |

Grafana публикуется через Gateway по `/grafana` (`GF_SERVER_SERVE_FROM_SUB_PATH`):
с главной страницы ведут ссылки на дашборды, а анонимный Viewer открывает их без
формы входа. Адрес для редиректов задаётся `GRAFANA_ROOT_URL`; по умолчанию это
`http://localhost:${MARS_PORT_GATEWAY}/grafana/`. На стенде разработки порт
`MARS_PORT_GRAFANA` (`6024` при базе `6001`) по-прежнему доступен напрямую.

Метрики приложений идут через prometheus-net и мост для собственных `MARS.*`
meters. Трейсы идут через OpenTelemetry в Tempo. Tempo строит из входящих спанов
`span-metrics` и `service-graphs`, затем отправляет ряды в Prometheus через
Remote Write. Remote Write receiver включён у Prometheus, а собственные метрики
Tempo дополнительно собираются отдельной задачей `tempo`.

Проверка после `docker compose up -d`:

```bash
# Стенд разработки: хостовые порты из схемы (база 6001).
curl -s localhost:6024/api/health
curl -s "localhost:6025/loki/api/v1/labels"        # container, project
curl -s localhost:6020/ready                       # Tempo
curl -s "localhost:6023/api/v1/targets" | head -c 200
curl -s "localhost:6023/api/v1/query?query=traces_spanmetrics_calls_total"
curl -s "localhost:6023/api/v1/query?query=traces_service_graph_request_total"
```

### Tempo вместо Jaeger

Tempo заменил Jaeger (`grafana/tempo:3.1.0`): health-check datasource Jaeger
в Grafana 10.x отдавал 500 (`[plugin.unavailable]`), а Tempo — штатный источник
трейсов у Grafana. Конфиг — `infrastructure/tempo/tempo.yaml`, монолитный режим
(`-target=all` по умолчанию), локальный backend, `block_retention: 24h`.

Две особенности, которые стоит знать:

- **Трейсы находятся в поиске не сразу.** Jaeger держал их в памяти и отдавал
  мгновенно; Tempo сначала пишет в WAL, потом собирает блок. Первый запрос
  `/api/search` может вернуть 0 — это норма, через минуту трейс находится.
- **Service map и node graph строятся из метрик Tempo.** Для этого включены
  processors `span-metrics` и `service-graphs`; Tempo пишет их в Prometheus
  через Remote Write. Уже сохранённые до включения генератора трейсы не
  обрабатываются задним числом — проверять нужно на новых запросах.
- **Trace → logs сопоставляется по сервису и времени.** Alloy экспортирует
  ресурсный `service.name` как Loki label `service_name`, а Tempo datasource
  использует то же имя и временное окно ±2 секунды. Фильтр по TraceId остаётся
  выключенным: он не индексируется в Loki как label и не должен создавать
  высококардинальные потоки. Обратная ссылка logs → trace отдельно не настроена.

В Tempo 3.x **нет** блоков `ingester` и `compactor` (их заменили `live_store` и
`backend_scheduler`); конфиг из документации Tempo 2.x на 3.1 не подходит.
Проверить конфиг без запуска стека:

```bash
docker run --rm -v "$PWD/infrastructure/tempo/tempo.yaml:/etc/tempo/tempo.yaml:ro" \
  grafana/tempo:3.1.0 "-config.file=/etc/tempo/tempo.yaml"
```

Без флага `-config.file` Tempo стартует и падает на `unknown backend ""` —
дефолтного пути конфига в образе нет.

Логи доставляет **Grafana Alloy**. Сервисы пишут структурированные записи через
Serilog: технические записи идут в `stdout`, а также отправляются по OTLP gRPC
в Alloy; инфраструктурные контейнеры читаются Alloy через Docker-демон.
Конфигурация — `infrastructure/alloy/config.alloy`; она фильтрует контейнеры по
compose-проекту `mars`, поэтому в Loki не попадает мусор с машины, а лейбл
`container` содержит имя сервиса (`twitch-core`, `gateway`, …). Бизнес-активности
пишутся через `IBusinessActivityLogger` и попадают в Loki с метками `level`,
`activity_action`, `activity_platform` и `activity_outcome`. Новый сервис в
доставке логов не требует правок конфигурации или новых зависимостей.

Если логи не появляются: `docker compose logs alloy`, потом UI Alloy на
`http://localhost:12345` → вкладка Graph → компонент `loki.source.docker.mars`.

Alloy читает Docker-демон, поэтому у него смонтирован `/var/run/docker.sock`
в режиме `:ro`. Логи Alloy в собственный Loki он тоже доставляет — если нужно
отключить, добавь в `config.alloy` правило `drop` по контейнеру.

Данные наблюдаемости переживают рестарт: у Loki том `loki_data`, у Alloy —
`alloy_data` (позиции чтения), у Tempo — `tempo_data` (WAL и блоки), у
Prometheus — `prometheus_data`.

Образ Alloy запинен на `grafana/alloy:v1.20.1` — в Docker Hub тег с префиксом
`v`, без него образ не находится.

Seq из стека убран: это был второй интерфейс логов рядом с Grafana со своим
паролем и портом. Вместе с ним из `AddMarsLogging` убран синк
`Serilog.Sinks.Seq`, логи сервисов по-прежнему идут в `stdout`.

### Алерты и уведомления в Telegram

Сервисные логи доставляются в Loki через OTLP/Alloy. Критичные записи
(`Error`/`Fatal`) всплывают как алерты Grafana (правила `MarsLogError` и
`MarsTelegramFatalLog` в папке `MARS`), которые Alertmanager доставляет в
Telegram через `MARS.Telegram`. Старый per-service Serilog sink удалён.

`TELEGRAM_LOG_CHAT_ID` используется для уведомлений: cookie-уведомлений (например, YouTube) и алертов Grafana (ошибки/фатальные логи через Alertmanager→`MARS.Telegram`). Журнал бизнес-активностей идёт в Loki.

Как настраивать правила, чёрные/белые списки и проверять доставку — в [docs/services/telegram-log-alerts.md](docs/services/telegram-log-alerts.md).

## Базы данных

На каждый сервис — своя база и своя роль с таким же именем. Базы и роли приводит
к окружению скрипт `infrastructure/db-init/01-databases.sh`: на пустом томе его
выполняет официальный entrypoint контейнера `postgres`
(`/docker-entrypoint-initdb.d`), а на существующем томе — одноразовый сервис
`db-init` при каждом `up`. Он создаёт недостающие роли и базы, обновляет пароли
ролей по `MARS_*_PASSWORD` и гранты; сервисы с БД ждут его завершения
(`service_completed_successfully`).

| База | Схемы | Сервис |
|---|---|---|
| `mars_twitch` | `twitch` | MARS.TwitchCore |
| `mars_waifu` | `waifu` | MARS.WaifuGacha |
| `mars_chat` | `chat` | MARS.Telegram |
| `mars_media` | `media` | MARS.SoundRequest |
| `mars_scoreboard` | `scoreboard` | MARS.Scoreboard |
| `mars_mediastorage` | `mediastorage` | MARS.MediaStorage |
| `mars_admin` | `admin` | MARS.Admin |
| `mars_alerts` | `alerts` | MARS.Alerts |
| `mars_videos365` | `videos365` | MARS.Videos365 |
| `mars_shikimori` | `shikimori` | MARS.Shikimori |
| `mars_settings` | `settings` | MARS.Settings |
| `mars_steam` | `steam` | MARS.Steam |

Схемы создаёт EF Core при применении миграций — скрипт их не трогает, чтобы не
расходиться с `HasDefaultSchema()` в коде.

Роль владеет своей базой: это нужно, потому что EF Core создаёт схемы и таблицы
при применении миграций, и сделать это может только владелец. Логины разделены,
поэтому `REVOKE ALL ON DATABASE … FROM PUBLIC` — не формальность: без него любой,
у кого есть учётка, подключился бы к чужой базе.

У сервисов без своей базы (Gateway, Commands, Discord, OBS, TTS) строки
подключения нет вовсе, и проверка `postgresql` в health check не
регистрируется: иначе readiness был бы зелёным по чужой базе. Имя строки
передаётся в `AddMarsDefaults` и `AddMarsDbContext` явно и обязано совпадать —
расхождение даёт «зелёный» readiness при недоступной базе, из которой сервис
читает данные.

Скрипт идемпотентен: повторный прогон ничего не ломает. Пересоздать базы с
потерей данных можно только явно — `MARS_DB_INIT_RESET=true`.

## Переменные окружения

**Окружений два, и каждое соответствует своему `ASPNETCORE_ENVIRONMENT`:**
`.env.development` идёт с `docker-compose.dev.yml`
(`Development` → `appsettings.Development.json`), `.env.production` — с
`docker-compose.yml` (`Production` → `appsettings.json`). Реальные файлы в git не
попадают (правило `.gitignore` широкое: `.env.*`), шаблоны `.env.*.example` —
попадают. Файл окружения передаётся compose флагом `--env-file`, а не читается
автоматически: дефолтного `.env` в репозитории нет, и без флага стенд поднялся бы
на `${ПЕРЕМЕННАЯ:-}`, то есть на пустых паролях.

Переключатель один — `-Dev`: он выбирает и compose-файл, и файл окружения
разом, потому что секреты среды обязаны соответствовать той же среде, что и
`appsettings`. Скрипты `stack`/`e2e` зовут `docker compose` с флагом сами.

**Файл окружения читает и сервис, запущенный на хосте (F5).** В `Development`
сервис сам дозаполняет конфигурацию значениями `.env.development` (запасной
случай — `.env`), поэтому токены и пароли не нужно ни дублировать в
`launchSettings.json`, ни прятать в `dotnet user-secrets`. Дозаполняются только
**отсутствующие** ключи: то, что задано профилем запуска или переменной
окружения, остаётся главнее. Имена переменных переводятся в ключи секций по
сопоставлению из `docker-compose.yml` (`TWITCH_OAUTH` → `Twitch:OAuth`), поэтому
новую переменную достаточно описать один раз — в compose. В контейнерах файл не
читается: в образ он не попадает по `.dockerignore`, а значения приходят
переменными окружения.

| Переменная | Назначение |
|---|---|
| `MARS_PORT_BASE` / `MARS_PORT_<СЕРВИС>` | Хостовые порты стенда: `MARS_PORT_<СЕРВИС> = MARS_PORT_BASE + номер` (номер — порядок строк в шаблоне). Боевой стенд наружу открывает только `MARS_PORT_GATEWAY`; стенд разработки — всё. Пересобирает скрипт `ports` |
| `POSTGRES_USER` / `POSTGRES_PASSWORD` / `POSTGRES_DB` | Суперпользователь контейнера `postgres`. Ни один сервис под ним не подключается |
| `MARS_*_PASSWORD` (по одной на базу из таблицы выше) | Пароли ролей сервисов. Скрипт инициализации останавливается, если хотя бы один пуст |
| `RABBITMQ_USER` / `RABBITMQ_PASSWORD` | Брокер. **Не оставлять guest/guest** — RabbitMQ пускает guest только с loopback, и соединения падают с ACCESS_REFUSED |
| `SERVICE_API_KEY` | Общий ключ межсервисного обмена, заголовок `X-Api-Key`. **Обязателен в проде** |
| `GRAFANA_PASSWORD` | Админ Grafana |
| `TWITCH_CLIENT_ID` / `TWITCH_SECRET` / `TWITCH_OAUTH` | Twitch API. Пустые значения допустимы: чат не подключится, остальное работает |
| `TWITCH_ACCESS_TOKEN` / `TWITCH_REFRESH_TOKEN` | Первый токен для Twitch API. Пока таблица `twitch.TwitchToken` пуста, `MARS.TwitchCore` берёт access-токен отсюда и кладёт в базу сам — вносить его руками не нужно. Refresh-токен необязателен: он нужен только чтобы продлить доступ, когда задан и срок |
| `TWITCH_ACCESS_TOKEN_EXPIRES_IN` | Срок access-токена, например `02:00:00`. Не задан — токен считается бессрочным, а не протухшим |
| `TWITCH_AUTH_REDIRECT_URI` | Куда Twitch возвращает код авторизации: внешний адрес Gateway плюс `/api/TwitchAuth/user-auth`, например `https://stand.example/api/TwitchAuth/user-auth`. **Обязателен для стенда**: внутри контейнера адрес сервиса браузеру недоступен. На хосте не нужен — там адрес выводится из адреса сервиса |
| `TWITCH_AUTH_REQUEST_INTERVAL` | Как часто повторять просьбу «пройдите авторизацию», пока токена нет: по умолчанию сутки. Ссылка приходит в Telegram от `MARS.Telegram` — сервиса, который владеет ботом; без интервала просьба уходила бы на каждой попытке старта, то есть каждые 30 секунд |
| `APPINSIGHTS_CONNECTION_STRING` | Application Insights, пусто — отключено |
| `SHIKIMORI_CLIENT_NAME` / `SHIKIMORI_CLIENT_ID` / `SHIKIMORI_CLIENT_SECRET` | Реквизиты приложения Shikimori API для MARS.Shikimori. Пустые значения допустимы: сервис стартует, но запросы к Shikimori будут отклонены как анонимные |
| `SHIKIMORI_SITE` | Адрес сайта Shikimori, `https://shikimori.one` по умолчанию |
| `SPOTIFY_CLIENT_ID` / `SPOTIFY_CLIENT_SECRET` | Реквизиты приложения Spotify Web API (Client Credentials) для заказа треков по ссылке через MARS.SoundRequest. Пустые значения допустимы: сервис стартует, но заказ Spotify отключён; звук берётся с YouTube |
| `CONFIG365_*` | Конвейер MARS.Videos365. Пустая конфигурация допустима: воркер пишет предупреждение и не запускается |
| `TELEGRAM_BOT_TOKEN` / `TELEGRAM_ADMIN_ID` | Уведомления администраторам. Пустое значение допустимо: сервис стартует, уведомление пропускается с предупреждением в логе. Второй адресат — `TELEGRAM_ADMIN_ID_2` и так далее |
| `TELEGRAM_LOG_CHAT_ID` | Чат для уведомлений: cookie-уведомления (например, YouTube) и алерты Grafana (ошибки/фатальные логи через Alertmanager→`MARS.Telegram`). Пусто — откат на `TELEGRAM_ADMIN_ID`. Журнал бизнес-активностей идёт в Loki, а не в этот чат |
| `DISCORD_BOT_TOKEN` / `DISCORD_TTS_RELAY_TARGET_USER_ID` / `DISCORD_TTS_RELAY_TARGET_VOICE_CHANNEL_ID` | Бот Discord и цель голосового релея озвученного TTS. Пустой токен или нулевые ID отключают интеграцию: сервис стартует, но к Discord не подключается. Релей работает только когда к `/hubs/tts` подключён хотя бы один клиент: без слушателей TTS-очередь отбрасывает сообщения до синтеза |
| `LAVALINK_PASSWORD` | Пароль аудио-узла Lavalink (`lavalink:2333`, только внутри сети). Значение одно на две стороны: `LAVALINK_PASSWORD` у службы `lavalink` и `Lavalink__Password` у `discord`. В бою задаётся явно: без переменной compose подставляет dev-дефолт `mars`, а Lavalink переносит значение из окружения в свой `application.yml` без умолчаний. Подробности — [docs/services/lavalink.md](docs/services/lavalink.md) |

провайдеру, а проверку безопасности делает каталог.

Пароли ролей попадают в строки подключения и потому видны в `docker inspect` и
`docker compose config`. В коде уже есть поддержка `Password_FILE=`
(см. `secrets/README.md`) — для боевого развёртывания замените механизм на
docker secrets.

Шаблоны окружений (`.env.*.example`) в git попадают, реальные файлы — нет.
Набор ключей в обоих шаблонах обязан совпадать;
это проверяет `EnvironmentFilesTests` в `MARS.Gateway.Tests` вместе с
соответствием переменным из `docker-compose.yml`.

## Доступ к admin-API

Admin-API закрыт ключом `SERVICE_API_KEY`. Без ключа — 401.

```bash
curl -H "X-Api-Key: $SERVICE_API_KEY" http://localhost:7001/api/RootState
```

## Сборка и тесты

Версии NuGet-пакетов вынесены в корневой `Directory.Packages.props`: в `.csproj`
остаётся только имя пакета. Новую зависимость добавляем и туда, и в `.csproj`.

```bash
dotnet build MARS.slnx --configuration Release
dotnet test MARS.slnx
```

В `tests/` находятся 18 .NET-проектов backend-тестов, каждый запускается
отдельной задачей CI (например, `MARS.Gateway.Tests` → `src/MARS.Gateway`).
Так набор ссылок теста совпадает с зависимостями проверяемого сервиса, а ошибка
его сборки не маскируется под падение общего тестового проекта. `MARS.Shared.Tests`
проверяет общие проекты; `MARS.TestKit` содержит переиспользуемые фикстуры и
проверки, но сам не является тестовым раннером. Браузерные тесты клиента вынесены
в `MARS.ClientUi.Tests` и запускаются отдельной E2E-задачей.

```bash
dotnet test tests/MARS.MediaStorage.Tests/MARS.MediaStorage.Tests.csproj
```

### Тесты и база данных

Любая проверка работы с базой идёт против **живой PostgreSQL**: контейнер
поднимает сам Testcontainers (`Testcontainers.PostgreSql`), база на тест
создаётся в нём, схема берётся из настоящих миграций сервиса. Отдельной базы в
репозитории нет — ни в `docker-compose.yml`, ни в `.devcontainer`, ни в CI:
всё это создаёт и убирает код фикстуры.

```csharp
internal sealed class WaifuTestDbContextFactory
    : PostgresTestDbContextFactory<WaifuDbContext>;
```

Требуется Docker: локально Docker Desktop, в CI раннер GitHub (он есть по
умолчанию). Обходные EF-провайдеры (`UseInMemoryDatabase`, `UseSqlite`) в тестах
не используются и пакеты их вычищены: они проверяли собранную модель, а не
работу с базой, и на них молча оставались непроверенными запросы, доступные
только Npgsql, реальные миграции и `ExecuteUpdateAsync`.

Контейнер после прогона не остаётся: удаляет его код (`PostgresContainerScope` +
выход из процесса), а не Ryuk — тот является страховкой и может не стартовать.
Данные postgres смонтированы в tmpfs, поэтому прогон не создаёт и висящий том.
Проверка после прогона:

```bash
docker ps -a --filter "label=org.testcontainers" --format "{{.Names}}\t{{.Status}}"
docker volume ls -f dangling=true -q
```

### Клиент: проверка типов и навигационные тесты

Клиент — отдельное дерево со своим инструментарием: Node 24 и Yarn 4.18.0.
В репозитории лежит `yarn.lock`, а `package.json` фиксирует `packageManager`,
поэтому используйте Corepack и не заменяйте Yarn на npm.

```bash
cd src/MARS.ClientUi
corepack enable
yarn install --immutable
npx tsc -b --noEmit      # проверка типов
npx vitest run           # unit/component-тесты, как в CI
npx vite build           # production-сборка
```

Маршруты для навигационных тестов порождаются из кода, а не пишутся руками:
`routes.generated.json` собирается из того же `allRoutes`, которым создаётся
роутер. Проверка сверяет файл с кодом и падает при расхождении; обновить его
осознанно:

```bash
UPDATE_ROUTES_MANIFEST=1 npx vitest run src/tests/routesManifest.test.ts
```

`tests/MARS.ClientUi.Tests` открывает каждый маршрут в настоящем браузере и
проверяет, что подъём состояния не дал ошибок в консоли, что страница не пустая и
что хабы отвечают на рукопожатие. Ему нужен поднятый стенд, и в матрицу `tests`
в `ci.yml` он не входит: его гоняет отдельная задача `e2e`, потому что проект не
ссылается ни на один проект из `src/` и измерять в нём нечего — coverlet выдал
бы пустой отчёт и испортил счёт по методам в общем гейте. Исключение из сверки
с матрицей — в `.github/scripts/coverage-local.ps1`.

### Фильтрация тестов — ловушка

`global.json` включает Microsoft.Testing.Platform, а проекты на xunit.v3 имеют
`OutputType=Exe`. Фильтр VSTest-вида `--filter` молча находит ноль тестов и
заканчивается кодом 8, поэтому опции тест-приложения передаются после `--`:

```bash
# правильно:
dotnet test tests/MARS.Shared.Tests/MARS.Shared.Tests.csproj -- --filter-class "*HealthCheck*"
dotnet test tests/MARS.Shared.Tests/MARS.Shared.Tests.csproj -- --filter-method "*Namespace.Class.Method"
dotnet test tests/MARS.Shared.Tests/MARS.Shared.Tests.csproj -- --filter-namespace "*Media*"

# неправильно: ноль тестов, код 8
dotnet test tests/MARS.Shared.Tests/MARS.Shared.Tests.csproj --filter "*HealthCheck*"
```

### Покрытие кода

Собирается `coverlet.MTP` (обычный `coverlet.collector` с MTP не работает):

```bash
dotnet test tests/MARS.Shared.Tests/MARS.Shared.Tests.csproj -c Release -- \
  --coverlet --coverlet-output-format cobertura \
  --coverlet-include "[MARS.*]*" --coverlet-exclude "[*.Test*]*" \
  --coverlet-exclude-by-file "**/Migrations/**"
```

`--coverlet-include "[MARS.*]*"` обязателен: без него coverlet инструментирует и
чужие сборки (HealthChecks, YARP, Serilog), отчёт распухает до тысяч строк, и
доля кода репозитория в нём становится нечитаемой. `-by-file "**/Migrations/**"`
исключает сгенерированные миграции EF.

Отчёты по проектам нельзя просто складывать: сборки `MARS.Shared.Kernel`, `MARS.Shared.Contracts` и 11 проектов `MARS.Platform.*` инструментируются в каждом тестовом проекте и посчитались бы многократно. Слияние делает ReportGenerator
(объединением покрытых строк), а порог по нему считает
`.github/scripts/coverage-gate.py`:

```bash
dotnet reportgenerator -reports:"reports/**/*.cobertura*.xml" \
  -targetdir:coverage-report -reporttypes:"HtmlInline_AzurePipelines_Dark;Cobertura;TextSummary"

python .github/scripts/coverage-gate.py --merged coverage-report/Cobertura.xml \
  --reports-dir reports --threshold-methods 95
```

Порог считается **по методам**: в Cobertura покрытие методов есть только в узлах
`<methods>`, а `line-rate`/`branch-rate` в `<coverage>` методов не содержат.
Метод с хотя бы одной покрытой строкой считается покрытым; методы без строк
(абстрактные, внешние, сгенерированные) в знаменатель не идут, но их количество
выводится отдельно. Пустой набор отчётов — ошибка, а не 0%: иначе сломанная
выгрузка артефакта дала бы зелёный статус.

### Покрытие локально

Ручной прогон должен совпадать с CI: забытый проект или опция coverlet дают
число, которому нельзя верить. Скрипт повторяет задачу `coverage` — сборка,
18 прогонов backend-тестов с `--coverlet`, слияние ReportGenerator и
`coverage-gate.py`:

```powershell
# полный честный замер, как в CI
.\.github\scripts\coverage-local.ps1

# ответ на вопрос «покрыли ли мы сервис X»
.\.github\scripts\coverage-local.ps1 -Project MARS.OBS.Tests -NoGate

# пересобрать слияние и порог по уже прогнанным тестам
.\.github\scripts\coverage-local.ps1 -SkipTests
```

Отчёты складываются в `coverage-local/`: покрытие каждого проекта в
`coverage-local/reports`, слитый отчёт в `coverage-local/coverage-report`
(каталог в `.gitignore`). Скрипт сверяет список `tests/*.Tests` с матрицей
`tests` в `ci.yml` и падает, если они разошлись.

`reportgenerator` и `csharpier` лежат в локальном манифесте
`.config/dotnet-tools.json`, а не в системном наборе; скрипт сам зовёт
`dotnet tool restore` перед слиянием — так же, как это делает задача `coverage`
в CI. Пустой набор отчётов считается ошибкой, а не нулевым покрытием.

Разбирать остаток удобно по тому же слитому `Cobertura.xml`:

```bash
python .\.github\scripts\coverage-gaps.py --merged coverage-local/coverage-report/Cobertura.xml --top 40
```

Последний подтверждённый CI-замер для кода, вошедшего в `main` 10 ноября 2026 года,
— **95.0% методов** (3028 из 3186). Порог CI — 95%; покрытие проверяется по
слитому Cobertura-отчёту, а не сложением процентов отдельных проектов.

## Скрипты

Все команды выше собраны в `scripts/` — отдельно для Windows и unix, с
одинаковыми именами (`build`, `test`, `verify`, `format`, `frontend`, `e2e`,
`coverage`, `release`, `stack`, `migrate`, `clean`, `sweep`, `pr`):

```powershell
# гейт перед пушем: формат → сборка Release → тесты
.\scripts\windows\verify.ps1

# один тестовый проект, один класс
.\scripts\windows\test.ps1 -Project MARS.Shared.Tests -FilterClass "*HealthCheck*"
```

```bash
./scripts/unix/verify.sh
./scripts/unix/test.sh --project MARS.Shared.Tests --filter-class '*HealthCheck*'
```

Скрипты ничего не добавляют к командам — они зовут те же `dotnet` и `docker`,
но с проверками, которые забывают чаще всего, и с внятными сообщениями. Своим
кодом они берут состав репозитория из него же: список тестовых проектов — из
`tests/`, список образов для публикации — из матрицы `release-microservices.yml`.
Карта скриптов и отличия платформ — в [`scripts/README.md`](scripts/README.md),
договорённости между платформами проверяет
`tests/MARS.Gateway.Tests/ScriptsParityTests.cs`.

## Непрерывная интеграция

`.github/workflows/ci.yml` запускается на pull request, push в `main` и вручную
через `workflow_dispatch`. Основные задачи:

1. **`build`** — собирает `MARS.slnx` в Release и проверяет правило одного
   верхнеуровневого класса на C#-файл.
2. **`tests`** — матрица из 18 backend .NET-проектов с `fail-fast: false`.
   Каждый проект получает собственный статус GitHub вида
   `tests / MARS.Gateway.Tests` и публикует TRX/Cobertura-отчёты.
3. **`mutation-testing`** — после успешной сборки и backend-тестов запускает
   Stryker по 43 backend-целям с ограниченным пулом параллельных процессов.
   **`tests / frontend mutation`** запускает StrykerJS по unit-тестам `MARS.ClientUi`
   для logic-файлов (`hooks`, `store`, `stores`, `utils`, `lib`, `shared/api`):
   изменённые файлы шардируются по джобам, отчёты объединяются, а на PR mutation
   score информационный — блокирующий агрегированный порог 40 действует на push
   в `main` и `workflow_dispatch`.
4. **`frontend`** — Node 24 + Yarn 4: установка lock-файла, проверка TypeScript,
   Vitest и production-сборка Vite.
5. **`e2e`** — собирает сервисы `docker-compose.e2e.yml` (client-ui из артефакта
   `frontend-build`, RabbitMQ на `5672`) без повторных Docker-сборок: `.NET`-
   сервисы публикуются один раз на раннере, а образы получаются тонкими
   (`aspnet` + готовый publish); образ тестов собирается параллельно в фоне.
   Наблюдаемость (`tempo`, `prometheus`, `alertmanager`, `grafana`,
   `grafana-acl`, `loki`, `alloy`) в e2e-стенде не поднимается — профиль
   `e2e-disabled`; это устраняет флейк Grafana на холодном SQLite. Затем ждёт
   health checks, запускает Playwright-навигацию по Gateway тремя шардами по
   trait `Shard` и гарантированно останавливает стенд после проверки. Логи
   стенда, TRX и тайминги при падении сохраняются артефактом `e2e-diagnostics`.
   GHCR/BuildKit-кеш не используется. Backend mutation testing в PR не запускается
   (он идёт на push в `main` и вручную), чтобы укладывать PR-проверки в 12 минут;
   frontend mutation на PR запускается шардированно и носит информационный характер.
   Измерения, архитектура и ограничения — в
   [`docs/development/e2e-ci-optimization.md`](docs/development/e2e-ci-optimization.md).
6. **`tests / backend coverage`** — после успешных backend-тестов объединяет
   Cobertura-отчёты через ReportGenerator, прикладывает HTML-отчёт и проверяет
   порог **98% методов**.
7. **`tests / frontend coverage`** — меряет покрытие Vitest в `MARS.ClientUi`
   (v8, `--coverage`). Задача report-only: шаг покрытия помечен
   `continue-on-error`, потому что пороги в `vitest.config.ts` — цель, а не
   текущее состояние. Отчёт кладётся артефактом `frontend-coverage-report`.
8. **`ci-summary`** — собирает результаты задач в сводку GitHub Actions и
   комментарий к PR.

Новый backend test project нужно добавить в матрицу `tests`; браузерный проект
`MARS.ClientUi.Tests` остаётся в E2E-задаче и не включается в Coverlet-отчёт.

`.github/workflows/auto-format.yml` — на каждый push в `main` и PR в `main`
прогоняет `dotnet csharpier format .` и **ложит результат в последний коммит
ветки** (`git commit --amend`), а не добавляет отдельный коммит от бота. История
не растёт: остаётся один коммит, у которого автор прежний, коммитер —
`github-actions[bot]`, а в сообщении появляется строка
`Co-authored-by: github-actions[bot]`. Ветка при этом переписывается, поэтому
коммит меняет хеш — сильно вытянутая ветка просто повторит форматирование.

Форматирование наезжает только на `main` и на PR в него, чтобы не трогать
незавершённую работу в feature-ветках. Для PR из форка push невозможен (токен
принудительно read-only) — workflow не падает, форматирование приедет после
merge в `main`. Если ветку увеличил человек параллельно, force-push не
проходит: workflow предупреждает, следующий прогон форматирует поверх чужого
коммита.

Проверки после переписанного коммита запускаются отдельно: push, сделанный
`GITHUB_TOKEN`, не запускает workflow (защита GitHub от рекурсии), поэтому шаг
делает `gh workflow run ci.yml --ref <ветка>`. Если в репозитории задан секрет
`AUTO_FORMAT_TOKEN` (PAT), push идёт им, проверки запускаются сами, а ручной
перезапуск пропускается — так у PR появляются и статусы проверок самого PR.

**Локальная копия `main` после автоформата разъезжается с `origin`.** Это
ожидаемо: коммит переписан, и обычный `git pull --ff-only` упадёт. Перед
следующим пушем:

```bash
git fetch origin && git reset --hard origin/main
```

Локально то же самое:

```bash
dotnet csharpier format .   # отформатировать
dotnet csharpier check .    # только проверить
```

То же обёртками: `scripts/windows/format.ps1` и `scripts/unix/format.sh`
(`-Action format|check`, `--action format|check`). Перед пушем формат обязателен
в любом случае: с переходом на ветки `auto-format.yml` больше не наезжает на
незавершённую работу.

## Публикация образов

E2E-джоба релизного workflow использует тот же быстрый путь, что и CI:
`e2e-build.sh stand`, три шарда `e2e-tests.sh` и диагностику
`e2e-collect-diagnostics.sh` вместо повторной сборки всех образов из исходников
(см. [`docs/development/e2e-ci-optimization.md`](docs/development/e2e-ci-optimization.md)).

Workflow `.github/workflows/release-microservices.yml` по тегу `v*` публикует
каждый сервис в `ghcr.io/rxdcodx/mars-<service>` отдельной задачей. Образы,
входы которых не менялись с предыдущего релизного тега (хэш `mars.build.inputs`),
не пересобираются: новые теги переводятся на существующий digest. Принудительная
пересборка — вход `force_build` у `workflow_dispatch` и флаги
`--force-build`/`-ForceBuild` у локальных release-скриптов. Первый релиз после
включения переиспользования пересоберёт все образы, а переиспользованный образ
сохраняет встроенные `VERSION`/`SHA` прошлой сборки; детали — в
[docs/development/docker-build.md](docs/development/docker-build.md).

Образ получает теги: релизный тег, `sha-<commit>` и `latest`
(только для семантических версий `vX.Y.Z`).

```bash
git tag v1.0.0 && git push origin v1.0.0
```

Перевыпуск под тем же тегом — через `workflow_dispatch` с ручным вводом тега.

Локально то же самое можно сделать без правки тега руками:
`scripts/windows/release.ps1 -Action Tag -Version v1.0.0 -Push` или
`./scripts/unix/release.sh --action tag --version v1.0.0 --push`. Скрипт берёт
список образов из матрицы этого же workflow, проверяет чистоту дерева и то, что
тег не занят, и ставит аннотированный тег.

Флаг `-Push`/`--push` остаётся явным способом включить публикацию. Если его не
передать, интерактивный запуск спрашивает сам: для тега — «Запушить тег в
origin?», для образов — «Запушить образы в registry?». Ответ по умолчанию —
«Нет». Положительный ответ тянет вторую проверку — «Подтвердить публикацию
тега?» или «Подтвердить публикацию в registry?», тоже с «Нет» по умолчанию:
публикация необратима, а повторная публикация под тем же тегом перетирает
образы. С переданным флагом первый вопрос пропускается, но финальное
подтверждение в терминале остаётся.

В неинтерактивном запуске — CI, конвейере, заданном `MARS_NONINTERACTIVE`
(значение не пусто и не равно `0`, `false` или `no`; регистр не важен) —
вопросов нет вовсе: решает только флаг, и без него ничего не публикуется, как
раньше. Пайплайн не ждёт ввода.
Сборка образов без публикации — `release.ps1 -Action Images` /
`release.sh --action images`: в терминале на вопрос о registry отвечают «Нет»,
в неинтерактивном запуске флаг просто не передают.

## Развёртывание из опубликованных образов

После публикации образов стенд можно поднять без сборки из исходников. Тег
версии обязателен: он передаётся флагом `-Tag`/`--tag` или переменной
`MARS_IMAGE_TAG`. Без тега `deploy` завершается ошибкой — шаблона с зашитой
версией больше нет, и молча подняться на старом релизе нельзя.

```bash
cp .env.production.example .env.production
# отредактируйте секреты и пути
./scripts/unix/deploy.sh --tag v1.2.3
# Windows:
# .\scripts\windows\deploy.ps1 -Tag v1.2.3
```

Скрипт скачивает недостающие образы `ghcr.io/rxdcodx/mars-<service>:v1.2.3`
(`pull --policy missing`) и поднимает стенд через `docker-compose.release.yml`
(база подключена через `include`, `up -d --wait` волнами). Явный
`-Action Pull` / `--action pull` обновляет образы из реестра (`--policy always`).
Сборки из исходников здесь нет — `deploy` единственный путь запуска релиза, а
`stack` — единственный, кто собирает. Образы публичные, `docker login` не
требуется.

Смена релизного тега пересоздаёт контейнеры приложений: даже для
переиспользованного образа, слои которого Docker не скачивает заново, они
кратко перезапускаются и показывают новый тег. Инфраструктура, мониторинг и
`lavalink` остаются на закреплённых тегах, `db-init` выполняется при каждом `up`.
Отдельного флага принудительного обновления у `deploy` нет — для этого есть
явное действие `Pull`.

## Архитектурные решения

- **Общие константы.** Все `public`/`internal` `const` из `src` вынесены в `MARS.Shared.Constants`; приватные/локальные константы остаются в типах. Сборка автоматически доступна всем проектам через `Directory.Build.props`, а правило контролируется архитектурным тестом.

- **Один владелец Twitch-подключения.** Только `MARS.TwitchCore` держит IRC/EventSub.
  Остальные сервисы общаются с ним через RabbitMQ, а не открывают второе соединение
  (Twitch отключает более старое).
- **Контракты gRPC.** Все межсервисные вызовы используют typed Protobuf из
  `src/MARS.Shared/MARS.Shared.Contracts/Protos`; JSON-in-bytes и parallel error
  envelopes запрещены. Фасады сервисов предоставляет `IMarsGrpcClient` в
  `MARS.Platform.Infrastructure.Grpc`, а самовызов блокируется в property getter.
  Бизнес-ошибки возвращаются стандартными gRPC-статусами. REST остаётся только
  для браузер/Gateway, SignalR, health, Swagger, OAuth, медиа-URL, внешних
  провайдеров, webhook Alertmanager и AudioController (Windows-хост вне Docker).
- **gRPC — на отдельном порту.** В контейнерах HTTP/1.1 остаётся на `8080`, а
  h2c gRPC слушает `8081`; `AddMarsGrpcHosting()` поднимают сервисы с живыми
  gRPC-контрактами. AudioController вне Docker использует `30695` (REST) и
  `30696` (gRPC). Адреса клиентов берутся из `Grpc:Endpoints`, а не выводом
  «REST-порт + 1». Dev-стенд публикует отдельные `MARS_PORT_*_GRPC`, production —
  только внутреннюю compose-сеть. Ключ межсервисного доступа проверяет глобальный
  `ServiceApiKeyGrpcServerInterceptor`; `ServiceEndpoints` остаётся HTTP-only для
  Swagger/YARP.
- **`IMarsSchemaReady<T>`** — миграции применяются синхронно до `app.Run()`,
  иначе фоновые сервисы успевают обратиться к несуществующим таблицам (42P01).
- **Типизированная шина RabbitMQ.** Публикация выполняется через Wolverine `IMessageBus`, а входящие события обрабатывают автоматически обнаруживаемые `MarsEventListener<T>`. Каждый listener получает отдельную очередь, для сервиса настраивается собственная DLQ. Правила контрактов, discovery, именования и конфигурации описаны в [руководстве по Wolverine](docs/architecture/messaging-wolverine.md).
  показать. Правило «какой рейтинг допустим у какого провайдера» живёт в одном
  она проверяла бы уже не то; безопасность читается из поля `rating`.
  а `latest` менял бы поведение вместе с `docker compose pull`.

Неймспейсы остаются `MARS.*` независимо от имён папок в `src/`.

## MARS.AudioController

Сервис управления громкостью микрофона и микшером приложений. Работает только
на Windows (Core Audio API через NAudio), запускается вручную на хосте докера,
в `docker-compose.yml` не входит.

```bash
# запуск на Windows-хосте
cd src/MARS.AudioController
dotnet run
```

По умолчанию REST слушает `http://localhost:30695`.
Контейнеры обращаются к нему по
`http://host.docker.internal:30695` (переменная `AUDIO_CONTROLLER_URL`,
`extra_hosts` в compose).

### REST API

| Метод | Маршрут | Описание |
|---|---|---|
| GET | `/api/microphone/volume` | Текущая громкость микрофона |
| POST | `/api/microphone/volume/{volume}` | Установить громкость (0.0–1.0) |
| POST | `/api/microphone/volume/max` | Установить максимальную громкость |
| POST | `/api/mixer/mute` | Заглушить аудиосессии приложений |
| POST | `/api/mixer/unmute` | Снять mute |
| GET | `/api/mixer/muted` | Список заглушенных сессий |

### Координация mute

При mute одновременно глушатся три ноги:

1. **Микшер приложений** — `IAudioControllerClient.MuteAsync`.
2. **TTS** — `IMarsGrpcClient.Tts.SetMuteStateAsync`.
3. **Плеер SoundRequest** — `IMarsGrpcClient.SoundRequest.MuteAllAsync`.

Точка входа — хаб `OverlayHub` в MARS.Alerts: методы `MuteAll` и `UnmuteSessions`
вызывают `SoundMuteCoordinator`, который оркестрирует все три ноги.

Команды `!mutesound` и `!unmutesound` в MARS.Commands используют тот же REST-клиент.

### Переменные окружения

| Переменная | Назначение |
|---|---|
| `AUDIO_CONTROLLER_URL` | Адрес REST для контейнеров (`http://host.docker.internal:30695`) |

### Откат

```bash
# остановить сервис
# вручную завершить процесс MARS.AudioController

# пересоздать стенд с новыми env
docker compose down
docker compose --env-file .env.production up -d --build
```
