# Бизнес-логирование в MARS

Это руководство описывает действующую реализацию MARS Dashboard и единого
журнала бизнес-активностей. Источник истины для поведения — код
`MARS.Shared.Kernel.Observability`, `MARS.Platform.Infrastructure.Observability.Logging`,
`MARS.Admin.Api` и тесты затронутых сервисов.

## 1. Где находится реализация

| Зона ответственности | Проект и файлы |
|---|---|
| Абстракция и модель | `src/MARS.Shared/MARS.Shared.Kernel/Observability/IBusinessActivityLogger.cs`, `BusinessActivity.cs`, `BusinessActivityOutcome.cs`, `BusinessActivityLevel.cs` |
| Реализация на Serilog и регистрация | `src/MARS.Platform/MARS.Platform.Infrastructure.Observability.Logging/BusinessActivityLogger.cs`, `SerilogExtensions.cs`, `LogLevelEnricher.cs` |
| Подключение в сервисах | `src/MARS.Platform/MARS.Platform.Infrastructure.Hosting/Extensions/WebApplicationBuilderExtensions.cs` через `AddMarsDefaults` |
| Чтение журналов | `src/MARS.Admin/MARS.Admin.Api/Services/LokiLogQueryService.cs`, `src/MARS.Admin/MARS.Admin.Application/Services/Logging/ILogQueryService.cs` |
| Dashboard API/UI | `src/MARS.Admin/MARS.Admin.Api/Controllers/DashboardController.cs`, `src/MARS.ClientUi/src/pages/WelcomePage`, `src/MARS.ClientUi/src/pages/ActivityPage` |
| Конфигурация Alloy/Loki | `infrastructure/alloy/config.alloy`, `infrastructure/loki/loki-config.yml` |

Новый сервис получает `IBusinessActivityLogger` автоматически через
`AddMarsDefaults`. Прямые зависимости на `MARS.Admin`, Loki или PostgreSQL из
сервисов не добавляются.

## 2. Что считается бизнес-активностью

Бизнес-активность — значимое изменение состояния или пользовательское действие:
сообщение в чате, команда, награда, вайфу-ролл, звуковой запрос, изменение
табло, административное действие. Обычные технические записи, health checks,
heartbeat-ы и прогресс воспроизведения в этот журнал не пишутся.

Текущее покрытие:

| Сервис | Покрытые действия |
|---|---|
| `MARS.Twitch` | сообщения в чат и авто-сообщения, редемпшены и возвраты наград, мини-игры, OAuth/обновление токена, синхронизация наград канала, PuntoSwitcher, пересылка Tekken-стримов, hello-video |
| `MARS.Commands` | запрос/выполнение/отклонение/ошибка команды, durable outbox, пользовательский жизненный цикл скачивания медиа, Tekken frame data |
| `MARS.WaifuGacha` | роллы вайфу/Miku/Fumo/Frog, брак и развод, добавление супруга и VIP-дроп, коллекции и гарантии, Miku Monday, авто-приветствие, годовщина свадьбы |
| `MARS.Scoreboard` | обновление табло и смена видимости |
| `MARS.Alerts` | подтверждение/сбой воспроизведения оверлея, окно массового возврата, возврат награды Miku Monday |
| `MARS.SoundRequest` | очередь и отмена треков/плейлистов, управление воспроизведением, mute плеера |
| `MARS.TTS` | озвучка сообщения, mute/громкость, фильтр и переназначение голоса |
| `MARS.Discord` | TTS-релей, `/play`, slash-команды и interaction, голосовые каналы и gateway, правила замены ссылок, пересылка команд |
| `MARS.Telegram` | метрики бота, PyroAlerts, членство в донатном чате, пауза приёма PyroAlerts, лента случайных мемов |
| `MARS.MediaStorage` | файловые операции и корзина, замена файла, git-синхронизация, админка случайных мемов, прогрев YouTube-кэша |
| `MARS.Admin` | изменение/удаление/перезагрузка переменных окружения (без значений), root state |
| `MARS.Steam` | подключение/отключение аккаунта и ошибки входа, CRUD стримеров и целей, приглашение цели в друзья (`target-friend-invite`) |
| `MARS.Tekken` | трекинг цели, бои/очки ранга/персонаж, ошибки и восстановление опроса, управление интервалом |
| `MARS.Settings` | CRUD правил замены ссылок и общий выключатель |
| `MARS.Shikimori` | выдача случайного тайтла и сохранение персонажа |
| `MARS.YouTube` | скачивание медиа, сохранение/удаление managed cookies, перепроверка cookies, управление userscript cookies |
| `MARS.Modules.Alerts` | сохранение ADHD-раскладки |
| `MARS.OBS` | подключение, скриншот, заморозка и pause-сцена |
| `MARS.AudioController` | mute/unmute аудио-сессий и громкость микрофона |

Жизненный цикл задач скачивания медиа принадлежит `MARS.Commands`, а
`MARS.MediaStorage` отвечает за файловые операции и исходы прогрева. Переходы
брака/супругов/VIP логирует `MARS.WaifuGacha`, `MARS.Alerts` пишет только
уникальные для него события возврата. Членство в донатном чате пишется в
`PyroAlertsAccessService.ApplyMembershipAsync` один раз при фактическом
изменении доступа.

Остальные сервисы подключаются к этому API при изменении их кода. Новые
бизнес-действия в затронутом сервисе должны сопровождаться записью через
`IBusinessActivityLogger`.

## 3. Формат записи

В консоли, файле и Loki запись имеет вид:

```text
[MARS.Twitch][Nickname] отправил сообщение: "привет"
[MARS.Commands][Nickname] вызвал команду !roll
[MARS.Scoreboard][system] обновил табло: Match title
```

`ServiceName` и trace ID добавляются общей настройкой Serilog. Автор передаётся
в `ActorDisplayName`, а не вручную встраивается в имя сервиса.

Пример использования:

```csharp
businessActivity.Log(
    new BusinessActivity
    {
        Category = "chat",
        Action = "message-sent",
        Outcome = BusinessActivityOutcome.Succeeded,
        ActorType = "service",
        ActorDisplayName = "MARS.Twitch",
        Platform = "Twitch",
        SubjectType = "channel",
        SubjectId = channel,
        Summary = $"отправил сообщение в чат: \"{message.Message}\"",
    }
);
```

Стабильные поля:

- `Category` — широкая предметная область: `chat`, `command`, `reward`, `waifu`,
  `scoreboard`, `discord-tts-relay`, `sound-request`, `tts`, `media-storage`,
  `twitch-reward` и другие сервисные категории.
- `Action` — стабильное действие в kebab-case: `message-sent`,
  `command-requested`, `waifu-rolled`.
- `Outcome` — `Accepted`, `Succeeded`, `Rejected`, `Failed`, `Cancelled`.
- `Level` — по умолчанию `Information`. Обычный бизнес-отказ пишется как
  `Information + Rejected`, чтобы не создавать операционные алерты. Системная
  ошибка пишется как `Error + Failed`.

## 4. Правила безопасности и кардинальности

- Секреты, токены, verification codes, OAuth codes, значения environment variables,
  произвольные request DTO и полные файловые пути не логируются.
- Тексты сообщений и пользовательские данные логируются только при явной
  необходимости и только для внутренней панели. Текст обрезается до 2000 символов.
- В Loki labels попадают только низкокардинальные поля: `level`, `category`,
  `activity_action`, `activity_category`, `activity_platform`, `activity_outcome`,
  `container`, `service.name`. `category` выводится из `SourceContext` (имя
  класса-логгера), поэтому в него не должны попадать идентификаторы запросов,
  пользователей и другие высококардинальные значения.
- В метки Prometheus-счётчика попадают только низкокардинальные поля:
  `service`, `category`, `action`, `outcome`, `platform`.
- `actor_id`, `actor_display_name`, `subject_id`, correlation ID и тексты не
  становятся labels.
- Бизнес-активность записывается один раз в авторитетной точке перехода
  состояния, а не на каждом REST/gRPC/SignalR входе.

## 5. Loki и метки

Сервисы отправляют логи через Serilog по OTLP gRPC в Alloy; инфраструктура
читается Alloy из stdout контейнеров. Alloy превращает атрибуты записи в метки
Loki. После изменений конфигурации Alloy нужно перезапустить.

Метки, используемые MARS Dashboard:

- ресурсные: `container`, `service.name`;
- атрибуты записи: `level`, `category`, `activity_action`, `activity_category`,
  `activity_platform`, `activity_outcome`.

Также `LogLevelEnricher` добавляет `level` ко всем записям, поэтому технические
логи можно фильтровать без разбора текста.

### Prometheus-метрики

`BusinessActivityLogger` рядом с записью в лог инкрементирует счётчик
`mars_business_activities` (метр `MARS.BusinessActivity`), который через
`OpenTelemetryPrometheusBridge` попадает в `/metrics` каждого сервиса.
Метки счётчика: `service` (логическое имя сервиса, совпадает с `service.name`
в логах), `category`, `action`, `outcome`, `platform`.

Панели Grafana:

- `mars-services` — секция «Бизнес-активности» с рейтом, отказами/ошибками,
  разрезами по действиям и исходам, таблицей топа действий и Loki-лентой
  последних активностей выбранного сервиса (`$instance`, `$activity_category`,
  `$activity_action`, `$activity_outcome`);
- `mars-overview` — сводные графики рейта бизнес-активностей и
  отказов/ошибок в разрезе `service`;
- `mars-logs` — журнал и логи для детального разбора.

## 6. Dashboard API

Внутренние endpoints:

- `GET /api/Dashboard/overview` — статусы сервисов, инфраструктура, подключения,
  активные алерты, метрики; отдаётся готовый снимок с фоновым прогревом.
- `GET /api/Dashboard/activities` — бизнес-активности из Loki; фильтры `service`,
  `type`, `category`, `platform`, `outcome`, `search`, `hours`, `limit`.
- `GET /api/Dashboard/activity-stats` — статистика по действиям, сервисам,
  платформам, timeline и активным авторам.
- `GET /api/Dashboard/metrics/history` — история CPU/RAM/GC из Prometheus.

Полный журнал открывается на `/activity`, мини-версия — в модалке главной.
Ссылки на дашборды Grafana строятся как `/grafana/d/mars-logs` и
`/grafana/d/mars-services`.

Legacy endpoints `/api/Dashboard/events` и `/api/Dashboard/event-stats` сохранены
для совместимости со старыми записями `EventLogs`.

## 7. Доступ

Dashboard — внутренняя панель. Gateway подставляет межсервисный ключ только для
маршрутов с метаданными `MARS.ServiceApiKey=true`. Ключ не отправляется в
браузер и не должен попадать в клиентский бандл. Доступ контролируется на уровне
внутренней сети, VPN или ingress.

## 8. Адрес Loki

Адрес задаётся конфигурацией:

- `Loki:Url` или `Loki:BaseUrl`;
- при пустом значении и наличии `MARS_PORT_LOKI` используется
  `http://localhost:{port}`;
- иначе используется `http://loki:3100`.

Loki хранит логи до 168 часов. Dashboard ограничивает период выборки до 7 дней.
Статистика активностей рассчитывается по последним 5000 записям периода.

## 9. Проверка после изменений

- Открыть `/` и `/activity` без `401`; `/welcome` редиректит на `/`.
- Убедиться, что в собранном JS нет сервисного API-ключа.
- Вызвать бизнес-действие и увидеть его в мини-ленте главной и на `/activity`
  в формате `[MARS.Service][Actor] ...`.
- Открыть `/grafana` без формы входа: анонимный Viewer видит дашборды
  `mars-overview`, `mars-services` и `mars-logs`.
- Проверить в `/metrics` сервиса счётчик `mars_business_activities` с метками
  `service`, `category`, `action`, `outcome`, `platform` после вызова действия.
- Открыть `mars-services` для сервиса и увидеть панели «Бизнес-активности» и
  Loki-ленту последних активностей; на `mars-overview` — графики по сервисам.
- Проверить, что в Loki появилась метка `activity_category` после рестарта Alloy.
- При отключении Loki/Prometheus/Alertmanager соответствующие секции показывают
  «недоступно», остальные продолжают работать.
- Проверить тёмную тему и мобильный экран.

## 10. Связанные документы

- [Межсервисные события: Wolverine + RabbitMQ](messaging-wolverine.md) — typed
  pub/sub. Бизнес-логи не дублируют RabbitMQ-события и не используют
  универсальный event с полем `kind`.
- [Наблюдаемость MARS](observability.md) — стек наблюдаемости и порты.
