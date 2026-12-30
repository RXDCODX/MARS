# Голосовая активация медиа-алертов

Показ медиа-алертов по ключевым словам, распознанным в речи с микрофона: OBS-оверлей `/speech-recognition` отправляет подтверждённые коммиты ASR в `MARS.Alerts`, событие проходит через RabbitMQ, а `MARS.Alerts` подбирает алерт по скользящему окну слов, проверяет паузу и кулдауны, подставляет данные стримера и отправляет алерт в `AlertsHub`. Источник истины — `src/MARS.Alerts/MARS.Alerts.Api/Controllers/SpeechCommitsController.cs`, `src/MARS.Alerts/MARS.Alerts.Api/Controllers/VoiceActivationController.cs`, `src/MARS.Alerts/MARS.Alerts.Application.TwitchMessages/VoiceActivation`, `src/MARS.Modules.Alerts/MARS.Modules.Alerts.Infrastructure.Postgres/Services/VoiceActivationSettingsService.cs`, `src/MARS.Shared/MARS.Shared.Contracts/Messaging/SpeechTranscriptCommittedEvent.cs`, `src/MARS.MediaStorage/MARS.MediaStorage.Models/MediaMetaInfo.cs`, `src/MARS.Twitch/MARS.Twitch.Infrastructure/Services/UserSync/TwitchUserSyncService.cs`, `src/MARS.ClientUi/src/shared/api/manual/voiceActivation.ts`, `src/MARS.ClientUi/src/overlays/VoiceClips`, `src/MARS.ClientUi/src/pages/MediaInfoPage`, `src/MARS.Gateway/appsettings.json` и тесты из раздела [Исходники и тесты](#исходники-и-тесты). Распознавание речи и триггеры голосовых клипов описаны в [Голосовых клипах Twitch](voice-clips.md).

## Назначение и поток данных

1. **Распознавание и отправка commit.** OBS-оверлей `/speech-recognition` (компонент `VoiceClipsOverlay`, хук `useVoiceClipsOverlay`) слушает микрофон через `TinyAsrEngine` и на каждом событии `commit` отправляет `POST /api/Alerts/speech/commits` с телом `{ sessionId, text }`. `text` — слова коммита, склеенные пробелом и обрезанные по краям; `sessionId` — UUID, создаваемый хуком при старте каждой сессии ASR (`crypto.randomUUID()`). Запрос отправляется без ожидания ответа и без повторов; ошибка сети или API не влияет на распознавание и на триггеры голосовых клипов. Тот же `commit` по-прежнему передаётся в `KeywordStreamMatcher` и может создать клип Twitch.
2. **Публикация события.** `SpeechCommitsController` проверяет тело, при необходимости отбрасывает пустой текст и текст при включённой паузе (оба случая — `202`), затем публикует `SpeechTranscriptCommittedEvent` (`SessionId`, `Text`, `CommittedAtUtc`) через Wolverine `IMessageBus`. Имя exchange вычисляет `MarsMessageNaming.ExchangeNameFor` — `mars.speech-transcript-committed`; правила шины — в [Межсервисные события: Wolverine + RabbitMQ](../architecture/messaging-wolverine.md).
3. **Доставка в Alerts.** Событие принимает `SpeechTranscriptCommittedListener` (`MarsEventListener<SpeechTranscriptCommittedEvent>` в сборке `MARS.Alerts.Application.TwitchMessages`); его отдельная очередь по правилам `MarsQueues` — `mars.alerts.speech-transcript-committed.speech-transcript-committed`. Пустой `Text` слушатель игнорирует.
4. **Отбор и показ.** `VoiceTriggerAlertDispatcher` читает настройки голосовой активации, повторно проверяет `IsPaused`, получает включённые алерты через `IEnabledAlertSource` (`MediaStorageEnabledAlertSource` → gRPC `GetAllAlertsAsync` в `MARS.MediaStorage`) и вызывает `VoiceTriggerActivationService.SelectAlert`. Если алерт выбран, диспетчер клонирует его, подставляет плейсхолдеры `{user.text}`, `{user.name}`, `{user.color}`, отправляет `AlertEvent` через `IHubContext<AlertsHub, IAlertsHub>.Clients.All.Alert(...)` и пишет в лог информацию о показе.
5. **Отображение.** Алерт показывают оверлеи, подключённые к `AlertsHub`; голосовая активация не создаёт отдельного способа показа и использует тот же `AlertEvent`, что и остальные триггеры алертов.

Важно: оверлей `/speech-recognition` — единственная точка микрофона и ASR для этой функции, но он запускает распознавание только при непустом списке сохранённых фраз голосовых клипов (`GET /api/Twitch/voice-clips/settings`). Если фраз нет, оверлей находится в статусе «Ожидание фраз: в настройках нет ключевых фраз.» и коммиты в голосовую активацию не отправляются. Подробности ожидания фраз, ретраев и настроек — в [Голосовых клипах Twitch](voice-clips.md#маршрут-и-обычный-режим).

## Настройки и хранение

Настройки хранятся в PostgreSQL в схеме `alerts`, таблица `alerts."VoiceActivationSettings"` — одна строка с `Id = 1`. Миграция `20261230084814_AddVoiceActivation` (`src/MARS.Modules.Alerts/MARS.Modules.Alerts.Infrastructure.Postgres/Data/Migrations`) создаёт таблицу и колонки `Id`, `IsPaused`, `GlobalCooldownSeconds`, `PerAlertCooldownSeconds`, `TranscriptWindowWords`, `UpdatedAtUtc` (`timestamp with time zone`, по умолчанию `now()`). Сущность — `VoiceActivationSettings` в `Entities/VoiceActivationSettings.cs`, конфигурация — в `AlertsDbContext`. Если строки нет, `VoiceActivationSettingsService` создаёт её со значениями по умолчанию через `CreateDefault()`: `GetAsync` — при чтении, `UpdateAsync` и `SetPausedAsync` — при успешной записи (невалидный `UpdateAsync` строку не создаёт).

| Поле | По умолчанию | Ограничения | Назначение |
|---|---|---|---|
| `IsPaused` | `false` | — | Глобальная пауза распознавания речи в оверлее и обработки коммитов |
| `GlobalCooldownSeconds` | `5` | 0–3600; `0` отключает | Минимальный интервал между показом любых голосовых алертов |
| `PerAlertCooldownSeconds` | `30` | 0–3600; `0` отключает | Минимальный интервал повторного показа одного алерта |
| `TranscriptWindowWords` | `20` | 5–100 | Размер скользящего окна последних распознанных слов |
| `UpdatedAtUtc` | текущее время UTC | — | Время последнего изменения строки |

`VoiceActivationSettingsService` дополнительно валидирует диапазоны перед записью; `UpdateAsync` меняет только три числовых параметра и сохраняет текущий `IsPaused`, `SetPausedAsync` меняет только `IsPaused`. Ошибки чтения/записи логируются (`Failed to read voice activation settings`, `Failed to save voice activation settings`, `Failed to save voice activation pause state`) и возвращают `OperationResult.Fail` с текстом ошибки.

Включение голосовой активации для конкретной записи хранится в `MARS.MediaStorage`: `MediaMetaInfo.IsVoiceActivationEnabled` (`bool`, по умолчанию `true`) в `src/MARS.MediaStorage/MARS.MediaStorage.Models/MediaMetaInfo.cs`. Миграция `20261230084811_AddVoiceActivation` (`src/MARS.MediaStorage/MARS.MediaStorage.Infrastructure.Postgres/Migrations`) добавляет колонку `MetaInfo_IsVoiceActivationEnabled` в таблицу `mediastorage."Alerts"` с `defaultValue: true`, поэтому все существующие и новые записи включены, пока флаг явно не выключен. Поле входит в gRPC-контракт: `MediaMetaInfo.is_voice_activation_enabled = 11` в `src/MARS.Shared/MARS.Shared.Contracts/Protos/media_storage/media_storage.proto`, маппинг — в `MediaStorageGrpcService` и `MediaStorageApi`. В сгенерированном контракте ClientUi поле необязательное (`isVoiceActivationEnabled?: boolean` в `src/MARS.ClientUi/src/shared/api/types/data-contracts.ts`).

## REST API

Базовые пути — `/api/Alerts/voice-activation` (`VoiceActivationController`) и `/api/Alerts/speech` (`SpeechCommitsController`). Gateway проксирует `/api/Alerts/{**remainder}` на кластер `alerts` маршрутом `alerts-api` в `src/MARS.Gateway/appsettings.json` (проверяется `AlertsVoiceActivationRouteTests`). Тела запросов и DTO сериализуются с camelCase-именами полей; формат ошибок — JSON `{ "error": "текст" }`.

| Метод и путь | Тело | Ответ | Статусы |
|---|---|---|---|
| `GET /api/Alerts/voice-activation/settings` | — | `VoiceActivationSettingsDto`: `globalCooldownSeconds`, `perAlertCooldownSeconds`, `transcriptWindowWords`, `isPaused` | `200`, `500` |
| `PUT /api/Alerts/voice-activation/settings` | `VoiceActivationSettingsUpdateRequest`: `globalCooldownSeconds`, `perAlertCooldownSeconds`, `transcriptWindowWords` | обновлённый `VoiceActivationSettingsDto` (включая `isPaused`) | `200`, `400`, `500` |
| `POST /api/Alerts/voice-activation/pause` | `VoiceActivationPauseRequest`: `paused` | полный `VoiceActivationSettingsDto` | `200`, `400`, `500` |
| `POST /api/Alerts/speech/commits` | `SpeechTranscriptCommitRequest`: `sessionId`, `text` | пустое тело | `202`, `400`, `503` |

Условия и ошибки:

- `GET /settings` при отсутствии строки создаёт строку со значениями по умолчанию и возвращает `200`; при ошибке чтения — `500` с `{ "error": "..." }`.
- `PUT /settings` требует непустое тело; значения вне диапазонов возвращают `400` с текстом (`Глобальный кулдаун должен быть от 0 до 3600 секунд.`, `Кулдаун алерта должен быть от 0 до 3600 секунд.`, `Окно распознавания должно быть от 5 до 100 слов.`). Отсутствующее/пустое тело — `400` «Тело запроса не передано.». Ошибка сохранения — `500`.
- `POST /pause` с телом `{ paused: true }` включает паузу, `{ paused: false }` снимает; отсутствующее тело — `400` «Тело запроса не передано.», ошибка сохранения — `500`. Ответ содержит все поля настроек.
- `POST /commits` обрезает `sessionId` и `text` по краям. `400`: отсутствующее тело, пустой `sessionId`, `sessionId` длиннее 128 символов, `text` длиннее 4096 символов. Пустой (или отсутствующий) `text` после проверки `sessionId` возвращает `202` без чтения настроек и без публикации. При включённой паузе возвращается `202` без публикации (в отладочный лог пишется `Голосовая активация на паузе; текст из сессии ... отброшен`). Если настройки недоступны — `503` `{ "error": "Настройки голосовой активации недоступны." }`, если `IMessageBus` не зарегистрирован (сервис запущен без RabbitMQ) — `503` `{ "error": "Шина сообщений недоступна." }`. Успешная публикация — `202`; событие содержит нормализованные `SessionId`, `Text` и `CommittedAtUtc` из `TimeProvider`.

## Сопоставление, окно и кулдауны

Правила реализует `VoiceTriggerActivationService` (`src/MARS.Alerts/MARS.Alerts.Application.TwitchMessages/VoiceActivation/VoiceTriggerActivationService.cs`); `VoiceTriggerAlertDispatcher.DispatchAsync` вызывает `SelectAlert` для каждого события.

- **Кандидаты.** Из списка включённых алертов остаются только записи с `MetaInfo.IsEnabled == true`, `MetaInfo.IsVoiceActivationEnabled == true` и непустым `TextInfo.TriggerWord`.
- **Окно слов на сессию.** Для каждого `SessionId` хранится очередь последних слов `TranscriptWindowWords`: слова коммита разбиваются по пробельным символам и добавляются в конец, лишние удаляются из начала. Текст окна — слова через пробел. Сессии живут в памяти и удаляются при следующем вызове `SelectAlert`, если не было активности 30 минут (`StaleSessionTimeout`).
- **Сопоставление.** `TriggerWordMatcher.Match(voiceAlerts, windowText)` применяет те же правила, что и для сообщений чата (`src/MARS.Alerts/MARS.Alerts.Application.TwitchMessages/TriggerWords/TriggerWordMatcher.cs`): токены триггера разбиваются с учётом кавычек, регулярное выражение получает границы слова `\b`, если они не заданы явно, используется `RegexOptions.IgnoreCase | Singleline | NonBacktracking`; нескомпилировавшийся токен сравнивается как слово, а фраза с пробелом дополнительно ищется подстрокой. Один алерт возвращается не более одного раза, даже если совпало несколько его токенов.
- **Без повтора, пока триггер в окне.** Для сессии хранится множество `PreviousMatched` — идентификаторы алертов, совпавших на предыдущем коммите. Совпадения, уже входившие в `PreviousMatched`, исключаются; затем `PreviousMatched` заменяется текущим множеством совпавших. Поэтому алерт показывается при первом появлении триггера в окне и подавляется, пока триггер остаётся в окне следующих коммитов; после выхода из окна и нового появления он снова может сработать (с учётом кулдаунов).
- **Кулдауны.** Глобальный кулдаун (`GlobalCooldownSeconds`) блокирует любой показ, если с последнего показанного голосового алерта прошло меньше указанного времени. Персональный кулдаун (`PerAlertCooldownSeconds`) блокирует повтор конкретного алерта. `0` отключает соответствующий кулдаун. Проверяется сначала глобальный, затем персональный; подавленные совпадения отбрасываются и не ставятся в очередь.
- **Выбор.** Из оставшихся подходящих алертов выбирается случайный (`Random.Shared.Shuffle`); время показа записывается и в общий, и в персональный кулдаун только для выбранного алерта. Лог показа: `Алерт {AlertId} показан по распознанной речи в сессии {SessionId}`.
- **Состояние в памяти.** Окно слов, `PreviousMatched`, время последнего показа и глобальный кулдаун живут в памяти процесса `MARS.Alerts` и не сохраняются в БД; перезапуск сервиса сбрасывает их, а несколько экземпляров сервиса не разделяют состояние между собой.

`VoiceTriggerAlertDispatcher` читает настройки при каждом событии. Если чтение не удалось, пишется предупреждение `Настройки голосовой активации недоступны: ...` и событие игнорируется; при `IsPaused == true` обработка прекращается без запроса алертов и профиля стримера. Если `IEnabledAlertSource` вернул `null` или пустой список, событие также игнорируется.

## Пауза и независимость от голосовых клипов

`IsPaused` — глобальный переключатель голосовой активации. Он проверяется на двух границах: `SpeechCommitsController` отвечает `202` и не публикует событие, а `VoiceTriggerAlertDispatcher` дополнительно не обрабатывает событие, пришедшее в момент паузы.

В браузере пауза действует только на оверлей `/speech-recognition`:

- `useVoiceClipsOverlay` опрашивает `GET /api/Alerts/voice-activation/settings` каждые 2 секунды (`VOICE_ACTIVATION_POLL_MS = 2000` в `src/MARS.ClientUi/src/overlays/VoiceClips/voiceClipsOverlayUi.ts`); ошибка опроса игнорируется и не останавливает уже запущенное распознавание.
- При `isPaused: true` хук останавливает текущую сессию, освобождает микрофон и движок, очищает матчер, таймер повтора и транскрипт, переводит статус в «Распознавание речи приостановлено.» и не запускает новую сессию, даже если настройки фраз изменились. В debug-панели появляется бейдж «Пауза».
- Пока пауза включена, коммиты не отправляются (`POST /api/Alerts/speech/commits` не вызывается). После снятия паузы хук запускает новую сессию ASR с новым `sessionId`, если список сохранённых фраз не пуст; если фраз нет — остаётся в ожидании фраз. Кулдауны и окно в `MARS.Alerts` при паузе не сбрасываются (сессии в памяти удаляются только по 30-минутной неактивности или при перезапуске сервиса).

Страница `/voice-clips` и её режимы «Прослушивание» и «Проверка» не читают настройки голосовой активации и не зависят от паузы: распознавание на странице, ручной и авто-триггеры голосовых клипов продолжают работать. Глобальная пауза останавливает только OBS-оверлей `/speech-recognition` (микрофон и движок), публикацию коммитов в голосовую активацию и показ голосовых алертов. При этом хук оверлея по-прежнему использует `GET /api/Twitch/voice-clips/settings` для языка, фраз и чувствительности и `POST /api/Twitch/voice-clips/trigger` для клипов.

## Подстановки и профиль стримера

Перед отправкой в хаб выбранный алерт клонируется (`CloneTo()`), чтобы не менять исходную запись, и к клону применяются существующие расширения `MediaInfoExtensions` (`src/MARS.Alerts/MARS.Alerts.Application/Extensions/MediaInfoExtensions.cs`):

| Плейсхолдер | Значение | Где заменяется |
|---|---|---|
| `{user.text}` | Текст текущего коммита, обрезанный по краям; если начинается с `@`, ведущий `@` отбрасывается | `TextInfo.Text` |
| `{user.name}` | `TwitchUserDto.DisplayName` профиля стримера (не логин) | `TextInfo.Text` |
| `{user.color}` | `TwitchUserDto.ChatColor` профиля стримера | `TextInfo.TextColor` и `TextInfo.KeyWordsColor` |

Профиль стримера получает `TwitchStreamerProfileSource` (`IStreamerProfileSource`): он вызывает gRPC `IMarsGrpcClient.Twitch.EnsureUserByLoginAsync(TwitchConstants.Channel, ...)` и возвращает строку владельца канала из `twitch.TwitchUsers`; при `RpcException` или другой ошибке пишет предупреждение `Не удалось получить профиль стримера {Login} из MARS.Twitch` и возвращает `null`. Диспетчер нормализует профиль (`NormalizeStreamer`): если у профиля непустые `DisplayName` и `ChatColor`, значения используются как есть; иначе пишется предупреждение `Профиль стримера недоступен или неполный; используется резервное имя ... и цвет ...`, а пустые поля заменяются резервными: имя и логин `rxdcodx` (`TwitchConstants.Channel`), цвет `#FFFFFF`, `TwitchId` — `TwitchConstants.ChannelId`. Непустые поля существующего профиля при этом сохраняются.

Чтобы строка владельца канала существовала и не устаревала без сообщений чата, `TwitchUserSyncService` в `MARS.Twitch` (`src/MARS.Twitch/MARS.Twitch.Infrastructure/Services/UserSync/TwitchUserSyncService.cs`, зарегистрирован как hosted service в `src/MARS.Twitch/MARS.Twitch.Host/Program.cs`) сразу при старте и далее раз в час (`OwnerSyncInterval = 1 час`) вызывает `GetUserInfoAsync(TwitchConstants.ChannelId)` и `GetUserChatColorAsync(TwitchConstants.ChannelId)`. Строка ищется по `TwitchId`, затем по логину в нижнем регистре; при отсутствии создаётся, иначе обновляются изменившиеся `UserLogin`, `DisplayName`, непустые `ProfileImageUrl` и `ChatColor`, а также `LastUpdated`. Ошибки синхронизации и отсутствие данных API логируются предупреждениями (`Не удалось синхронизировать владельца канала Twitch из API`, `Не удалось получить данные владельца канала Twitch {Login} из API`) и не останавливают фоновую службу.

## Интерфейс ClientUi

### Страница `/media-info`

`MediaInfoListPage` (`src/MARS.ClientUi/src/pages/MediaInfoPage/MediaInfoListPage.tsx`) в шапке показывает блок `VoiceActivationControls` из `useVoiceActivationPause`: статус «Проверка статуса распознавания…», «Распознавание активно», «Распознавание приостановлено», «Статус распознавания недоступен», кнопку «Приостановить распознавание»/«Возобновить распознавание» (вызывает `POST /api/Alerts/voice-activation/pause`, на время запроса блокируется) и `Alert` с ошибкой. `useVoiceActivationPause` опрашивает `GET /api/Alerts/voice-activation/settings` каждые 3 секунды (`VOICE_ACTIVATION_STATUS_POLL_MS = 3000`), отбрасывает устаревшие ответы опроса после успешного изменения и снимает ошибку после успешного запроса. Рядом с кнопками шапки — ссылка-кнопка «Настройки голоса» на `/media-info/voice`.

В колонке действий списка у каждой записи есть `Switch` «Голосовая активация» (`switch-voice-activation-{id}`); отсутствующее поле считается включённым (`!== false`). Переключение вызывает существующий `mediaInfoApiUpdate` с полным `AlertJson`, сохраняет флаг в `MARS.MediaStorage`, блокирует переключатель на время запроса и при ошибке показывает `Alert` (используется общий блок ошибки страницы). Успешный ответ обновляет строку локально.

В форме создания/редактирования (`MediaInfoFormSections`, `MediaInfoCreatePage`, `MediaInfoEditPage`) есть `Switch` «Голосовая активация» с привязкой к `metaInfo.isVoiceActivationEnabled`. `createDefaultMediaInfo` (`mediaInfoPageHelpers.ts`) задаёт `true`; `MediaInfoEditPage` при отсутствии поля в ответе также подставляет `true`, чтобы старые записи и ответы без нового поля оставались включёнными.

### Страница `/media-info/voice`

Маршрут `/media-info/voice` («Голосовая активация медиа», тип `site`) объявлен в `mainSiteRoutes` (`src/MARS.ClientUi/src/routes/config/mainSiteRoutes.tsx`), страница — `MediaInfoVoicePage` (`src/MARS.ClientUi/src/pages/MediaInfoPage/MediaInfoVoicePage.tsx`). На странице:

- блок статуса и кнопка паузы/возобновления (`VoiceActivationControls`) с тем же 3-секундным опросом;
- форма настроек с полями «Общий кулдаун между любыми голосовыми алертами, сек» (`globalCooldownSeconds`), «Кулдаун повтора той же записи, сек» (`perAlertCooldownSeconds`), «Окно последних слов» (`transcriptWindowWords`);
- клиентская проверка целых значений в диапазонах 0–3600, 0–3600 и 5–100 с текстами ошибок и блокировкой запроса при невалидной форме; после успешного `PUT /api/Alerts/voice-activation/settings` форма обновляется ответом сервера, показывается `Alert` «Настройки голосовой активации сохранены.», ошибка показывается отдельным `Alert`; кнопки «Сохранить», «К списку медиа» (в шапке и в футере);
- начальные значения формы — 5, 30, 20 до загрузки сервера, затем однократно подставляются полученные настройки.

### Оверлей `/speech-recognition`

Маршрут оверлея переименован из `/voice-clips-overlay` в `/speech-recognition` («Распознавание речи (OBS)», тип `obs`, `OBSComponentWrapperNoHub`); старый путь `/voice-clips-overlay` оставлен как специальный маршрут с `LegacyVoiceClipsOverlayRedirect`, который на клиенте перенаправляет на `/speech-recognition` с сохранением query string (включая `?debug=1`) и hash с `replace`. Детали маршрута, debug-панели, ожидания фраз, микрофона, ретраев и Storybook-демо — в [Голосовых клипах Twitch](voice-clips.md#obs-оверлей-и-storybook); для голосовой активации в хуке добавлены описанные выше опрос паузы и отправка `commit` в `POST /api/Alerts/speech/commits`.

## Исходники и тесты

| Область | Код | Тесты |
|---|---|---|
| Alerts: API и события | `src/MARS.Alerts/MARS.Alerts.Api/Controllers/SpeechCommitsController.cs`, `SpeechTranscriptCommitRequest.cs`, `VoiceActivationController.cs`, `VoiceActivationPauseRequest.cs`, `VoiceActivationSettingsUpdateRequest.cs`; `src/MARS.Alerts/MARS.Alerts.Api/Program.cs`; `src/MARS.Shared/MARS.Shared.Contracts/Messaging/SpeechTranscriptCommittedEvent.cs` | `tests/MARS.Alerts.Tests/Controllers/SpeechCommitsControllerTests.cs`, `VoiceActivationControllerTests.cs`; `tests/MARS.Shared.Tests/Messaging/MarsMessagingInfrastructureTests.cs` |
| Alerts: сопоставление и показ | `src/MARS.Alerts/MARS.Alerts.Application.TwitchMessages/VoiceActivation/SpeechTranscriptCommittedListener.cs`, `VoiceTriggerActivationService.cs`, `VoiceTriggerAlertDispatcher.cs`; `src/MARS.Alerts/MARS.Alerts.Application/VoiceActivation/IVoiceActivationSettingsService.cs`, `VoiceActivationSettingsDto.cs`; `src/MARS.Alerts/MARS.Alerts.Application/Alerts/IStreamerProfileSource.cs`; `src/MARS.Alerts/MARS.Alerts.Application/Extensions/MediaInfoExtensions.cs`; `src/MARS.Alerts/MARS.Alerts.Application.TwitchMessages/TriggerWords/TriggerWordMatcher.cs`; `src/MARS.Alerts/MARS.Alerts.Infrastructure/Alerts/TwitchStreamerProfileSource.cs`, `MediaStorageEnabledAlertSource.cs` | `tests/MARS.Alerts.Tests/VoiceActivation/VoiceTriggerActivationServiceTests.cs`, `VoiceTriggerAlertDispatcherTests.cs` |
| Alerts: настройки в PostgreSQL | `src/MARS.Modules.Alerts/MARS.Modules.Alerts.Infrastructure.Postgres/Entities/VoiceActivationSettings.cs`, `Services/VoiceActivationSettingsService.cs`, `Data/AlertsDbContext.cs`, `Data/Migrations/20261230084814_AddVoiceActivation.cs` | `tests/MARS.Alerts.Tests/VoiceActivation/VoiceActivationSettingsServiceTests.cs` |
| MediaStorage: флаг записи | `src/MARS.MediaStorage/MARS.MediaStorage.Models/MediaMetaInfo.cs`; `src/MARS.MediaStorage/MARS.MediaStorage.Infrastructure.Postgres/Data/MediaStorageDbContext.cs`, `Migrations/20261230084811_AddVoiceActivation.cs`; `src/MARS.MediaStorage/MARS.MediaStorage.Api.Rest/Grpc/MediaStorageGrpcService.cs`; `src/MARS.Shared/MARS.Shared.Contracts/Protos/media_storage/media_storage.proto`; `src/MARS.Platform/MARS.Platform.Infrastructure.Grpc/MediaStorage/MediaStorageApi.cs` | `tests/MARS.MediaStorage.Tests/Services/VoiceActivationPersistenceTests.cs`, `tests/MARS.MediaStorage.Tests/Grpc/MediaStorageGrpcServiceTests.cs` |
| Twitch: синхронизация владельца | `src/MARS.Twitch/MARS.Twitch.Infrastructure/Services/UserSync/TwitchUserSyncService.cs`, `src/MARS.Twitch/MARS.Twitch.Host/Program.cs` | `tests/MARS.Twitch.Tests/Services/TwitchUserSyncServiceTests.cs` |
| Gateway | `src/MARS.Gateway/appsettings.json` | `tests/MARS.Gateway.Tests/AlertsVoiceActivationRouteTests.cs` |
| ClientUi: API и страницы | `src/MARS.ClientUi/src/shared/api/manual/voiceActivation.ts`, `src/MARS.ClientUi/src/shared/api/types/data-contracts.ts`, `src/MARS.ClientUi/src/pages/MediaInfoPage/MediaInfoVoicePage.tsx`, `useVoiceActivationPause.ts`, `components/VoiceActivationControls.tsx`, `MediaInfoListPage.tsx`, `MediaInfoFormSections.tsx`, `MediaInfoEditPage.tsx`, `mediaInfoPageHelpers.ts`, `src/MARS.ClientUi/src/overlays/VoiceClips/useVoiceClipsOverlay.ts`, `VoiceClipsOverlay.tsx`, `voiceClipsOverlayUi.ts`, `src/MARS.ClientUi/src/routes/config/obsComponentRoutes.tsx`, `mainSiteRoutes.tsx`, `specialRoutes.tsx`, `legacy-voice-clips-overlay-redirect.tsx`, `src/MARS.ClientUi/routes.generated.json` | `src/MARS.ClientUi/src/shared/api/manual/voiceActivation.test.ts`, `src/MARS.ClientUi/src/pages/MediaInfoPage/MediaInfoVoicePage.test.tsx`, `useVoiceActivationPause.test.tsx`, `MediaInfoListPage.test.tsx`, `MediaInfoEditPage.test.tsx`, `MediaInfoFormSections.test.tsx`, `mediaInfoPageHelpers.test.ts`, `src/MARS.ClientUi/src/overlays/VoiceClips/useVoiceClipsOverlay.test.tsx`, `VoiceClipsOverlay.test.tsx`, `src/MARS.ClientUi/src/routes/config/routes.test.tsx`, `src/MARS.ClientUi/src/routes/Routes.test.tsx` |

## Проверка

Backend (фильтры Microsoft.Testing.Platform передаются после `--`):

```powershell
dotnet test tests/MARS.Alerts.Tests/MARS.Alerts.Tests.csproj -c Release -- --filter-class "*VoiceActivation*" --filter-class "*SpeechCommits*" --filter-class "*VoiceTrigger*"
dotnet test tests/MARS.MediaStorage.Tests/MARS.MediaStorage.Tests.csproj -c Release -- --filter-class "*VoiceActivationPersistenceTests*" --filter-class "*MediaStorageGrpcServiceTests*"
dotnet test tests/MARS.Twitch.Tests/MARS.Twitch.Tests.csproj -c Release -- --filter-class "*TwitchUserSyncServiceTests*"
dotnet test tests/MARS.Gateway.Tests/MARS.Gateway.Tests.csproj -c Release -- --filter-class "*AlertsVoiceActivationRouteTests*"
dotnet test tests/MARS.Shared.Tests/MARS.Shared.Tests.csproj -c Release -- --filter-class "*MarsMessagingInfrastructureTests*"
```

Тесты `SpeechCommitsControllerTests` и `VoiceActivationControllerTests` проверяют контракт статусов/полей на моках; `VoiceActivationSettingsServiceTests` — реальный PostgreSQL через Testcontainers и настоящие миграции: создание строки по умолчанию с `Id = 1`, сохранение значений с сохранением паузы, отклонение диапазонов, схему `alerts`, проброс отмены. `VoiceTriggerActivationServiceTests` проверяют окно, подавление повтора триггера в окне, персональный и глобальный кулдауны, нулевые кулдауны, случайный выбор, отключённые флаги и очистку сессий через 30 минут; `VoiceTriggerAlertDispatcherTests` — подстановку плейсхолдеров, резервный профиль, игнорирование паузы и обработку события слушателем. `VoiceActivationPersistenceTests` проверяют умолчание `true` и сохранение флага в `MARS.MediaStorage`, `MediaStorageGrpcServiceTests` — передачу флага в gRPC, `TwitchUserSyncServiceTests` — создание/обновление владельца из данных API. `AlertsVoiceActivationRouteTests` и `MarsMessagingInfrastructureTests` закрепляют маршрут Gateway и имя exchange `mars.speech-transcript-committed`.

Frontend:

```bash
cd src/MARS.ClientUi && npx tsc -b --noEmit && yarn test --run src/shared/api/manual/voiceActivation.test.ts src/pages/MediaInfoPage src/overlays/VoiceClips src/routes && yarn build
```

Тесты ClientUi проверяют клиент `VoiceActivationApi` (методы, тела, DTO-валидация, ошибки), страницу настроек и паузу, переключатель в списке и форме, опрос паузы, отправку `commit` с общим `sessionId` сессии и новым после перезапуска, игнорирование ошибок отправки, остановку ASR на паузе и отсутствие `commit` в паузе, а также перенос `/voice-clips-overlay?debug=1` на `/speech-recognition?debug=1`. Сквозная проверка в браузере требует запущенных PostgreSQL, RabbitMQ, `MARS.Alerts`, `MARS.MediaStorage`, `MARS.Twitch`, Gateway, открытого оверлея `/speech-recognition` с разрешённым микрофоном и непустых сохранённых фраз голосовых клипов; синхронизация профиля стримера требует действующего доступа к Twitch API, а показ алерта — подключённого к `AlertsHub` оверлея.

## Диагностика

- **UI и Network.** В DevTools → Network ищите `GET`/`PUT /api/Alerts/voice-activation/settings` (опрос паузы из оверлея — каждые 2 с, из `/media-info` и `/media-info/voice` — каждые 3 с), `POST /api/Alerts/voice-activation/pause` и `POST /api/Alerts/speech/commits` (ожидается `202`; ошибки отправки коммита намеренно не показываются и не останавливают распознавание). Статус оверлея и бейдж «Пауза» видны на `/speech-recognition?debug=1`; в обычном режиме оверлей ничего не рендерит, но продолжает слушать микрофон, если нет паузы. В `localStorage` по-прежнему хранится только выбранный микрофон (`voiceClipsOverlay.microphoneId`).
- **API.** Если коммиты возвращают `400` — проверьте `sessionId` (не пустой, до 128 символов) и `text` (до 4096 символов); `503` означает недоступность настроек (`alerts."VoiceActivationSettings"`) или отсутствие `IMessageBus` (RabbitMQ не настроен); `202` при включённой паузе — штатное отбрасывание. Проверить настройки и паузу можно через `GET /api/Alerts/voice-activation/settings`, снять/поставить паузу — через `POST /api/Alerts/voice-activation/pause`.
- **Логи `MARS.Alerts`.** Предупреждения: `Не удалось прочитать настройки голосовой активации: ...` (контроллер коммитов), `Настройки голосовой активации недоступны: ...` (диспетчер), `Профиль стримера недоступен или неполный; используется резервное имя ... и цвет ...`, `Не удалось получить профиль стримера ... из MARS.Twitch`, `Не удалось получить список включённых алертов из MediaStorage`. Информация: `Алерт ... показан по распознанной речи в сессии ...`. Ошибки сервиса настроек — `Failed to read voice activation settings`, `Failed to save voice activation settings`, `Failed to save voice activation pause state`. Если алерт не показывается, проверьте: паузу, кулдауны (глобальный и персональный), флаги `MetaInfo.IsEnabled` и `MetaInfo.IsVoiceActivationEnabled`, непустой `textInfo.triggerWord`, попадание триггера в окно последних слов и доставку события из RabbitMQ.
- **RabbitMQ.** Exchange `mars.speech-transcript-committed`, очередь слушателя `mars.alerts.speech-transcript-committed.speech-transcript-committed` и DLQ `mars.alerts.dlq` (правила — в [Межсервисные события: Wolverine + RabbitMQ](../architecture/messaging-wolverine.md)); при проблемах доставки смотрите привязку очереди и dead-letter сообщения.
- **БД.** В `alerts."VoiceActivationSettings"` одна строка `Id = 1`: `IsPaused`, `GlobalCooldownSeconds`, `PerAlertCooldownSeconds`, `TranscriptWindowWords`, `UpdatedAtUtc`. В `mediastorage."Alerts"` колонка `MetaInfo_IsVoiceActivationEnabled` показывает, разрешена ли голосовая активация конкретной записи. В `twitch."TwitchUsers"` строка владельца (`TwitchId` `785975641` или логин `rxdcodx`) должна содержать актуальные `DisplayName` и `ChatColor`; если она устарела, проверьте логи фоновой синхронизации `MARS.Twitch` и доступ к Twitch API.

## Ограничения

- Состояние сопоставления (окно слов, `PreviousMatched`, персональный и глобальный кулдауны) хранится только в памяти процесса `MARS.Alerts`: перезапуск сбрасывает его, а несколько экземпляров сервиса не координируют показ между собой. Подавленные совпадения не повторяются и не ставятся в очередь.
- Коммиты отправляются из браузера без ожидания ответа и без повторов; при сетевой ошибке или `5xx` текст коммита теряется. Отправляются только `commit`-события, partial-текст в голосовую активацию не идёт.
- Оверлей не запускает микрофон и ASR, если в настройках голосовых клипов нет сохранённых фраз, — в этом случае голосовая активация не получает коммитов. Пауза останавливает только оверлей `/speech-recognition`; страница `/voice-clips` и её распознавание не затрагиваются.
- Для показа нужен запущенный `MARS.Alerts` с RabbitMQ (иначе `POST /commits` вернёт `503`), включённый алерт с непустым `TriggerWord` и подключённый к `AlertsHub` оверлей. Сопоставление использует regex-правила чата; в триггерах с неподдерживаемыми `NonBacktracking` конструкциями выражение пропускается.
- Профиль стримера зависит от gRPC `MARS.Twitch` и строки `TwitchUsers`; при недоступности или неполном профиле используются резервные `rxdcodx` и `#FFFFFF`. Синхронизация владельца в `MARS.Twitch` выполняется при старте и раз в час, поэтому свежесть `DisplayName`/`ChatColor` ограничена этим интервалом и доступностью Twitch API.
- Живой показ алерта, микрофон и синхронизация с Twitch API в автоматических тестах не проверяются: для них нужны реальный браузер с разрешённым микрофоном и сохранёнными фразами, запущенный стек сервисов и действующий доступ к Twitch API.
