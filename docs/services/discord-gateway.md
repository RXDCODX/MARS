# Discord Gateway: переподключение, проверка техканала и диагностика

Устойчивость подключения бота `MARS.Discord` к Discord gateway, проверка технического канала, догон замены ссылок после переподключения и диагностика в API и панели. Источник истины — `src/MARS.Discord/MARS.Discord.Infrastructure/Services/Gateway`, `src/MARS.Discord/MARS.Discord.Infrastructure/Services/HealthCheck`, `src/MARS.Discord/MARS.Discord.Infrastructure/Services/LinkRules`, `MARS.Discord.Api/Controllers/DiscordController.cs`, `src/MARS.Settings`, `src/MARS.Twitch/MARS.Twitch.Infrastructure/Services/ServerStats`, `src/MARS.ClientUi/src/pages/WelcomePage` и тесты `tests/MARS.Discord.Tests`, `tests/MARS.Settings.Tests`, `tests/MARS.Twitch.Tests`, `MARS.ClientUi`.

## Состояния и восстановление

`DiscordGatewayService` держит одно фоновое супервизирование подключения:

1. Явные состояния: `Disconnected`, `Connecting`, `Connected`, `Reconnecting`, `Faulted` (невалидный или отсутствующий токен).
2. В используемой версии DSharpPlus (`5.0.0-nightly-02624`) события `HandleSocketOpened`, `HandleSocketClosed` и `HandleZombied` объявлены, но библиотека их не диспатчит; `HeartbeatedEventArgs` также устарел и не вызывается. Поэтому сервис не опирается на них. Живость подтверждают реально доставляемые библиотекой события `SessionCreated`/`SessionResumed` и периодический опрос супервизора (по умолчанию раз в 2 с) по `AllShardsConnected`, `GetConnectionLatency` и `GetGatewayMetrics().EventsReceived`.
3. Обрыв фиксируется по реальным сигналам: `AllShardsConnected == false` на очередном опросе (`session-not-connected`), отсутствие свежего подтверждения жизни дольше двух интервалов heartbeat (`heartbeat-timeout`, по умолчанию `2 × 41,25 с`), либо `401 Unauthorized` на REST-проверке токена (`token-unauthorized`). После фиксации сбрасывается `IsConnected`, очищается кэш голосовых сессий `VoiceJoinCoordinator` и запускается восстановление.
4. Сначала вызывается штатный `DiscordClient.ReconnectAsync()`; успехом считается свежее подтверждение жизни (событие сессии или изменение метрик/латентности gateway) за `ReconnectTimeout`. Если подтверждения нет за таймаут, старый клиент освобождается и создаётся заново с теми же intents и обработчиками.
5. Неудачные попытки повторяются бесконечно с экспоненциальной задержкой `1, 2, 4, 8, 16, 32, 60, 60…` секунд. Неудачная начальная попытка подключения тоже считается первой попыткой и даёт задержку 1 с; успешное подключение сбрасывает счётчик попыток.
6. `EnsureConnectedAsync` возвращает только живой клиент, ограничен `EnsureConnectedTimeout` и `CancellationToken`. Ожидания состояния и сигналов живости/пробуждения версионные: версия читается до проверки условия, поэтому событие между проверкой и ожиданием не теряется до таймаута.
7. Супервизор всегда один: `StartSupervisor` не создаёт второй цикл, `StopAsync` выставляет флаг остановки, отменяет и дожидается захваченную задачу и только потом освобождает её клиент. Во время остановки новый супервизор и `EnsureConnectedAsync` не стартуют.

REST-проверка токена выполняется раз в `TokenCheckInterval` точным запросом `GET https://discord.com/api/v10/users/@me` с заголовком `Authorization: Bot <token>`; ответ `401`/`Unauthorized` переводит gateway в `Faulted` и запускает восстановление с пересозданием клиента. Сетевые ошибки, таймауты и прочие HTTP-статусы проверки только логируются и не пересоздают клиент.

Успешное подключение, обрыв, попытка переподключения, ошибка и невалидный токен пишутся в бизнес-активности (`Category = "discord-bot"`), без токена. Сообщения, URI и описания исключений централизованно санитизируются перед логированием и записью в `LastError`/метаданные активностей; сырые объекты исключений DSharpPlus в лог и активности не передаются.

## Диагностика

`GET /api/Discord/status` сохраняет прежние поля `isConnected` и `ttsRelay` и добавляет диагностику gateway: `state`, `lastConnectedAtUtc`, `lastDisconnectedAtUtc`, `disconnectReason`, `lastError`, `lastHeartbeatAtUtc`, `lastHeartbeatLatencyMs`, `reconnectAttempts`, `nextReconnectAtUtc`.

`MARS.Twitch` пробрасывает эти поля через `DiscordStatusClient`/`DiscordStatus` в `GET /api/ServerStats` с префиксом `discordGateway*` (`discordGatewayState`, `discordGatewayLastConnectedAtUtc`, `discordGatewayLastDisconnectedAtUtc`, `discordGatewayDisconnectReason`, `discordGatewayLastError`, `discordGatewayLastHeartbeatAtUtc`, `discordGatewayLastHeartbeatLatencyMs`, `discordGatewayReconnectAttempts`, `discordGatewayNextReconnectAtUtc`). Прежний флаг `discordGatewayConnected` сохранён.

На `WelcomePage` в блоке «Состояние подключений» карточка «Discord Gateway» показывает состояние, время и задержку heartbeat, причину обрыва/последнюю ошибку, число попыток переподключения и краткий итог проверки техканала из полей `discordHealthCheck*`: «Проба: OK · RTT N мс», «Проба: ошибка: …», «Проба: не настроена/выключена», «Проба: проверка идёт». Вся карточка — ссылка на `/discord`.

## Проверка техканала (health probe)

Настройка техканала хранится только в БД `MARS.Settings` (таблица `settings.DiscordHealthCheckSettings`, одна строка; `HealthCheckChannelId` nullable, стартовая строка с пустым значением создаётся миграцией `AddDiscordHealthCheckSetting`). Env-фолбэка нет. `MARS.Settings` отдаёт настройку по gRPC `mars.settings.DiscordHealthSettingService` (`GetDiscordHealthSetting`/`SetDiscordHealthSetting`); фасад `IMarsGrpcClient.SettingsHealth` не светит generated/domain типы.

`DiscordHealthProbeService` (`MARS.Discord.Infrastructure/Services/HealthCheck`) запускается как hosted service:

1. На старте читает канал из `MARS.Settings`; при недоступности — повторяет с экспоненциальным backoff (`2, 4, 8…60 с`), статус остаётся `Disabled` с ошибкой загрузки настройки, проба выключена. Изменение канала через API сохраняется сначала в `MARS.Settings` и только после успешной записи меняет настройку в памяти (ошибка записи возвращается, старое значение остаётся).
2. Канал не настроен → состояние `Disabled`, проба не запускается. Gateway не подключён → `Idle`; плановая проба ждёт подключения, ручная возвращает ошибку.
3. После каждого успешного подключения/переподключения gateway проба запускается сразу, далее каждые 10 минут; успешная ручная или плановая проверка сдвигает следующий запуск на +10 минут. Проходы сериализованы.
4. Сценарий: генерируется уникальный nonce, ожидание эха регистрируется ДО отправки; `DiscordProbeRestClient` отправляет `POST /channels/{id}/messages` с bot-токеном (`DiscordConfiguration.Token`) в Discord API v10; сообщение должно вернуться событием `MessageCreated` от самого бота в том же канале с тем же nonce за 30 с (REST-клиент не зависит от DSharpPlus gateway). На успехе считается RTT, gateway получает подтверждение liveness текущего клиента (heartbeat), проверочное сообщение удаляется через `DELETE /channels/{id}/messages/{messageId}`; ошибка удаления — только warning.
5. Классификация ошибок: `401` — `Faulted`/`token-unauthorized` с пересозданием клиента через существующую логику; `403/404`/Unknown Channel — `ConfigError` в статусе и warning, без реконнекта; сетевые ошибки, таймауты и `5xx` — `Failed`/warning без пересоздания клиента, повтор в следующий цикл. Таймаут эха 30 с после успешной отправки — один промах достаточен: статус `Failed`, счётчик последовательных промахов +1 и немедленный запуск штатного восстановления gateway (`soft reconnect → rebuild`) с причиной `probe-timeout`.
6. Токен, URL и сырые исключения в логи/статусы не попадают — только безопасные описания и коды статусов.

Статус пробы (`configured`, `channelId`, `state`, `lastRunAtUtc`, `lastSuccessAtUtc`, `lastLatencyMs`, `nextRunAtUtc`, `consecutiveFailures`, `lastError`) входит в `GET /api/Discord/status` полями `healthCheck*` (`channelId` строкой, чтобы не терять точность 64-битного ID в браузере). Прежние поля `isConnected`/`ttsRelay` сохранены. `MARS.Twitch` пробрасывает минимальные поля в `GET /api/ServerStats`: `discordHealthCheckConfigured`, `discordHealthCheckState`, `discordHealthCheckLastError`, `discordHealthCheckLastLatencyMs`.

REST-эндпоинты `MARS.Discord` (доступны через YARP `/api/Discord/**`; изменяющие защищены политикой `ServiceApiKey`, клиент UI отправляет сохранённый ключ и получает штатный запрос ключа при 401):

- `POST /api/Discord/health-check/channel` — тело `{ "channelId": "123" | 123 | null }`: сохранить или очистить техканал; возвращает статус/ошибку.
- `POST /api/Discord/health-check/run` — синхронно выполняет пробу (до ~35 с), возвращает успех/RTT/ошибку/статус.
- `POST /api/Discord/reconnect` — синхронно (до 30 с) пересоздаёт клиента gateway с ожиданием `Connected`; параллельные запросы коалесцируются, при остановке хост не зависает; возвращает результат и статус.

Health check `discord-gateway` (тег `ready`, регистрируется в `MARS.Discord.Host`) отражает реальную готовность на `/health/ready` и `/health`: `Unhealthy` при `token-missing`/`Faulted`/`Disconnected`, неактивной сессии или провале настроенной пробы (`Failed`/`ConfigError`); `Degraded` (HTTP 200) при `Connecting`/`Reconnecting`, ненастроенной пробе и первом ожидании; `Healthy` при `Connected` и успешной настроенной пробе. Compose healthcheck не менялся (проверяет TCP-порт).

## Панель `/discord`

В `MARS.ClientUi` есть отдельная страница `/discord` (пункт «Discord» в меню «Управление», lazy-маршрут `adminRoutes`). Клиент `DiscordApi` (`src/MARS.ClientUi/src/shared/api/manual/discord.ts`) ходит в `/api/Discord/*` через общий `HttpClient`: конверт `DiscordOperationResult` разворачивается общим механизмом, а `X-Api-Key` подставляется штатным перехватчиком `serviceApiKey` (маршрут не входит в gateway-managed список). У ручной проверки и реконнекта заданы клиентские таймауты 40 с и 35 с, чтобы кнопка не оставалась в загрузке при зависшем сервисе.

Страница состоит из трёх независимых секций:

- **Discord Gateway** — состояние (`state`/`isConnected`), последнее подключение/отключение, причина обрыва и последняя ошибка, heartbeat и его задержка, попытки и время следующего реконнекта; кнопка «Переподключить» (`POST /api/Discord/reconnect`) и «Обновить статус».
- **Проверка техканала** — настроенность, состояние пробы (`Disabled`/`ConfigError`/`Idle`/`Checking`/`Succeeded`/`Failed` в русских подписях), последний запуск/успех, RTT, следующий запуск, последовательные промахи и последняя ошибка; кнопка «Проверить» (`POST /api/Discord/health-check/run`), результат или ошибка показываются рядом и статус обновляется после действия. Для ненастроенной пробы выводится пустое состояние с подсказкой.
- **Технический канал** — выбор канала из `/api/DiscordLinkRules/channels` (группировка по гильдиям из подписи `Гильдия / #канал`) или ручной ввод положительного `ulong` с валидацией; текущий сохранённый `healthCheckChannelId`; кнопки «Сохранить» и «Очистить» (`POST /api/Discord/health-check/channel`, тело `{ channelId }` или `{ channelId: null }`). Недоступность списка каналов не блокирует ручной ввод, а ошибки показываются в этой же секции.

Все три секции имеют собственные состояния загрузки, ошибки и пустоты; ошибка статуса не скрывает форму выбора канала.

## Догон замены ссылок после переподключения

`DiscordLinkRuleReplacer` после КАЖДОГО успешного подключения/переподключения gateway запускает повторный идемпотентный догон сообщений за 72 часа; проходы сериализованы, дедуп сохраняется (`_seen`, `HasOwnReplyAsync`, фильтры, `DiscordGatewayUnavailableException`). Первый connect и старт не создают параллельных проходов. Ожидание подключения логирует конкретную причину/состояние (`token-missing`, последняя ошибка) один раз на смену состояния, без спама и без ложного `Succeeded`. Поддержаны ссылки TikTok `https://vt.tiktok.com/...` и Twitter/X с query-параметрами (регрессионные тесты на догон и живое сообщение).

## Проверка

```powershell
dotnet test tests/MARS.Discord.Tests/MARS.Discord.Tests.csproj -c Release -- --filter-class "*DiscordGateway*" --filter-class "*DSharpPlusGatewayClient*"
dotnet test tests/MARS.Twitch.Tests/MARS.Twitch.Tests.csproj -c Release -- --filter-class "*DiscordStatusClient*" --filter-class "*ServerStats*"
```

```bash
cd src/MARS.ClientUi && yarn type-check && yarn test --run src/pages/DiscordPage src/pages/WelcomePage src/pages/Layout/Header src/routes src/shared/api/manual/discord.test.ts && yarn build
```

Для живой проверки без токена Discord API-статус и панель показывают `Faulted`/`token-missing`; с невалидным токеном — `Faulted`/`token-unauthorized`; при обрыве сети — `Reconnecting` с растущим `reconnectAttempts` и `nextReconnectAtUtc`.
