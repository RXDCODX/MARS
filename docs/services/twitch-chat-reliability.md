# Twitch Chat: живость подключения и диагностика

Устойчивость подключения `MARS.Twitch` к чату Twitch и диагностика живости: пассивный PING-watchdog, активная проверка сообщением, принудительное пересоздание «зомби»-соединения и отображение состояния в API и панели. Источник истины — `src/MARS.Twitch/MARS.Twitch.Infrastructure/Services/Connection`, `src/MARS.Twitch/MARS.Twitch.Application/Configuration/TwitchConfiguration.cs`, `src/MARS.Shared/MARS.Shared.Constants/Twitch/TwitchConstants.cs`, `src/MARS.Twitch/MARS.Twitch.Api/Controllers/TwitchAuthController.cs`, `src/MARS.Twitch/MARS.Twitch.Infrastructure/Services/ServerStats/ServerStatsSnapshotService.cs`, `src/MARS.Twitch/MARS.Twitch.Host/Program.cs`, `src/MARS.ClientUi/src/pages/WelcomePage` и тесты `tests/MARS.Twitch.Tests/Services/TwitchChatLivenessMonitorTests.cs`, `TwitchConnectionManagerTests.cs`, `WelcomePage.test.tsx`.

## «Зомби»-подключение и принудительное восстановление

`TwitchConnectionManager.IsConnected` возвращает `_client.IsConnected` клиента TwitchLib. После обрыва на стороне Twitch транспорт может перестать слать и принимать данные, но не поднять штатное отключение: `IsConnected` остаётся `true`, хотя чат уже мёртв. Штатные механизмы менеджера такой случай не лечат:

- периодическая `HealthCheckAsync` раз в 30 с проверяет только `!_client.IsConnected` и при `true` ничего не делает;
- фоновый `ReconnectLoopAsync` и обычный `EnsureInitializedAndConnected` переиспользуют соединение, если `_initialized` установлен, токен тот же и `_client.IsConnected == true`;
- `TryReconnectAsync` запускает цикл только при событии обрыва/ошибки или появлении токена, но не по зависанию трафика.

Для этого случая введён `ITwitchChatRecovery` с методом `Task<bool> ForceReconnectAsync(string reason, CancellationToken)`; его реализует сам `TwitchConnectionManager`. `TwitchChatLivenessMonitor` вызывает его при `ping-timeout`, `probe-timeout` и `probe-send-failed`.

`ForceReconnectAsync`:

1. Нормализует причину: пустая строка или пробелы заменяются на `forced-reconnect`, остальное обрезается по краям.
2. Захватывает `_reconnectLock` и при `_stopping` возвращает `false`. Держит `_manualDisconnect = true`, чтобы события `OnDisconnected`, `OnConnectionError` и `OnError` транспорта не запустили новый фоновый цикл.
3. Записывает причину в `LastDisconnectReason` и пишет предупреждение `Принудительное восстановление подключения чата Twitch: {Reason}`.
4. Отменяет `_reconnectCts`, дожидается `_reconnectTask`, сбрасывает `ReconnectAttempts`, `IsReconnecting`, `_reconnectTask` и создаёт новый `CancellationTokenSource`.
5. Вызывает `EnsureInitializedAndConnected(cancellationToken, forceRecreate: true)`, затем возвращает `_client.IsConnected`. В `finally` восстанавливает `_manualDisconnect = _stopping` и освобождает `_reconnectLock`.

`ApplyConnectionAsync(..., forceRecreate: true)` обходит обе ранние проверки «тот же токен и уже подключён» — до и после захвата `_connectLock`. Дальше старый клиент закрывается через `DisconnectClientSafeAsync` (таймаут 5 с; ошибка `DisconnectAsync` на зомби логируется предупреждением и не прерывает восстановление), старый транспорт при необходимости освобождается, создаются новые транспорт и `ITwitchClient` по текущему `TransportProtocol`, события подписываются заново, прокси-клиент переключается через `TwitchClientProxy.ReplaceClient`, каналы пересчитываются, вызывается `_client.Initialize(...)` и `ConnectAsync()`. при исключении логирует ошибку и возвращает `false`; при отмене переданного `CancellationToken` — `false`.

Координация с остальными путями:

- `_reconnectLock` сериализует `TryReconnectAsync`, `ForceReconnectAsync` и `StopAsync`, поэтому фоновый цикл не может одновременно переподключаться.
- `_connectLock` в `ApplyConnectionAsync` не даёт двум потокам (цикл переподключения, health-check, монитор, ручной вызов) создавать клиента параллельно.
- Фоновый цикл `ReconnectLoopAsync` делает не более `MaxReconnectAttempts = 10` попыток с экспоненциальной задержкой `2 * 2^(attempt - 1)` секунд и потолком 300 с.
- Ручное переключение `ReconnectAsync()` вызывает `ForceReconnectAsync("manual-reconnect", CancellationToken.None)`. Его используют `POST /api/TwitchAuth/reconnect` в `TwitchAuthController` и gRPC-метод `Reconnect` в `TwitchControlGrpcService`.
- В `Program.cs` `TwitchChatLivenessState` и его интерфейс, `TwitchConnectionManager`, `ITwitchConnectionState`, `ITwitchChatRecovery` и прокси-клиент `ITwitchClient` зарегистрированы singletons; `TwitchChatLivenessMonitor` зарегистрирован hosted-service раньше `TwitchConnectionManager`, чтобы подписки на события успели встать до первого подключения.

`LastDisconnectReason` после принудительного восстановления показывает причину запуска (`manual-reconnect`, `ping-timeout`, `probe-timeout`, `probe-send-failed`). Прокси-клиент `TwitchClientProxy` сохраняет подписки на события при замене внутреннего клиента, поэтому монитор продолжает получать события и после пересоздания.

## Каналы подключения

`TwitchConnectionManager.ResolveChannels(TwitchAccountKind chatAccountKind, string? configuredProbeChannel)` формирует список каналов для `_client.Initialize`:

- основной канал `TwitchConstants.Channel` (`rxdcodx`) входит всегда;
- канал бота добавляется только если активный аккаунт чата — `TwitchAccountKind.Bot`. По умолчанию это `TwitchConstants.BotName` (`catisaai`), либо значение `Twitch:ChatProbeChannel`;
- fallback на владельца (`TwitchAccountKind.Owner`, `IsChatFallback == true`) входит только в основной канал и канал бота не добавляет;
- имена нормализуются: `Trim()`, удаление ведущего `#`, нижний регистр. Если канал бота пустой или совпадает с основным (без учёта регистра), он не дублируется.

Выбор аккаунта в `EnsureInitializedAndConnected` идёт в порядке `Bot`, затем `Owner`: берётся первый валидный токен из `TokenService`; отклонённый Helix токен помечается `MarkNeedsReauthAsync`. При активном боте монитор использует тот же `Twitch:ChatProbeChannel` как целевой канал проверки.

## Монитор живости `TwitchChatLivenessMonitor`

`TwitchChatLivenessMonitor` — `BackgroundService`, подписанный на события прокси-клиента `OnConnected`, `OnDisconnected`, `OnConnectionError`, `OnIncorrectLogin` и `OnSendReceiveData` (только направление `Received`). Цикл просыпается по событиям или по таймеру `LoopInterval = 1 с`; время берётся из `TimeProvider`. Сырые IRC-строки разбираются `TryParseLine`, монитор реагирует на команды `PING`, `USERSTATE` и `NOTICE`.

### Пассивный PING-watchdog

- При `OnConnected` фиксируется момент подключения как база watchdog (`_watchdogBaseAtUtc = now`), список готовых каналов очищается.
- Входящий `PING` при активном соединении сдвигает базу watchdog на текущее время; `RecordPing(now)` обновляет `LastPingAtUtc` в снимке диагностики.
- Если с момента подключения или последнего `PING` прошло строго больше `ChatPingTimeout` (по умолчанию 10 минут), `TickAsync` запускает восстановление: очищает состояние активной проверки и вызывает `ForceReconnectAsync("ping-timeout")`.
- Watchdog работает и для бота, и для fallback владельца. При `OnDisconnected`, `OnConnectionError` и `OnIncorrectLogin` он сбрасывается до следующего подключения.
- При срабатывании пишутся предупреждение `Twitch chat PING watchdog timeout after {Timeout} without server PING; forcing reconnect`, бизнес-активность с `Category = "twitch-chat"` и `Action = "ping-timeout"`, затем `recovery-triggered`.

### Активная проверка (probe)

Активная проверка выполняется только когда активен именно бот: `IsBotChatActive()` требует `!IsChatFallback` и `ActiveChatAccount == "bot"` без учёта регистра. В fallback владельца активные проверки пропускаются, но PING-watchdog продолжает работать.

Последовательность:

1. Сразу после `OnConnected` назначается немедленная попытка (`_nextProbeAtUtc = now`). Перед отправкой монитор ждёт готовности целевого канала: первый `USERSTATE` по этому каналу после подключения добавляет канал в `_readyChannels` и означает только готовность, а не подтверждение проверки. Если канала нет в `_client.JoinedChannels`, вызывается `JoinChannelAsync`.
2. После готовности отправляется сообщение вида `[MARS] probe yyyy-MM-ddTHH:mm:ssZ` (UTC, `CultureInfo.InvariantCulture`; например `[MARS] probe 2026-12-26T12:00:00Z`) через `SendMessageAsync` в целевой канал. Целевой канал — `Twitch:ChatProbeChannel`, по умолчанию `catisaai`.
3. Подтверждением успеха считается `USERSTATE` по этому же каналу, пришедший после отправки: Twitch присылает его в ответ на принятый `PRIVMSG`. Собственный `PRIVMSG`-эхо не используется, потому что Twitch не возвращает отправителю его собственное сообщение. `LastProbeSucceeded = true`, `LastProbeLatencyMs` — задержка от отправки до `USERSTATE` в миллисекундах (не меньше 0), `LastProbeError = null`, `LastProbeAtUtc` — время подтверждения. Следующая проверка назначается через `ChatProbeInterval` (по умолчанию 30 минут). Успех пишется только в `Debug`-лог; записи `Information` и бизнес-активности на каждую успешную проверку нет.
4. Ожидание готовности канала и ожидание подтверждения ограничены одним `ChatProbeTimeout` (по умолчанию 30 с). Если канал не готов или `USERSTATE` не пришёл вовремя, фиксируется ошибка `timeout` (`LastProbeSucceeded = false`, `LastProbeError = "timeout"`, `LastProbeLatencyMs = null`), пишется предупреждение и бизнес-активность `probe-failed`, затем вызывается `ForceReconnectAsync("probe-timeout")`.
5. `NOTICE`, полученный во время ожидания подтверждения, означает, что соединение живо, а проверка отклонена сервером (например, `msg_ratelimit`). Состояние ожидания сбрасывается, в `LastProbeError` записывается санитизированный текст (`<msg-id>: <текст>`, иначе текст, `msg-id` или `notice`; управляющие и лишние пробелы схлопываются, длина ограничена 200 символами), следующая проверка планируется через `ChatProbeInterval`, пишутся предупреждение и бизнес-активность `probe-failed`. Переподключение не запускается — соединение считается живым. `NOTICE` вне ожидания проверки монитором игнорируется.
6. Ошибка `SendMessageAsync` (кроме отмены) даёт `LastProbeSucceeded = false` с санитизированным текстом ошибки (`send-failed` при пустом сообщении), планирует следующую проверку через интервал, пишет предупреждение и бизнес-активность `probe-failed` и вызывает `ForceReconnectAsync("probe-send-failed")`.

Для неуспешной проверки `LastProbeAtUtc` фиксирует момент ошибки/таймаута, `LastProbeLatencyMs = null`. Бизнес-активности пишутся через `IBusinessActivityLogger` (`Category = "twitch-chat"`, `Outcome = Failed`, `Level = Warning`, `ActorDisplayName = "MARS.Twitch"`, `Platform = "Twitch"`, `SubjectType = "twitch-chat"`), действия — `ping-timeout`, `probe-failed`, `recovery-triggered`; формат и правила логирования описаны в [бизнес-логировании](../architecture/business-activity-logging.md). При запуске восстановления монитор пишет предупреждение с причиной; при исключении или `false` от `ForceReconnectAsync` — ошибку, затем сбрасывает `_recoveryInProgress`.

### Конфигурация

Секция конфигурации — `Twitch` (`TwitchConfigurationConstants.SectionName`), свойства `TwitchConfiguration` читаются через `IOptionsMonitor<TwitchConfiguration>`:

| Свойство (`TwitchConfiguration`) | Ключ конфигурации | Значение по умолчанию | Поведение при некорректном значении |
|---|---|---|---|
| `ChatProbeChannel` | `Twitch:ChatProbeChannel` (`Twitch__ChatProbeChannel`) | `TwitchConstants.BotName` = `catisaai` | пусто/пробелы дают `catisaai`; значение нормализуется (`Trim`, без `#`, нижний регистр) |
| `ChatProbeInterval` | `Twitch:ChatProbeInterval` (`Twitch__ChatProbeInterval`) | 30 минут | значение `<= TimeSpan.Zero` заменяется на 30 минут |
| `ChatProbeTimeout` | `Twitch:ChatProbeTimeout` (`Twitch__ChatProbeTimeout`) | 30 секунд | значение `<= TimeSpan.Zero` заменяется на 30 секунд |
| `ChatPingTimeout` | `Twitch:ChatPingTimeout` (`Twitch__ChatPingTimeout`) | 10 минут | значение `<= TimeSpan.Zero` заменяется на 10 минут |

Нормализация и значения по умолчанию сосредоточены в `ResolveProbeChannel`, `ResolveProbeInterval`, `ResolveProbeTimeout`, `ResolvePingTimeout`; `TwitchConnectionManager.ResolveChannels` использует то же значение `ChatProbeChannel` для канала бота.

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

Модульные тесты монитора и менеджера не требуют сети, реального Twitch и токенов: время двигает `FakeTimeProvider`, клиент, восстановление и бизнес-логгер подменяются через Moq, сырые IRC-строки подаются напрямую. Фильтры Microsoft.Testing.Platform передаются после `--`:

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
3. При обрыве/зависании проверить причину в `lastDisconnectReason`: `manual-reconnect` после `POST /api/TwitchAuth/reconnect`, `ping-timeout` при отсутствии `PING`, `probe-timeout` при отсутствии `USERSTATE`; после восстановления `isChatConnected` снова `true`, а причина сохраняется в `lastDisconnectReason`.
4. В fallback владельца карточка показывает `Зонд: не выполняется (fallback владельца)`, а `PING` и PING-watchdog продолжают обновляться.
