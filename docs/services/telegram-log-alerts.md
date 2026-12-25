# Правила логов и алерты в Telegram

Руководство описывает, как устроена доставка критичных логов в Telegram через Loki, Grafana Alerting и Alertmanager, и как правильно настраивать правила: какие логи отправлять, какие не отправлять, как проверить правило и что переживает перезапуск стека. Источник истины — `infrastructure/grafana/apply-folder-permissions.py`, `infrastructure/grafana/datasources/alertmanager.yml`, `infrastructure/alertmanager/alertmanager.yml`, `infrastructure/alloy/config.alloy` и тесты `tests/MARS.Gateway.Tests`.

## 1. Как логи попадают в Telegram

Путь записи:

```text
ILogger → Serilog → OTLP → Alloy → Loki
                                   ↓
                       Grafana Alerting (LogQL)
                                   ↓
                       внешний Alertmanager
                                   ↓
                     MARS.Telegram → Telegram
```

- Сервисы пишут через `ILogger`/`IBusinessActivityLogger`; Serilog отправляет записи по OTLP gRPC в Alloy.
- Alloy раскладывает атрибуты записи в метки Loki и пишет raw-текст в Loki. Настройка — `infrastructure/alloy/config.alloy`; после её изменения нужен перезапуск Alloy.
- Grafana оценивает правила алертинга по Loki и отправляет алерты во внешний Alertmanager (`infrastructure/grafana/datasources/alertmanager.yml`).
- Alertmanager группирует алерты и отправляет их в `MARS.Telegram` (`POST /api/internal/telegram/alerts`), а `MARS.Telegram` — в чат из `TELEGRAM_LOG_CHAT_ID` (если он пуст — в `TELEGRAM_ADMIN_ID`).
- Для лог-алертов `MARS.Telegram` не пересылает каждый firing-webhook: раз в `MARS_LOG_ALERT_PERIOD` (по умолчанию `12h`) фоновая служба читает активные лог-алерты из `Alertmanager /api/v2/alerts` и отправляет одну сводку за период. Resolved-уведомления и обычные Prometheus-алерты приходят сразу.

### Метки и текст записи в Loki

| Поле | Откуда | Примеры и особенности |
|---|---|---|
| `container` | имя compose-службы | `twitch-core`, `gateway`, `media-storage`, `commands` |
| `level` | `LogLevelEnricher` | `Verbose`, `Debug`, `Information`, `Warning`, `Error`, `Fatal` |
| `category` | `SourceContext` (`ILogger<T>`) | `MARS.MediaStorage.Api.Rest.Controllers.LoggerTestController` |
| `activity_*` | `IBusinessActivityLogger` | `activity_category`, `activity_action`, `activity_outcome`, `activity_platform` |
| `service_name`, `job`, `exporter` | OTLP-ресурс | служебные метки Alloy/Serilog |

Текст записи (`body`) — rendered message; если у записи есть исключение, в тело также дописываются `exception.message` и `exception.stacktrace`, поэтому по ним работают фильтры `|=`/`|~` и ссылка в Grafana Explore показывает причину ошибки.

> Для `MARS.YouTube` метка `container` исторически равна `you-tube` (см. `ComposeServiceNames`). Проверяйте фактическое значение через Explore, а не угадывайте.

## 2. Где настраивать правила

Правила живут в Grafana, папка `MARS`, группа `MARS logs`. Открыть их можно через Grafana:

- через Gateway: `http://localhost:${MARS_PORT_GATEWAY}/grafana/` → **Alerting → Alert rules → MARS → MARS logs**;
- на dev-стенде Grafana также доступна напрямую на `MARS_PORT_GRAFANA`;
- для редактирования нужна роль администратора Grafana (`GRAFANA_PASSWORD`); анонимный доступ и роль Viewer — только просмотр.

### Bootstrap и перезапуск

При старте контейнера `grafana-acl` выполняет `infrastructure/grafana/apply-folder-permissions.py`:

1. выдаёт роли Viewer право View на папку `MARS`;
2. переключает Grafana на внешний Alertmanager (`alertmanagersChoice=external`);
3. создаёт или обновляет встроенные правила `MarsLogError` и `MarsTelegramFatalLog` по их UID с `X-Disable-Provenance: true`.

Важно:

- **Встроенные правила перезаписываются при каждом запуске `grafana-acl`.** Правка `MarsLogError`/`MarsTelegramFatalLog` в UI действует до следующего перезапуска контейнера `grafana-acl` (например, `stack.ps1 -Action Up` или пересоздания сервиса). Для постоянного изменения встроенного правила правьте массив `definitions` в `infrastructure/grafana/apply-folder-permissions.py`.
- **Собственные правила**, созданные в UI под другим именем/UID, bootstrap не трогает — они хранятся в томе `grafana_data` и переживают перезапуск.
- После правки bootstrap-скрипта перезапустите `grafana-acl` или весь стек; изменения правил применяются без перезапуска сервисов MARS.

### Где что менять

| Что | Файл / место |
|---|---|
| Встроенные правила и их UID | `infrastructure/grafana/apply-folder-permissions.py`, `seed_alert_rules` |
| Внешний Alertmanager как приёмник Grafana | `infrastructure/grafana/datasources/alertmanager.yml` |
| Маршрут, группировка и повторы Alertmanager | `infrastructure/alertmanager/alertmanager.yml` |
| Период сбора ошибок и отправки сводки | `MARS_LOG_ALERT_PERIOD` в `.env` (`12h`, `30m`, `1d`) |
| Периодическая сводка в Telegram | `TelegramLogAlertDigestService` в `MARS.Telegram` |
| Метки Loki и transform исключений | `infrastructure/alloy/config.alloy` |
| Чат для алертов | `TELEGRAM_LOG_CHAT_ID` в окружении `MARS.Telegram` |
| Проверки конфигурации и bootstrap | `tests/MARS.Gateway.Tests/ObservabilityStackTests.cs`, `GrafanaProvisioningScriptTests.cs` |

## 3. Встроенные правила по умолчанию

### `MarsLogError`

Ловит `Error`/`Fatal` всех сервисов, кроме `MARS.Telegram`:

```logql
sum by (container, level, category) (
  count_over_time({container!="telegram", level=~"Error|Fatal"}[12h])
)
```

- окно — `MARS_LOG_ALERT_PERIOD` (по умолчанию `12h`), порог — больше 0;
- `Warning` и ниже по умолчанию не отправляются;
- каждый набор `container/level/category` становится отдельным инстансом алерта;
- аннотации содержат сервис, категорию, количество записей и ссылку на Grafana Explore с готовым LogQL-запросом; в начале сообщения печатается статистика группы (уровень, службы и число записей) и общая ссылка на все ошибки за час.

### `MarsTelegramFatalLog`

Отдельное правило только для `Fatal` самого `MARS.Telegram`:

```logql
sum by (container, level, category) (
  count_over_time({container="telegram", level="Fatal"}[12h])
)
```

Оно нужно, потому что общее правило исключает `telegram`: ошибка доставки в Telegram не должна сама порождать новый алерт в Telegram. При необходимости ошибки `MARS.Telegram` можно расширять отдельными правилами осознанно.

### Доставка и группировка

- Маршрут и получатель — `infrastructure/alertmanager/alertmanager.yml`, receiver `telegram`, webhook `http://telegram:8080/api/internal/telegram/alerts`.
- `group_by`: только `alertname`; все ошибки всплеска приходят одним сообщением, а службы, уровни и счётчики перечисляются в его статистике. Больше 10 алертов в сообщение не влезает: лишние сворачиваются в «(+N ещё)», детали доступны по ссылке Explore.
- `group_wait: 10s`, `group_interval: 5m`, `repeat_interval: 4h`; эти поля управляют доставкой resolved- и обычных Prometheus-алертов. Для лог-алертов firing-webhook только подтверждается и в чат не пересылается.
- Сводка лог-алертов уходит раз в `MARS_LOG_ALERT_PERIOD` (по умолчанию `12h`) по границам периода от Unix epoch UTC (для `12h` — 00:00 и 12:00 UTC): `MARS.Telegram` запрашивает активные лог-алерты (`alert_type=log`) из `Alertmanager /api/v2/alerts`, группирует службы/уровни и отправляет одно сообщение. Если активных ошибок нет — сообщение не отправляется; после перерыва в 12 часов старая запись перестаёт быть активной.
- В сообщении лог-алерта остаются только шапка (`Алерт`, `Уровень`, `Службы`, всего записей) и ссылка «Все ошибки за `<период>`»; блоки `summary`/`description`/`Grafana Explore`/`С … UTC` по каждой категории не печатаются. Детали открываются по ссылке Explore.
- `send_resolved: true` — при снятии лог-алерта приходит краткое «Восстановлено» с той же статистикой и ссылкой; обычные алерты сохраняют полные аннотации.
- Секрет `X-Api-Key` для webhook Alertmanager читается из файла `/run/secrets/alertmanager_service_api_key`, а не из репозитория.

## 4. Как создать или изменить правило в Grafana

1. Откройте **Alerting → Alert rules → New alert rule** (или выберите существующее правило в группе `MARS logs`).
2. Источник данных — **Loki** (`uid: loki`).
3. В запросе `A` укажите LogQL. Для правил по логам используйте агрегат с группировкой по меткам, которые должны попасть в алерт и в ссылку Explore:
   ```logql
   sum by (container, level, category) (
     count_over_time({level=~"Error|Fatal"}[1m])
   )
   ```
   Не добавляйте в `sum by` текст сообщения или пользовательские данные — это создаёт лишнюю кардинальность.
4. Добавьте выражение `B`: **Reduce**, функция `Last`, вход — `A`.
5. Добавьте выражение `C`: **Threshold**, условие `Is above 0`, вход — `B`.
6. В условии правила (`Condition`) выберите `C`, задайте `For` (обычно `0s`), «No data» — `OK`, «Error» — `OK` для правил по логам.
7. Задайте статические labels, например `severity=critical` и `alert_type=log`. Динамические метки (`container`, `level`, `category`) приходят из результата запроса.
8. В аннотациях используйте шаблоны:
   - `{{ $labels.container }}`, `{{ $labels.category }}`, `{{ $labels.level }}`;
   - `{{ $values.B }}` — счётчик записей после Reduce (не `{{ $value }}`).
9. Сохраните правило. Сервисы MARS перезапускать не нужно: изменение подхватится на следующем цикле оценки правил Grafana.

> Не используйте цепочку `classic_conditions`: в Grafana 10.2 она схлопывает серии в один инстанс и теряет метки `container`/`level`/`category`, из-за чего ломаются `$labels`, группировка Alertmanager и Explore-ссылка. Рабочая схема — `reduce` + `threshold` с условием `C`.

### Готовая Explore-ссылка в аннотации

В встроенных правилах ссылка собирается шаблоном с `urlquery` и метками алерта; итоговый URL ведёт в Explore с запросом:

```logql
{container="media-storage", level="Error", category="MARS.MediaStorage.Api.Rest.Controllers.LoggerTestController"}
```

Если вы меняете группировку запроса или названия меток, обновите аннотацию `description` вместе с запросом — иначе ссылка будет искать не то.

Telegram не делает кликабельными inline-ссылки с хостом без точки (`localhost`): сущность `text_link` молча снимается сервером, и остаётся обычный текст. Поэтому `TelegramAlertFormatter` подменяет хост `localhost` на `127.0.0.1` в ссылке Grafana Explore; адрес с доменом уходит как есть.

## 5. Чёрный список: что не отправлять

Чёрный список — это исключения в общем правиле (или в вашем собственном правиле-ловушке). Примеры:

### Исключить категорию

Добавьте отрицательный матч по метке `category` в селектор:

```logql
sum by (container, level, category) (
  count_over_time({
    container!="telegram",
    level=~"Error|Fatal",
    category!~"MARS\\.Twitch\\..*Noise.*"
  }[1m])
)
```

### Исключить сервис целиком

```logql
{container!~"telegram|some-noisy-service", level=~"Error|Fatal"}
```

### Исключить сообщение или стектрейс по тексту

Фильтры по строке ставятся после селектора и работают по телу записи, включая исключение:

```logql
sum by (container, level, category) (
  count_over_time({
    container!="telegram",
    level=~"Error|Fatal"
  } != "ожидаемое сообщение" !~ "таймаут.*ожидаем" [1m])
)
```

### Не отправлять `Warning`

Встроенное правило уже ловит только `Error|Fatal`. Если вы добавили `Warning` в своё правило и хотите его замьютить для части сервисов, используйте отдельный селектор `level!="Warning"` или сузьте `category`/`container`.

## 6. Белый список: отправлять только выбранное

В Grafana нет отдельного переключателя «режим белого списка» — режим выражается правилами:

1. Для сервиса, которому нужен белый список, уберите его из общего правила `MarsLogError` (`container!~"telegram|youtube"`) — постоянно это делается правкой `definitions` в bootstrap-скрипте, временно можно поправить правило в UI.
2. Создайте отдельное правило (в UI или в bootstrap-скрипте) с явным списком категорий/сообщений/уровней:

```logql
sum by (container, level, category) (
  count_over_time({
    container="you-tube",
    category=~"MARS\\.YouTube\\..*",
    level=~"Warning|Error|Fatal"
  } |= "нужная ошибка" [1m])
)
```

3. Настройте те же `reduce → threshold > 0`, labels и аннотации, что и у встроенного правила.
4. Чтобы получать выбранные предупреждения, явно добавьте `level="Warning"` (или `level=~"Warning|Error|Fatal"`) в правило.

Такой подход даёт и чёрный, и белый список на одних и тех же механизмах: исключения в общем правиле и отдельные правила для сервисов/категорий.

## 7. Проверка

### В Grafana

- Откройте правило и нажмите **Preview** — должны появиться серии с ожидаемыми `container`, `level`, `category` и значением счётчика.
- Проверьте состояние правила на странице **Alerting → Alert rules** после появления тестовых логов.

### Локально на dev-стенде

На dev-стенде порты инфраструктуры опубликованы (база `MARS_PORT_BASE=6001`):

```bash
# тестовая ошибка от MediaStorage
curl -X POST http://localhost:6013/api/LoggerTest/test-exception

# активные алерты Alertmanager
curl http://localhost:6035/api/v2/alerts

# лог в Loki с меткой category и текстом исключения
# (порт Loki — MARS_PORT_LOKI, на dev это 6025)
```

Для проверки через UI:

1. `docker compose logs grafana-acl` — в конце должно быть `ok: Viewer -> View на папку 'MARS'` без ошибок.
2. Откройте Grafana → **Alerting → Alert rules**, убедитесь, что правила `MarsLogError`/`MarsTelegramFatalLog` есть в папке `MARS`.
3. Отправьте тестовую ошибку и через 1–2 минуты проверьте активные алерты в Alertmanager; в сообщении должны быть сервис, категория, счётчик и рабочая ссылка Explore.
4. Реальная доставка в Telegram зависит от `TELEGRAM_BOT_TOKEN` и `TELEGRAM_LOG_CHAT_ID`: без токена алерт остановится на Alertmanager, это ожидаемо для dev-стенда.

### Автотесты

После изменения bootstrap-скрипта, Alloy или Alertmanager запустите:

```powershell
.\scripts\windows\test.ps1 -Project MARS.Gateway.Tests -FilterClass "*GrafanaProvisioningScriptTests*"
.\scripts\windows\test.ps1 -Project MARS.Gateway.Tests -FilterClass "*ObservabilityStackTests*"
```

## 8. Ограничения и правила безопасности

- Grafana/Loki-алерт отправляет **сводку** (уровень, службы, количество записей за окно `MARS_LOG_ALERT_PERIOD` и ссылку на Explore), а не произвольную строку лога или полный стектрейс. Для деталей используется ссылка Explore.
- Аннотации алерта попадают в Telegram: не добавляйте в `summary`/`description` токены, пароли, персональные данные и произвольные DTO. Ограничивайтесь метками и счётчиками.
- `category` — метка с умеренной кардинальностью (классы/категории логгеров). Не добавляйте в метки произвольный текст сообщений; для текста используйте фильтры `|=`/`|~`/`!=`/`!~`.
- Для логов инфраструктуры и записей без `ILogger` метка `category` может отсутствовать — в правилах для них опирайтесь на `container` и `level`, а в аннотациях предусмотрите отсутствующее значение.
- Не удаляйте `MARS.Telegram` из общего правила без отдельного правила для его критичных ошибок: иначе сбой доставки останется без уведомления. И наоборот, не добавляйте `telegram` в общее правило без необходимости — это создаёт петлю уведомлений.
- Изменение набора меток Loki требует правки `infrastructure/alloy/config.alloy` и перезапуска Alloy; после этого проверьте, что новые метки попали в правила и тесты.
