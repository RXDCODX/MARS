# Оверлей предсказаний Twitch

Прозрачный браузерный оверлей для предсказаний Channel Points канала Twitch: заголовок прогноза, исходы с процентами и ставками, таймер до закрытия, статус и результат. Источник истины — `src/MARS.Twitch/MARS.Twitch.Infrastructure/Services/EventSub/EventSubSubscriptionPlan.cs`, `src/MARS.Twitch/MARS.Twitch.Infrastructure/Services/EventSub/EventSubRawForwarder.cs`, `src/MARS.Twitch/MARS.Twitch.Infrastructure/Services/Predictions/TwitchLibPredictionsApi.cs`, `src/MARS.Twitch/MARS.Twitch.Api/Controllers/TwitchPredictionsController.cs`, `src/MARS.Twitch/MARS.Twitch.Infrastructure/Services/Management/TwitchAuthorizationLink.cs`, `src/MARS.Alerts/MARS.Alerts.Application.TwitchRewards/Listeners/PredictionEventListener.cs`, `src/MARS.Shared/MARS.Shared.Contracts.Alerts/PredictionEvent.cs`, `src/MARS.Shared/MARS.Shared.Contracts.Alerts/PredictionOutcomeEvent.cs`, `src/MARS.ClientUi/src/overlays/Predictions` и `src/MARS.ClientUi/src/routes/config/obsComponentRoutes.tsx`; тесты перечислены в разделе «Проверка».

## Подключение в OBS

Оверлей доступен по маршруту `/predictions` (`OBSComponentWrapper`, то есть требует подключения к хабу оверлеев `AlertsHub`) и называется `Предсказания` в списке OBS-компонентов.

- Добавьте в OBS источник «Браузер» с URL `<адрес MARS.ClientUi>/predictions`.
- Фон прозрачный, `pointer-events: none` уже задан. Ширина источника определяет масштаб: размеры внутри оверлея заданы в `cqw`. Оверлей занимает весь браузерный источник (`position: fixed; inset: 0; height: 100%` с `overflow: hidden`), поэтому высоту задаёт размер источника в OBS; содержимое выровнено по верху и масштабируется от ширины — выбирайте высоту с запасом под заголовок, исходы и полосу.
- Звук воспроизводится из браузерного источника. Включите у источника «Управление аудио через OBS» (или оставьте звук источника активным) и регулируйте громкость в микшере OBS: собственной настройки громкости в оверлее нет.
- Нужны доступные `MARS.ClientUi`, `MARS.Alerts` (хаб и SignalR), `MARS.Twitch` и RabbitMQ; снимок запрашивается через `GET /api/Twitch/predictions/current`.

## Состояния и таймлайн

Фаза прогноза приходит в поле `phase`: `active`, `locked`, `resolved`, `canceled`. Оверлей хранит состояние в конечном автомате `predictionMachine.ts`:

- `active` — заголовок, исходы, проценты и таймер обратного отсчёта до `locksAt` в формате `mm:ss`; если `locksAt` неизвестен, показывается `--:--`. Таймер обновляется раз в `COUNTDOWN_TICK_MS = 250` мс.
- `locked` — вместо таймера выводится `Закрыто`. Запоздавший кадр `active` для уже закрытого прогноза игнорируется.
- `resolved` — в течение `RESULT_DISPLAY_MS = 5_000` мс показывается `Победил: <исход> — <процент>`, победивший исход выделяется, остальные приглушаются; затем оверлей скрывается. Если победителя нет в списке исходов, выводится `Прогноз завершён`.
- `canceled` — оверлей скрывается сразу.

Завершённые идентификаторы прогнозов запоминаются (`terminalIds`), поэтому повторные кадры по уже завершённому прогнозу не возвращают его на экран. Показывается только один текущий прогноз.

## Поток данных

Сквозной путь от Twitch до оверлея:

1. `MARS.Twitch` создаёт подписки EventSub и получает уведомления по WebSocket. `EventSubRawForwarder` публикует каждый сырой кадр как `EventSubRawEvent` в RabbitMQ.
2. `MARS.Alerts` слушает `EventSubRawEvent` в `PredictionEventListener`. Слушатель принимает только `message_type = notification` и типы `channel.prediction.begin`, `channel.prediction.progress`, `channel.prediction.lock`, `channel.prediction.end`, разбирает `payload.event` и рассылает всем клиентам хаба событие SignalR `Prediction` (`IHubContext<AlertsHub, IAlertsHub>`). Состояние слушатель не хранит: каждый кадр самодостаточен.
3. `MARS.ClientUi` принимает `Prediction` через `useOverlayEvent`, разбирает camelCase-полезную нагрузку `PredictionEvent` с исходами `PredictionOutcomeEvent` и обновляет автомат. Поля: `id`, `title`, `phase`, `startedAt`, `locksAt`, `endedAt`, `winningOutcomeId`, `outcomes[]` (`id`, `title`, `color`, `channelPoints`).

Соответствие кадров фазам в `PredictionEventListener`:

| Подписка EventSub | `phase` | `locksAt` | `endedAt` / `winningOutcomeId` |
|---|---|---|---|
| `channel.prediction.begin`, `channel.prediction.progress` | `active` | `locks_at` | нет |
| `channel.prediction.lock` | `locked` | `locked_at` | нет |
| `channel.prediction.end` | `status`: `resolved` или `canceled` | нет | `ended_at` / `winning_outcome_id` |

Кадры без `payload.event`, `id`, непустого массива `outcomes` или с неизвестным `status` пропускаются с предупреждением в лог. Ставка исхода берётся из `outcomes[].channel_points`.

### Снимок и восстановление

`GET /api/Twitch/predictions/current` (`TwitchPredictionsController`, адаптер `TwitchLibPredictionsApi`) читает прогнозы канала через Helix от имени владельца канала и возвращает конверт `{ "prediction": PredictionSnapshotDto | null }`:

- выбирается самый свежий `active` прогноз по `created_at`, если активного нет — самый свежий `locked`;
- `phase` — статус Twitch в нижнем регистре;
- для `active` при пустом `locked_at` поле `locksAt` вычисляется как `created_at` + `prediction_window` секунд;
- `outcomes[].channelPoints` заполняется из `ChannelPointsVotes` TwitchLib;
- при ошибке Helix или отсутствии токена контроллер отвечает `503` с `{ "prediction": null }`.

`MARS.ClientUi` запрашивает снимок при загрузке и при каждом восстановлении соединения с хабом (`usePredictionOverlay`). Применяются только `active` и `locked` из снимка; снимок не перетирает живые события, пришедшие после начала запроса, и не скрывает показ результата. Ошибка запроса (в том числе `503`) снимок не применяет, оверлей продолжает ждать живые события.

## Подписки EventSub и права

`EventSubSubscriptionPlan.Required` содержит обязательные подписки `channel.prediction.begin`, `channel.prediction.progress`, `channel.prediction.lock`, `channel.prediction.end` версии `1` с условием `ConditionKind.Broadcaster` (`broadcaster_user_id = TwitchConstants.ChannelId`). Этот же список используют создание подписок и периодическая сверка `EventSubService`: отсутствующие, отключённые или подписки другой версии пересоздаются, при переподключении WebSocket в новой сессии подписки создаются заново.

Для чтения прогнозов и подписок EventSub нужен токен владельца канала со скоупами `channel:read:predictions` и `channel:manage:predictions`. Оба скоупа уже входят в ссылку авторизации владельца `TwitchAuthorizationLink`; токен бота запрашивает только чатовые права. Если у действующего токена владельца этих прав нет или они отозваны, Twitch отклонит подписки и запрос снимка; нужна повторная авторизация владельца по ссылке.

## Отображение исходов

`Predictions.tsx` и `model.ts` — источник истины по вёрстке и расчётам; ниже краткое поведение.

- Два исхода: парная раскладка, цвета Twitch `blue`/`pink` сопоставляются фиксированной палитре `PAIR_PALETTE`.
- От трёх до десяти исходов: собственная палитра `MULTI_OUTCOME_PALETTE` без цветов Twitch; при числе исходов больше пяти легенда переносится в две строки (`legendColumnCount`).
- Сумма Channel Points переводится в компактный формат (`Intl.NumberFormat`, например `15K`); при нулевой сумме проценты делятся поровну.
- Проценты целые и в сумме дают 100 (распределение по наибольшим остаткам); исход без ставок показывает `0%`, ненулевая ставка меньше 1% — `<1%`. Ширина сегментов полосы пропорциональна точной доле ставок, исходы с нулём ставок в полосу не попадают.
- Процент внутри сегмента показывается, только если помещается по детерминированному правилу `canFitBarLabel`; иначе процент выводится в легенде.

## Звуки и лицензия

Звуковые подсказки лежат в `src/MARS.ClientUi/src/overlays/Predictions/assets/sounds/`: `start.ogg`, `lock.ogg`, `win.ogg`, `cancel.ogg`. Это Ogg Vorbis из наборов Kenney (Interface Sounds, Music Jingles) под лицензией CC0 1.0; происхождение каждого файла и ссылки на паки зафиксированы в `SOURCES.md`. Воспроизведение реализует `sound.ts`: новый звук останавливает предыдущий (`stopPredictionSound`).

Подсказки звучат только на живых переходах: начало нового прогноза — `start`, переход `active` → `locked` — `lock`, `resolved` — `win`, `canceled` — `cancel`. Снимок при загрузке или переподключении и повторные события звука не вызывают.

## Проверка

Модульные тесты backend не требуют сети и реального Twitch: контроллер и адаптер Helix работают через заглушки HTTP, слушатель получает синтетические кадры EventSub.

```powershell
dotnet test tests/MARS.Twitch.Tests/MARS.Twitch.Tests.csproj -c Release -- --filter-class "*TwitchPredictionsController*" --filter-class "*EventSubSubscriptionPlan*" --filter-class "*TwitchLibPredictionsApi*"
dotnet test tests/MARS.Alerts.Tests/MARS.Alerts.Tests.csproj -c Release -- --filter-class "*PredictionEventListener*" --filter-class "*PredictionWireContract*"
```

Интеграционный тест `tests/MARS.Alerts.Integration.Tests/PredictionHubIntegrationTests.cs` поднимает реальный хост `MARS.Alerts`, PostgreSQL и RabbitMQ, подключает настоящий SignalR-клиент к `hubs/overlay` и публикует сырой кадр `channel.prediction.lock` через шину (`EventSubRawEventPublisher`), проверяя camelCase-полезную нагрузку `Prediction`:

```powershell
dotnet test tests/MARS.Alerts.Integration.Tests/MARS.Alerts.Integration.Tests.csproj -c Release -- --filter-class "*PredictionHubIntegrationTests*"
```

Frontend-проверка:

```bash
cd src/MARS.ClientUi && yarn type-check && yarn test --run src/overlays/Predictions && yarn build
```

Тесты `src/MARS.ClientUi/src/overlays/Predictions/*.test.*` покрывают разбор снимка и событий, автомат фаз, расчёты процентов, раскладку, звук и хук загрузки; Storybook `Predictions.stories.tsx` показывает состояния и демонстрацию звуков.

## Живая проверка

Живой сценарий требует внешних ресурсов и в автоматические тесты не входит: OAuth-токена владельца канала со скоупами `channel:read:predictions` и `channel:manage:predictions`, реального канала Twitch с доступными предсказаниями, запущенных сервисов MARS с RabbitMQ/PostgreSQL и браузерного источника в OBS. Граница автоматических тестов — заглушка HTTP Helix и публикация сырого кадра EventSub в RabbitMQ.

1. Авторизуйте владельца канала с нужными скоупами (при необходимости переавторизуйте токен), убедитесь, что EventSub подключён и подписки `channel.prediction.begin/progress/lock/end` активны, а `GET /api/Twitch/predictions/current` возвращает `prediction` при запущенном прогнозе.
2. Откройте `/predictions` в браузерном источнике OBS: проверьте прозрачный фон, масштабирование от ширины источника и звук через микшер OBS.
3. Запустите предсказание: появление оверлея и звук `start`, обратный отсчёт и рост ставок; после закрытия — `Закрыто` и звук `lock`; после завершения — `Победил: … — …%` на 5 секунд и звук `win`; при отмене — мгновенное скрытие и звук `cancel`.
4. Перезагрузите браузерный источник во время активного прогноза: состояние должно восстановиться из снимка без звука.
