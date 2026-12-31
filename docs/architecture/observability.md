# Наблюдаемость MARS

Обзор стека наблюдаемости MARS: метрики, логи, трейсы, дашборды и алерты, их порты, тома и особенности Tempo. Источник истины: `docker-compose.yml`, `docker-compose.dev.yml`, `infrastructure/tempo/tempo.yaml`, `infrastructure/prometheus/prometheus.yml`, `infrastructure/prometheus/alerts`, `infrastructure/alloy/config.alloy`, `infrastructure/loki/loki-config.yml`, `infrastructure/grafana`, `infrastructure/alertmanager/alertmanager.yml` и тесты `tests/MARS.Gateway.Tests/ObservabilityStackTests.cs` и `GrafanaProvisioningScriptTests.cs`.

## Стек и панели

Grafana служит основным интерфейсом наблюдаемости. Главная страница `MARS.ClientUi` (маршрут `/`) работает как внутренняя операционная панель: она читает метрики Prometheus и статусы контейнеров через Admin, журнал бизнес-активностей из Loki и ссылается на дашборды Grafana. Полный журнал доступен на `/activity`, устройство журнала описано в [Бизнес-логирование в MARS](business-activity-logging.md).

| Компонент | Назначение | Внутри сети | Порт на хосте (dev) |
|---|---|---|---|
| Prometheus | Сбор метрик сервисов, Tempo, Lavalink и cAdvisor; принимает производные метрики трейсов по Remote Write | `9090` | `MARS_PORT_PROMETHEUS` |
| Loki | Хранение логов | `3100` | `MARS_PORT_LOKI` |
| Tempo | Приём и хранение трейсов, HTTP API | `3200` | `MARS_PORT_TEMPO_HTTP` |
| Alloy | Приём OTLP-логов приложений и чтение stdout инфраструктуры; UI и OTLP | `12345`, `4317` | `MARS_PORT_ALLOY`, `MARS_PORT_ALLOY_OTLP` |
| Grafana | Дашборды `mars-services`, `mars-logs`, `mars-overview` и правила алертов | `3000` | `MARS_PORT_GRAFANA` |
| Alertmanager | Маршрутизация и группировка алертов | `9093` | `MARS_PORT_ALERTMANAGER` |
| cAdvisor | CPU и память Docker-контейнеров | `8080` | не публикуется |

Grafana публикуется через Gateway по пути `/grafana` (`GF_SERVER_SERVE_FROM_SUB_PATH`). С главной страницы ведут ссылки на дашборды, анонимный Viewer открывает их без формы входа. Адрес для редиректов задаёт `GRAFANA_ROOT_URL`. На стенде разработки порт `MARS_PORT_GRAFANA` доступен напрямую. Контейнер `grafana-acl` при старте выдаёт Viewer право просмотра папки `MARS`, включает внешний Alertmanager и создаёт встроенные правила алертов.

Метрики приложений идут через `prometheus-net` и мост для собственных `MARS.*` meters. Трейсы идут через OpenTelemetry в Tempo по `Otlp__Endpoint` (`tempo:4317`). Tempo строит из входящих спанов `span-metrics` и `service-graphs` и отправляет ряды в Prometheus через Remote Write; собственные метрики Tempo дополнительно собираются отдельной задачей `tempo`. Задача `lavalink` собирает метрики узла с его основного порта, задача `mars-local` читает файлы из `data/prometheus-local` для сервисов, запущенных на хосте.

Логи доставляет Grafana Alloy. Сервисы пишут структурированные записи через Serilog: технические записи идут в `stdout` и отправляются по OTLP gRPC в Alloy; инфраструктурные контейнеры Alloy читает через Docker-демон. Конфигурация лежит в `infrastructure/alloy/config.alloy`: она фильтрует контейнеры по compose-проекту `mars`, поэтому в Loki не попадает мусор с машины, а метка `container` содержит имя сервиса (`twitch-core`, `gateway` и так далее). Бизнес-активности пишутся через `IBusinessActivityLogger` и попадают в Loki с метками `level`, `activity_action`, `activity_platform` и `activity_outcome`. Новый сервис не требует правок доставки логов.

Если логи не появляются, проверьте `docker compose logs alloy`, затем UI Alloy и компонент `loki.source.docker.mars` на вкладке Graph. Alloy читает Docker-демон через смонтированный `/var/run/docker.sock` в режиме `:ro`. Свои логи Alloy тоже доставляет в Loki; чтобы отключить, добавьте правило `drop` по контейнеру в `config.alloy`.

Seq в стеке нет: логи смотрятся в Grafana Explore → Loki.

## Tempo вместо Jaeger

Tempo заменил Jaeger, потому что health-check datasource Jaeger в Grafana 10.x отдавал 500 (`[plugin.unavailable]`), а Tempo служит штатным источником трейсов у Grafana. Конфиг лежит в `infrastructure/tempo/tempo.yaml`: монолитный режим (`-target=all` по умолчанию), локальный backend, `block_retention: 24h`.

Особенности, которые стоит знать:

- **Трейсы находятся в поиске не сразу.** Jaeger держал их в памяти, Tempo сначала пишет в WAL, потом собирает блок. Первый запрос `/api/search` может вернуть 0, через минуту трейс находится.
- **Service map и node graph строятся из метрик Tempo.** Для этого включены processors `span-metrics` и `service-graphs`, Tempo пишет их в Prometheus через Remote Write. Уже сохранённые до включения генератора трейсы не обрабатываются задним числом, проверять нужно на новых запросах.
- **Trace → logs сопоставляется по сервису и времени.** Alloy экспортирует ресурсный `service.name` как Loki label `service_name`, а Tempo datasource использует то же имя и временное окно ±2 секунды. Фильтр по TraceId выключен: он не индексируется в Loki как label и создавал бы высококардинальные потоки. Обратная ссылка logs → trace отдельно не настроена.

В Tempo 3.x нет блоков `ingester` и `compactor`, их заменили `live_store` и `backend_scheduler`; конфиг из документации Tempo 2.x на версии 3.1 не подходит. Проверить конфиг без запуска стека:

```bash
docker run --rm -v "$PWD/infrastructure/tempo/tempo.yaml:/etc/tempo/tempo.yaml:ro" \
  grafana/tempo:3.1.0 "-config.file=/etc/tempo/tempo.yaml"
```

Без флага `-config.file` Tempo стартует и падает на `unknown backend ""`: пути конфига по умолчанию в образе нет.

## Тома и закреплённые образы

Данные наблюдаемости переживают рестарт: у Grafana том `grafana_data`, у Loki `loki_data`, у Alloy `alloy_data` (позиции чтения), у Tempo `tempo_data` (WAL и блоки), у Prometheus `prometheus_data`, у Alertmanager `alertmanager_data`.

Образы инфраструктуры закреплены по тегам в `docker-compose.yml`: `grafana/tempo:3.1.0`, `grafana/alloy:v1.20.1`, `prom/prometheus:v2.48.0`, `grafana/loki:2.9.0`, `grafana/grafana:10.2.0`, `prom/alertmanager:v0.28.1`, `ghcr.io/google/cadvisor:v0.61.1`. У Alloy тег с префиксом `v`: без него образ в Docker Hub не находится.

## Алерты и уведомления в Telegram

Сервисные логи доставляются в Loki через OTLP и Alloy. Критичные записи (`Error`/`Fatal`) всплывают как алерты Grafana (правила `MarsLogError` и `MarsTelegramFatalLog` в папке `MARS`), которые Alertmanager доставляет в Telegram через `MARS.Telegram`. `TELEGRAM_LOG_CHAT_ID` используется для уведомлений: cookie-уведомлений (например, YouTube) и алертов Grafana. Журнал бизнес-активностей идёт в Loki.

Как устроены правила, чёрные и белые списки, доставка и проверка, описано в [Правила логов и алерты в Telegram](../services/telegram-log-alerts.md). Подключение бота и диагностика описаны в [Подключение бота к Telegram](../services/telegram-bot-connection.md).

## Проверка после подъёма

На стенде разработки с базой `6001` порты инфраструктуры опубликованы на хост:

```bash
curl -s localhost:6024/api/health
curl -s "localhost:6025/loki/api/v1/labels"
curl -s localhost:6020/ready
curl -s "localhost:6023/api/v1/targets" | head -c 200
curl -s "localhost:6023/api/v1/query?query=traces_spanmetrics_calls_total"
curl -s "localhost:6023/api/v1/query?query=traces_service_graph_request_total"
```

Grafana через Gateway открывается по адресу `http://localhost:${MARS_PORT_GATEWAY}/grafana/`; на стенде разработки доступен и прямой порт `MARS_PORT_GRAFANA`.
