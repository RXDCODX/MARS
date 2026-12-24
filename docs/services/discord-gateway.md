# Discord Gateway: переподключение и диагностика

Устойчивость подключения бота `MARS.Discord` к Discord gateway и диагностика этого подключения в API и панели. Источник истины — `src/MARS.Discord/MARS.Discord.Infrastructure/Services/Gateway`, `MARS.Discord.Api/Controllers/DiscordController.cs`, `src/MARS.Twitch/MARS.Twitch.Infrastructure/Services/ServerStats`, `src/MARS.ClientUi/src/pages/WelcomePage` и тесты `tests/MARS.Discord.Tests`, `tests/MARS.Twitch.Tests`, `MARS.ClientUi`.

## Состояния и восстановление

`DiscordGatewayService` держит одно фоновое супервизирование подключения:

1. Явные состояния: `Disconnected`, `Connecting`, `Connected`, `Reconnecting`, `Faulted` (невалидный или отсутствующий токен).
2. При обрыве (`SocketClosed`, `Zombied`, провал watchdog или REST-проверки токена) сервис фиксирует причину, сбрасывает `IsConnected`, очищает кэш голосовых сессий `VoiceJoinCoordinator` и сразу запускает восстановление.
3. Сначала вызывается штатный `DiscordClient.ReconnectAsync()`; успехом считается свежее подтверждение жизни (событие сессии/сокета или изменение метрик gateway) за `ReconnectTimeout`. Если подтверждения нет за таймаут, старый клиент освобождается и создаётся заново с теми же intents и обработчиками.
4. Неудачные попытки повторяются бесконечно с экспоненциальной задержкой `1, 2, 4, 8, 16, 32, 60, 60…` секунд. Успешное подключение сбрасывает счётчик попыток.
5. `EnsureConnectedAsync` возвращает только живой клиент, сериализует ожидание через супервизор, уважает `CancellationToken` и ограничен `EnsureConnectedTimeout`.

Watchdog считает сессию мёртвой, если с последнего подтверждённого heartbeat прошло больше двух интервалов Discord (по умолчанию `2 × 41,25 с`). В используемой версии DSharpPlus `HeartbeatedEventArgs` помечен как устаревший и не вызывается, поэтому живость подтверждается `SessionCreated`/`SessionResumed`, `SocketOpened` и опросом `GetConnectionLatency`/`GetGatewayMetrics`.

REST-проверка токена выполняется раз в `TokenCheckInterval` через публичный REST-вызов DSharpPlus; ответ `401`/`Unauthorized` переводит gateway в `Faulted` и запускает восстановление. Сетевые ошибки и таймауты проверки только логируются и не пересоздают клиент.

Успешное подключение, обрыв, попытка переподключения, ошибка и невалидный токен пишутся в бизнес-активности (`Category = "discord-bot"`), без токена.

## Диагностика

`GET /api/Discord/status` сохраняет прежние поля `isConnected` и `ttsRelay` и добавляет диагностику gateway: `state`, `lastConnectedAtUtc`, `lastDisconnectedAtUtc`, `disconnectReason`, `lastError`, `lastHeartbeatAtUtc`, `lastHeartbeatLatencyMs`, `reconnectAttempts`, `nextReconnectAtUtc`.

`MARS.Twitch` пробрасывает эти поля через `DiscordStatusClient`/`DiscordStatus` в `GET /api/ServerStats` с префиксом `discordGateway*` (`discordGatewayState`, `discordGatewayLastConnectedAtUtc`, `discordGatewayLastDisconnectedAtUtc`, `discordGatewayDisconnectReason`, `discordGatewayLastError`, `discordGatewayLastHeartbeatAtUtc`, `discordGatewayLastHeartbeatLatencyMs`, `discordGatewayReconnectAttempts`, `discordGatewayNextReconnectAtUtc`). Прежний флаг `discordGatewayConnected` сохранён.

На `WelcomePage` в блоке «Состояние подключений» карточка «Discord Gateway» показывает состояние, время и задержку heartbeat, причину обрыва/последнюю ошибку и число попыток переподключения. Ручного переподключения из UI нет.

## Проверка

```powershell
dotnet test tests/MARS.Discord.Tests/MARS.Discord.Tests.csproj -c Release -- --filter-class "*DiscordGateway*" --filter-class "*DiscordController*"
dotnet test tests/MARS.Twitch.Tests/MARS.Twitch.Tests.csproj -c Release -- --filter-class "*DiscordStatusClientTests*" --filter-class "*ServerStats*"
```

```bash
cd src/MARS.ClientUi && yarn type-check && yarn test --run src/pages/WelcomePage && yarn build
```

Для живой проверки без токена Discord API-статус и панель показывают `Faulted`/`token-missing`; с невалидным токеном — `Faulted`/`token-unauthorized`; при обрыве сети — `Reconnecting` с растущим `reconnectAttempts` и `nextReconnectAtUtc`.
