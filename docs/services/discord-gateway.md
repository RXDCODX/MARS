# Discord Gateway: переподключение и диагностика

Устойчивость подключения бота `MARS.Discord` к Discord gateway и диагностика этого подключения в API и панели. Источник истины — `src/MARS.Discord/MARS.Discord.Infrastructure/Services/Gateway`, `MARS.Discord.Api/Controllers/DiscordController.cs`, `src/MARS.Twitch/MARS.Twitch.Infrastructure/Services/ServerStats`, `src/MARS.ClientUi/src/pages/WelcomePage` и тесты `tests/MARS.Discord.Tests`, `tests/MARS.Twitch.Tests`, `MARS.ClientUi`.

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

На `WelcomePage` в блоке «Состояние подключений» карточка «Discord Gateway» показывает состояние, время и задержку heartbeat, причину обрыва/последнюю ошибку и число попыток переподключения. Ручного переподключения из UI нет.

## Проверка

```powershell
dotnet test tests/MARS.Discord.Tests/MARS.Discord.Tests.csproj -c Release -- --filter-class "*DiscordGateway*" --filter-class "*DSharpPlusGatewayClient*"
dotnet test tests/MARS.Twitch.Tests/MARS.Twitch.Tests.csproj -c Release -- --filter-class "*DiscordStatusClient*" --filter-class "*ServerStats*"
```

```bash
cd src/MARS.ClientUi && yarn type-check && yarn test --run src/pages/WelcomePage && yarn build
```

Для живой проверки без токена Discord API-статус и панель показывают `Faulted`/`token-missing`; с невалидным токеном — `Faulted`/`token-unauthorized`; при обрыве сети — `Reconnecting` с растущим `reconnectAttempts` и `nextReconnectAtUtc`.
