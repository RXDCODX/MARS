# Twitch Chat: живость подключения и диагностика

Устойчивость подключения `MARS.Twitch` к чату Twitch и диагностика живости: пассивный PING-watchdog, активная проверка сообщением, принудительное пересоздание «зомби»-соединения и отображение состояния в API и панели. Источник истины — `src/MARS.Twitch/MARS.Twitch.Infrastructure/Services/Connection`, `src/MARS.Twitch/MARS.Twitch.Application/Configuration/TwitchConfiguration.cs`, `src/MARS.Shared/MARS.Shared.Constants/Twitch/TwitchConstants.cs`, `src/MARS.Twitch/MARS.Twitch.Api/Controllers/TwitchAuthController.cs`, `src/MARS.Twitch/MARS.Twitch.Infrastructure/Services/ServerStats/ServerStatsSnapshotService.cs`, `src/MARS.Twitch/MARS.Twitch.Host/Program.cs`, `src/MARS.ClientUi/src/pages/WelcomePage` и тесты `tests/MARS.Twitch.Tests/Services/TwitchChatLivenessMonitorTests.cs`, `TwitchConnectionManagerTests.cs`, `WelcomePage.test.tsx`.

## «Зомби»-подключение и принудительное восстановление

`TwitchConnectionManager.IsConnected` возвращает `_client.IsConnected` клиента TwitchLib. После обрыва на стороне Twitch транспорт может перестать слать и принимать данные, но не поднять штатное отключение: `IsConnected` остаётся `true`, хотя чат уже мёртв. Штатные механизмы менеджера такой случай не лечат:

- периодическая `HealthCheckAsync` раз в 30 с проверяет только `!_client.IsConnected` и при `true` ничего не делает;
- фоновый `ReconnectLoopAsync` и обычный `EnsureInitializedAndConnected` переиспользуют соединение, если `_initialized` установлен, токен тот же и `_client.IsConnected == true`;
- `TryReconnectAsync` запускает цикл только при событии обрыва/ошибки или появлении токена, но не по зависанию трафика.

Для этого случая введён `ITwitchChatRecovery` с методом `Task<bool> ForceReconnectAsync(string reason, CancellationToken)`; его реализует сам `TwitchConnectionManager`. `TwitchChatLivenessMonitor` вызывает его при `ping-timeout`, `probe-timeout`, `probe-send-failed` и `login-timeout`.

`ForceReconnectAsync`:

1. Нормализует причину: пустая строка или пробелы заменяются на `forced-reconnect`, остальное обрезается по краям.
2. Захватывает `_reconnectLock` и при `_stopping` возвращает `false`. Держит `_manualDisconnect = true`, чтобы события `OnDisconnected`, `OnConnectionError` и `OnError` транспорта не запустили новый фоновый цикл.
3. Записывает причину в `LastDisconnectReason` и пишет предупреждение `Принудительное восстановление подключения чата Twitch: {Reason}`.
4. Отменяет `_reconnectCts`, дожидается `_reconnectTask`, сбрасывает `ReconnectAttempts`, `IsReconnecting`, `_reconnectTask` и создаёт новый `CancellationTokenSource`.
5. Вызывает `EnsureInitializedAndConnected(cancellationToken, forceRecreate: true)` и возвращает его явный результат, а не `_client.IsConnected` старого клиента. Если токен недоступен, `TokenService` отсутствует, логин не определён (включая ошибку Helix) или попытка принудительного восстановления прервана исключением/отменой, старый клиент и транспорт гарантированно закрываются и заменяются новым незапущенным клиентом, а вызов возвращает `false`. В `finally` восстанавливает `_manualDisconnect = _stopping` и освобождает `_reconnectLock`.

`ApplyConnectionAsync(..., forceRecreate: true)` обходит обе ранние проверки «тот же токен и уже подключён» — до и после захвата `_connectLock`. Дальше старый клиент закрывается через `DisconnectClientSafeAsync` (таймаут 5 с; ошибка `DisconnectAsync` на зомби логируется предупреждением и не прерывает восстановление), старый транспорт освобождается, создаются новые транспорт и `ITwitchClient` по текущему `TransportProtocol`, события подписываются заново, прокси-клиент переключается через `TwitchClientProxy.ReplaceClient`, каналы пересчитываются, вызывается `_client.Initialize(...)` и `ConnectAsync()`. Метод возвращает `true` только после того, как новый клиент действительно подключён (`_client.IsConnected` нового клиента). Исключение `InvalidOperationException` при `ConnectAsync` логируется и даёт `false`; отмена переданного `CancellationToken` возвращает `false` без логирования ошибки (пишется `Information`); прочие исключения логируются как ошибка и дают `false`. Незавершённое (`false`) восстановление сбрасывает соединение монитора, а повтор идёт через штатный health-check раз в 30 с, события появления токена и `login-timeout`/`ping-timeout`.

Координация с остальными путями:

- `_reconnectLock` сериализует `TryReconnectAsync`, `ForceReconnectAsync`, `HealthCheckAsync` и `StopAsync`, поэтому фоновый цикл, health-check и остановка не могут одновременно переподключаться.
- `_connectLock` в `ApplyConnectionAsync` и сбросе принудительного соединения не даёт двум потокам (цикл переподключения, health-check, монитор, ручной вызов) создавать клиента параллельно.
- Фоновый цикл `ReconnectLoopAsync` делает не более `MaxReconnectAttempts = 10` попыток с экспоненциальной задержкой `2 * 2^(attempt - 1)` секунд и потолком 300 с.
- `HealthCheckAsync` не запускает переподключение после начала `StopAsync` (`_stopping`/`_manualDisconnect`), а `StopAsync` выставляет `_stopping` до захвата `_reconnectLock` и отмены фоновых задач.
- Ручное переключение `ReconnectAsync()` вызывает `ForceReconnectAsync("manual-reconnect", CancellationToken.None)`. Его используют `POST /api/TwitchAuth/reconnect` в `TwitchAuthController` и gRPC-метод `Reconnect` в `TwitchControlGrpcService`.
- Обработчик `OnIncorrectLogin` обёрнут в `try/catch` и логирует ошибку сам, чтобы исключение не выходило в цикл чтения TwitchLib.
- В `Program.cs` `TwitchChatLivenessState` и его интерфейс, `TwitchConnectionManager`, `ITwitchConnectionState`, `ITwitchChatRecovery` и прокси-клиент `ITwitchClient` зарегистрированы singletons; `TwitchChatLivenessMonitor` зарегистрирован hosted-service раньше `TwitchConnectionManager`, чтобы подписки на события успели встать до первого подключения.

`LastDisconnectReason` после принудительного восстановления показывает причину запуска (`manual-reconnect`, `ping-timeout`, `probe-timeout`, `probe-send-failed`, `login-timeout`). Прокси-клиент `TwitchClientProxy` сохраняет подписки на события при замене внутреннего клиента, поэтому монитор продолжает получать события и после пересоздания.

## Каналы подключения

`TwitchConnectionManager.ResolveChannels(TwitchAccountKind chatAccountKind, string? configuredProbeChannel)` формирует список каналов для `_client.Initialize`:

- основной канал `TwitchConstants.Channel` (`rxdcodx`) входит всегда;
- канал бота добавляется только если активный аккаунт чата — `TwitchAccountKind.Bot`. По умолчанию это `TwitchConstants.BotName` (`catisaai`), либо значение `Twitch:ChatProbeChannel`;
- fallback на владельца (`TwitchAccountKind.Owner`, `IsChatFallback == true`) входит только в основной канал и канал бота не добавляет;
- имена нормализуются общей функцией `TwitchChatChannels.Normalize`: `Trim()`, удаление ведущего `#`, повторный `Trim()`, нижний регистр. Пустое значение, пробелы или строка только из `#` дают `null`, а для канала бота `TwitchChatChannels.ResolveProbeChannel` подставляет `catisaai`. Если канал бота совпадает с основным (без учёта регистра), он не дублируется.

Каналы в `_client.Initialize` передаёт только `TwitchConnectionManager`; монитор не вызывает `JoinChannelAsync` и не создаёт дублирующий JOIN. Монитор использует тот же `Twitch:ChatProbeChannel` как целевой канал проверки и ждёт, пока канал появится в `_client.JoinedChannels`, а затем получит первый `USERSTATE` по этому каналу.

Выбор аккаунта в `EnsureInitializedAndConnected` идёт в порядке `Bot`, затем `Owner`: берётся первый валидный токен из `TokenService`; отклонённый Helix токен помечается `MarkNeedsReauthAsync`.

## Монитор живости `TwitchChatLivenessMonitor`

`TwitchChatLivenessMonitor` — `BackgroundService`, подписанный на события прокси-клиента `OnConnected`, `OnDisconnected`, `OnConnectionError`, `OnIncorrectLogin` и `OnSendReceiveData` (только направление `Received`). Цикл просыпается по событиям или по таймеру `LoopInterval = 1 с`; время берётся из `TimeProvider`. Сырые IRC-строки разбираются `TryParseLine`, монитор реагирует на команды `PING`, `USERSTATE` и `NOTICE`.

### Пассивный PING-watchdog и таймаут входа

- При `OnConnected` фиксируется момент подключения как база watchdog (`_watchdogBaseAtUtc = now`), список готовых каналов очищается, дедлайн входа сбрасывается.
- Входящий `PING` обновляет базу watchdog и `LastPingAtUtc` только при активном соединении (`_connected`, то есть после `OnConnected`). `PING`, пришедший до подключения или после отключения/неудачного восстановления, игнорируется и не попадает в диагностику.
- Если с момента подключения или последнего `PING` прошло строго больше `ChatPingTimeout` (по умолчанию 10 минут), `TickAsync` запускает восстановление: очищает состояние активной проверки и вызывает `ForceReconnectAsync("ping-timeout")`.
- Watchdog работает и для бота, и для fallback владельца. При `OnDisconnected`, `OnConnectionError` и `OnIncorrectLogin` он сбрасывается до следующего подключения.
- Транспорт Twitch может открыть WebSocket (`ITwitchConnectionState.IsConnected == true`), но так и не прислать `OnConnected` (стадия логина/рукопожатия). Монитор замечает `IsConnected && !_connected`, запускает дедлайн `ChatProbeTimeout` (по умолчанию 30 с) и по его истечении вызывает `ForceReconnectAsync("login-timeout")`. `OnConnected` отменяет дедлайн, отключение или пропадание `IsConnected` — сбрасывает. Проверка работает и для fallback владельца.
- При срабатывании таймаута пишется предупреждение (`Twitch chat PING watchdog timeout ...` для `ping-timeout` или `Twitch chat connection did not complete login ...` для `login-timeout`), затем `ForceReconnectAsync`. Отдельной записи бизнес-активности нет — это технический health-check/watchdog.

### Активная проверка (probe)

Активная проверка выполняется только когда активен именно бот: `IsBotChatActive()` требует `!IsChatFallback` и `ActiveChatAccount == "bot"` без учёта регистра. В fallback владельца активные проверки пропускаются, но PING-watchdog продолжает работать.

Последовательность:

1. Сразу после `OnConnected` назначается немедленная попытка (`_nextProbeAtUtc = now`). Перед отправкой монитор ждёт готовности целевого канала: он должен быть в `_client.JoinedChannels`, а первый `USERSTATE` по этому каналу после подключения добавляет канал в `_readyChannels` и означает только готовность, а не подтверждение проверки. `JoinChannelAsync` монитор не вызывает — вход в основной канал и канал бота выполняет менеджер через `Initialize`.
2. После готовности отправляется сообщение вида `[MARS] probe yyyy-MM-ddTHH:mm:ssZ` (UTC, `CultureInfo.InvariantCulture`; например `[MARS] probe 2026-12-26T12:00:00Z`) через `SendMessageAsync` в целевой канал. Целевой канал — `Twitch:ChatProbeChannel`, по умолчанию `catisaai`.
3. Подтверждением успеха считается `USERSTATE` по этому же каналу, пришедший после отправки: Twitch присылает его в ответ на принятый `PRIVMSG`. Собственный `PRIVMSG`-эхо не используется, потому что Twitch не возвращает отправителю его собственное сообщение. `LastProbeSucceeded = true`, `LastProbeLatencyMs` — задержка от отправки до `USERSTATE` в миллисекундах (не меньше 0), `LastProbeError = null`, `LastProbeAtUtc` — время подтверждения. Следующая проверка назначается через `ChatProbeInterval` (по умолчанию 30 минут). Успех пишется только в `Debug`-лог; записей `Information` и бизнес-активности на каждую успешную проверку нет.
4. Ожидание готовности канала и ожидание подтверждения ограничены одним `ChatProbeTimeout` (по умолчанию 30 с). Если канал не готов или `USERSTATE` не пришёл вовремя, фиксируется ошибка `timeout` (`LastProbeSucceeded = false`, `LastProbeError = "timeout"`, `LastProbeLatencyMs = null`), пишется предупреждение, затем вызывается `ForceReconnectAsync("probe-timeout")`.
5. `NOTICE`, полученный во время ожидания готовности канала или подтверждения проверки, означает, что соединение живо, а проверка отклонена сервером (например, `msg_ratelimit`). Состояние ожидания сбрасывается, в `LastProbeError` записывается санитизированный текст (`<msg-id>: <текст>`, иначе текст, `msg-id` или `notice`; управляющие и лишние пробелы схлопываются, длина ограничена 200 символами), следующая проверка планируется через `ChatProbeInterval`, пишется предупреждение. Переподключение не запускается — соединение считается живым. `NOTICE` вне ожидания проверки монитором игнорируется.
6. Ошибка `SendMessageAsync` (кроме отмены) даёт `LastProbeSucceeded = false` с санитизированным текстом ошибки (`send-failed` при пустом сообщении), планирует следующую проверку через интервал, пишет предупреждение и вызывает `ForceReconnectAsync("probe-send-failed")`.

Для неуспешной проверки `LastProbeAtUtc` фиксирует момент ошибки/таймаута, `LastProbeLatencyMs = null`. Монитор пишет только структурированные технические логи через `ILogger<TwitchChatLivenessMonitor>`: успешная проверка — `Debug`, ошибки и таймауты — `Warning`, неуспешное восстановление или исключение — `Error`. `IBusinessActivityLogger` не используется: health checks, пробы и watchdog-и не входят в бизнес-журнал по правилам [бизнес-логирования](../architecture/business-activity-logging.md). Монитор не дублирует предупреждение о запуске восстановления — его пишет менеджер в `ForceReconnectAsync`; при `false` или исключении монитор пишет ошибку, сбрасывает состояние соединения (`_connected = false`, активная проверка и дедлайн входа очищаются), затем снимает `_recoveryInProgress`. Повторное восстановление после неудачи идёт через health-check менеджера, события появления токена или `login-timeout`/`ping-timeout`, без плотного цикла.

После начала `StopAsync` монитор выставляет `_stopping`, отменяет цикл, отписывается от событий и очищает состояние; `TickAsync` и запуск восстановления при `_stopping` ничего не делают.

### Конфигурация

Секция конфигурации — `Twitch` (`TwitchConfigurationConstants.SectionName`), свойства `TwitchConfiguration` читаются через `IOptionsMonitor<TwitchConfiguration>`:

| Свойство (`TwitchConfiguration`) | Ключ конфигурации | Значение по умолчанию | Поведение при некорректном значении |
|---|---|---|---|
| `ChatProbeChannel` | `Twitch:ChatProbeChannel` (`Twitch__ChatProbeChannel`) | `TwitchConstants.BotName` = `catisaai` | пусто/пробелы/только `#` дают `catisaai`; значение нормализуется (`Trim`, без ведущего `#`, повторный `Trim`, нижний регистр) |
| `ChatProbeInterval` | `Twitch:ChatProbeInterval` (`Twitch__ChatProbeInterval`) | 30 минут | значение `<= TimeSpan.Zero` заменяется на 30 минут |
| `ChatProbeTimeout` | `Twitch:ChatProbeTimeout` (`Twitch__ChatProbeTimeout`) | 30 секунд | значение `<= TimeSpan.Zero` заменяется на 30 секунд; также ограничивает ожидание `OnConnected` после открытия сокета (`login-timeout`) |
| `ChatPingTimeout` | `Twitch:ChatPingTimeout` (`Twitch__ChatPingTimeout`) | 10 минут | значение `<= TimeSpan.Zero` заменяется на 10 минут |

Нормализация и значения по умолчанию сосредоточены в `TwitchChatChannels.Normalize`/`ResolveProbeChannel`; `TwitchChatLivenessMonitor.ResolveProbeChannel` делегирует туда же, а `TwitchConnectionManager.ResolveChannels` использует общий выбор канала бота. `ResolveProbeInterval`, `ResolveProbeTimeout`, `ResolvePingTimeout` применяют fallback для неположительных интервалов.

## Диагностика

`TwitchChatLivenessState` потокобезопасно хранит снимок `TwitchChatLivenessSnapshot` (`LastProbeAtUtc`, `LastProbeSucceeded`, `LastProbeError`, `LastProbeLatencyMs`, `LastPingAtUtc`). Снимок отдаётся через `ITwitchChatLivenessState.Snapshot` в API и строковый статус менеджера.

### API

`GET /api/TwitchAuth/status` (`TwitchAuthController.GetStatus`, маршрут `api/[controller]` — `/api/TwitchAuth/status`; Gateway проксирует `/api/TwitchAuth/{**remainder}`) возвращает `OperationResult<TwitchAuthStatusResponse>` со status-полями чата:

- `isChatConnected`, `joinedChannels`, `lastConnectedAt`, `lastDisconnectedAt`, `lastDisconnectReason`, `reconnectAttempts`, `isReconnecting`, `activeChatAccount`, `isChatFallback`;
- диагностика живости: `lastChatProbeAtUtc`, `lastChatProbeSucceeded`, `lastChatProbeError`, `lastChatProbeLatencyMs`, `lastChatPingAtUtc` (свойства `LastChatProbeAtUtc`, `LastChatProbeSucceeded`, `LastChatProbeError`, `LastChatProbeLatencyMs`, `LastChatPingAtUtc`).

`GET /api/ServerStats` (`ServerStatsController`, снимок `ServerStatsSnapshotService`) возвращает `OperationResult<ServerStatsResponse>`; для чата Twitch добавлены поля `twitchChatLastProbeAtUtc`, `twitchChatLastProbeSucceeded`, `twitchChatLastProbeError`, `twitchChatLastProbeLatencyMs`, `twitchChatLastPingAtUtc` (свойства `TwitchChatLastProbeAtUtc` и т. д.), рядом с существующими `isTwitchChatConnected`, `activeChatAccount`, `isChatFallback`, `isOwnerTokenValid`, `isBotTokenValid`.

`TwitchConnectionManager.GetStatus()` возвращает многострочный текст с полями: `Connected`, `JoinedChannels` (`-` для пустого списка), `LastConnectedAt`, `LastDisconnectedAt`, `LastDisconnectReason`, `ReconnectAttempts`, `IsReconnecting`, `LastProbeAt`, `LastProbeSucceeded`, `LastProbeError`, `LastProbeLatencyMs`, `LastPingAt`. Даты форматируются как `yyyy-MM-dd HH:mm:ss`, отсутствующие значения — `-`.

### Карточка «Twitch Chat» на WelcomePage

`src/MARS.ClientUi/src/pages/WelcomePage/WelcomePage.tsx` раз в 5 секунд загружает `GET /api/ServerStats` (`useCachedResource("server-stats", ..., { pollMs: 5000 })`) и показывает карточку `data-testid="stat-twitch-chat"` с заголовком `Twitch Chat`. Заголовок состояния — `Подключено`/`Отключено` по `isTwitchChatConnected` с тоном `ok`/`error`. Описание собирается функцией `describeTwitchChat` и разделяется ` · `:

- токен бота: `Токен бота действителен` или `Токен бота недействителен` (`isBotTokenValid`);
- `Активный аккаунт: <activeChatAccount или "—">`;
- при `isChatFallback`: `Бот не авторизован или токен недействителен — чат работает под владельцем`;
- строка зонда (`describeTwitchChatProbe`):
  - в fallback владельца — `Зонд: не выполняется (fallback владельца)` независимо от старых полей проверки;
  - при `twitchChatLastProbeSucceeded === true` — `Зонд: <относительное время или "нет данных"> · OK · <latency> мс` (`latency` добавляется только если это число);
  - при `twitchChatLastProbeSucceeded === false` — `Зонд: <время> · Ошибка: <текст>`; пустой текст заменяется на `неизвестная ошибка`, текст длиннее 80 символов обрезается до 79 символов с `…`;
  - при отсутствии данных (`null`/`undefined`) — `Зонд: —`;
- `PING: <относительное время или "—">` по `twitchChatLastPingAtUtc`.

Типы полей ответа описаны в `WelcomePage.types.ts` (`ServerStats`); ручного переподключения из карточки нет.

## Проверка

Модульные тесты монитора и менеджера не требуют сети и реального Twitch: время двигает `FakeTimeProvider`, клиент и восстановление подменяются через Moq, сырые IRC-строки подаются напрямую. Тесты менеджера с токеном используют `TwitchTokenServiceStub` поверх PostgreSQL из Testcontainers. Фильтры Microsoft.Testing.Platform передаются после `--`:

```powershell
dotnet test tests/MARS.Twitch.Tests/MARS.Twitch.Tests.csproj -c Release -- --filter-class "*TwitchChatLivenessMonitor*" --filter-class "*TwitchConnectionManager*"
```

Эквивалентно через скрипт репозитория (по одному фильтру на запуск):

```powershell
.\scripts\windows\test.ps1 -Project MARS.Twitch.Tests -FilterClass "*TwitchChatLivenessMonitor*"
.\scripts\windows\test.ps1 -Project MARS.Twitch.Tests -FilterClass "*TwitchConnectionManager*"
```

Проверка frontend:

```bash
cd src/MARS.ClientUi && yarn type-check && yarn test --run src/pages/WelcomePage && yarn build
```

Живая проверка выполняется вручную с действующими OAuth-токенами и реальным подключением к Twitch (в репозитории и тестах секреты не используются):

1. Запустить `MARS.Twitch` с токеном бота (или проверить fallback владельца) и открыть `GET /api/TwitchAuth/status` или `GET /api/ServerStats`.
2. Для активного бота после подключения проверить в `GET /api/ServerStats`, что `twitchChatLastProbeSucceeded` становится `true`, заполнены `twitchChatLastProbeAtUtc`, `twitchChatLastProbeLatencyMs`, периодически обновляется `twitchChatLastPingAtUtc`; в чате канала бота появляется `[MARS] probe ...`. На карточке `Twitch Chat` виден успешный зонд и PING.
3. При обрыве/зависании проверить причину в `lastDisconnectReason`: `manual-reconnect` после `POST /api/TwitchAuth/reconnect`, `ping-timeout` при отсутствии `PING`, `probe-timeout` при отсутствии `USERSTATE`, `login-timeout` при открытом сокете без `OnConnected`; после восстановления `isChatConnected` снова `true`, а причина сохраняется в `lastDisconnectReason`.
4. В fallback владельца карточка показывает `Зонд: не выполняется (fallback владельца)`, а `PING` и PING-watchdog продолжают обновляться.
