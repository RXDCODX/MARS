# Голосовые клипы Twitch

Автоматическое и ручное создание нативных клипов Twitch по фразам, распознанным локально в браузере: ClientUi слушает микрофон или проверяет файл через tinyasr, сопоставляет текст с сохранёнными фразами и вызывает API `MARS.Twitch`, который ведёт настройки, серверный кулдаун и историю в PostgreSQL и обращается к Twitch Helix. Готовые клипы фоновая служба `MARS.Twitch` отправляет в чат Twitch и администраторам Telegram по настраиваемым шаблонам. Тот же движок распознавания используется в OBS-оверлее `/speech-recognition` (прежний адрес `/voice-clips-overlay` перенаправляется на него) и Storybook-демо; каждый подтверждённый коммит речи дополнительно отправляется в голосовую активацию медиа-алертов (см. [Голосовая активация медиа-алертов](media-voice-activation.md)). Источник истины — `src/MARS.ClientUi/src/shared/asr`, `src/MARS.ClientUi/src/shared/voiceClips/keywordMatcher.ts`, `src/MARS.ClientUi/public/tinyasr`, `src/MARS.ClientUi/src/overlays/VoiceClips`, `src/MARS.ClientUi/src/routes/config/obsComponentRoutes.tsx`, `src/MARS.ClientUi/src/routes/config/specialRoutes.tsx`, `src/MARS.ClientUi/src/routes/config/legacy-voice-clips-overlay-redirect.tsx`, `src/MARS.ClientUi/src/shared/api/manual/voiceClips.ts`, `src/MARS.ClientUi/src/shared/api/manual/voiceActivation.ts`, `src/MARS.ClientUi/src/pages/VoiceClipsPage/voiceClipsUi.ts`, `src/MARS.ClientUi/src/pages/VoiceClipsPage/components/VoiceClipsSettingsCard.tsx`, `src/MARS.Twitch/MARS.Twitch.Api/Controllers/VoiceClipsController.cs`, `src/MARS.Twitch/MARS.Twitch.Infrastructure/Services/VoiceClips/VoiceClipsService.cs`, `src/MARS.Twitch/MARS.Twitch.Infrastructure/Services/VoiceClips/VoiceClipNotificationTemplates.cs`, `src/MARS.Twitch/MARS.Twitch.Infrastructure/Services/VoiceClips/VoiceClipNotificationSender.cs`, `src/MARS.Twitch/MARS.Twitch.Infrastructure/Services/VoiceClips/VoiceClipNotificationProcessor.cs`, `src/MARS.Twitch/MARS.Twitch.Infrastructure/Services/VoiceClips/VoiceClipNotificationWorker.cs`, `src/MARS.Twitch/MARS.Twitch.Infrastructure/Services/VoiceClips/VoiceClipNotificationData.cs`, `src/MARS.Twitch/MARS.Twitch.Domain/Entities/VoiceClipSettings.cs`, `src/MARS.Twitch/MARS.Twitch.Domain/Entities/VoiceClipHistoryEntry.cs`, `src/MARS.Twitch/MARS.Twitch.Infrastructure/Data/Migrations/20261228080344_AddVoiceClips.cs`, `src/MARS.Twitch/MARS.Twitch.Infrastructure/Data/Migrations/20261228152430_AddVoiceClipNotifications.cs`, `src/MARS.Shared/MARS.Shared.Constants/Twitch/VoiceClipConstants.cs`, `src/MARS.Twitch/MARS.Twitch.Host/Program.cs`, `src/MARS.Gateway/appsettings.json`, тесты `tests/MARS.Twitch.Tests/Controllers/VoiceClipsControllerTests.cs`, `tests/MARS.Twitch.Tests/Services/VoiceClipsServiceTests.cs`, `tests/MARS.Twitch.Tests/Services/VoiceClipsNotificationSettingsTests.cs`, `tests/MARS.Twitch.Tests/Services/VoiceClipNotificationProcessorTests.cs`, `tests/MARS.Twitch.Tests/Services/VoiceClipNotificationSenderTests.cs`, `tests/MARS.Twitch.Tests/Services/VoiceClipNotificationTemplatesTests.cs`, `tests/MARS.Twitch.Tests/Services/TwitchClipsApiTests.cs`, `src/MARS.ClientUi/src/shared/asr/*.test.ts`, `src/MARS.ClientUi/src/shared/voiceClips/keywordMatcher.test.ts`, `src/MARS.ClientUi/src/shared/api/manual/voiceClips.test.ts`, `src/MARS.ClientUi/src/pages/VoiceClipsPage/VoiceClipsPage.test.tsx`, `src/MARS.ClientUi/src/pages/VoiceClipsPage/voiceClipsUi.test.ts`, `src/MARS.ClientUi/src/overlays/VoiceClips/*.test.ts*`, `src/MARS.ClientUi/src/routes/config/routes.test.tsx`, `src/MARS.ClientUi/src/overlays/overlayStoriesCoverage.test.ts`.

## Устройство и поток данных

1. **Распознавание в браузере.** `TinyAsrEngine` (`src/MARS.ClientUi/src/shared/asr/TinyAsrEngine.ts`) запускает Worker `tinyAsr.worker.ts` с single-thread WebAssembly tinyasr. Аудио режется на чанки по 640 сэмплов (40 мс) при частоте 16 кГц (`ASR_SAMPLE_RATE`, `ASR_CHUNK_SAMPLES` в `audioCapture.ts`); Silero VAD выделяет речь, модель `en-ru-uk.tzf` распознаёт текст. Язык выбирается вручную (`ru` или `en`; `uk` в `AsrLanguage` не входит), автоопределение языка и `tinypar` не подключены. Движок возвращает события `commit`, `replace`, `partial` и `reset` (`AsrEvent` в `src/MARS.ClientUi/src/shared/asr/types.ts`).
2. **Сопоставление фраз.** `KeywordStreamMatcher` в `src/MARS.ClientUi/src/shared/voiceClips/keywordMatcher.ts` получает `commit`-слова и хранит слова сессии, поэтому фраза, начавшаяся в одном коммите и закончившаяся в следующем, тоже находится. Нормализация: нижний регистр, `ё` → `е`, удаление пунктуации, одиночные пробелы. Нечёткое сравнение по словам зависит от чувствительности 0–100: при 0 или длине слова меньше 3 требуется точное совпадение, иначе допускается не более `min(floor(len / 3), floor(len * 0.4 * sensitivity / 100))` правок. `findAllMatches` используется для проверки полного массива слов в режиме «Проверка».
3. **Триггер.** UI отправляет `POST /api/Twitch/voice-clips/trigger` с `source: "auto"` для распознанной сохранённой фразы или `source: "manual"` для ручной кнопки (в UI фраза по умолчанию — «Ручной клип»).
4. **Создание клипа.** `VoiceClipsService.TriggerAsync` проверяет вход, для авто-триггера проверяет фразу по сохранённым настройкам и атомарно расходует кулдаун в PostgreSQL, создаёт запись истории со статусом `creating` и вызывает `TwitchClipsApi.CreateClipAsync`. `PruneHistoryAsync` выполняется до обращения к Twitch как best-effort: её ошибка пишется предупреждением в лог и не прерывает создание клипа. Любая ошибка или отмена запроса после вставки записи и до сохранения `twitchClipId` переводит запись в `failed` (сохранение идёт через `CancellationToken.None`), после чего отмена пробрасывается дальше. `TwitchClipsApi` делает прямой HTTP-запрос `POST https://api.twitch.tv/helix/clips` с `broadcaster_id` из `TwitchConstants.ChannelId` и `title`, потому что TwitchLib 3.10.2 не передаёт `title` в Create Clip; используются действующий токен владельца канала из `TokenService` и `Client-Id` из настроек TwitchLib. Название клипа — фраза, обрезанная до 140 символов (`VoiceClipConstants.MaxClipTitleLength`).
5. **История и ссылка.** После успешного Create Clip `twitchClipId` и `editUrl` сохраняются через `CancellationToken.None` (идентификатор не теряется, даже если HTTP-запрос отменён после ответа Twitch; отмена при этом пробрасывается), статус остаётся `creating`. `GET /history/{id}` для записи в статусе `creating` с непустым `twitchClipId` вызывает `GetClipUrlAsync` (Twitch Helix Get Clips через `ITwitchAPI.Helix.Clips.GetClipsAsync`): при получении ссылки запись становится `ready` с `clipUrl`, без ссылки остаётся `creating`, ошибка запроса пишется предупреждением в лог и не меняет запись. Запись `creating` старше `VoiceClipConstants.ClipCreationTimeoutSeconds` (120 секунд, согласовано с таймаутом опроса UI) считается зависшей: без `twitchClipId` она переходит в `failed` с ошибкой «Twitch не вернул идентификатор клипа.», с `twitchClipId` и без ссылки — в `failed` с ошибкой «Twitch не вернул клип за отведённое время.»; `GET /history` также переводит такие записи в `failed` без вызовов Twitch. Переходы UI (`creating` → `ready` с `clipUrl` или `failed` по таймауту) выполняются условным SQL-обновлением только для строки, всё ещё находящейся в `creating`: если фоновая служба уже перевела запись в `ready`/`failed`, UI перечитывает актуальную запись и не затирает результат воркера. Те же переходы `creating` → `ready`/`failed` независимо от UI выполняет фоновая служба уведомлений (см. [Уведомления о готовности клипа](#уведомления-о-готовности-клипа)).

## Страница ClientUi и локальные модули

Страница ClientUi доступна по маршруту `/voice-clips` и открывается из меню «Голосовые клипы» в Layout. На странице два взаимоисключающих режима:

- **«Прослушивание»** — непрерывная запись с выбранного микрофона, потоковое распознавание и автоматический вызов `POST /trigger` при совпадении сохранённой фразы;
- **«Проверка»** — запись с микрофона или загрузка аудио/видео файла, распознавание и подсветка совпадений без создания клипов; файл декодируется `decodeAudioFile` в моно `Float32Array` 16 кГц и подаётся в движок теми же чанками.

На странице также есть выбор микрофона (`listMicrophones`/`openMicrophone` в `audioCapture.ts`), редактирование настроек (включая секцию «Уведомления о клипах»), отображение серверного кулдауна и история с опросом `GET /history/{id}` для записи в статусе `creating`. Выбранное устройство микрофона хранится в `localStorage` браузера, а не на сервере; настройки, кулдаун и история живут на сервере. Для доступа к микрофону нужен защищённый контекст (HTTPS или `localhost`) и разрешение браузера; без разрешения `getUserMedia` возвращает ошибку с кодом `permission`, без подходящего устройства — `no-device`. Список подписей устройств доступен после выдачи разрешения, иначе браузер скрывает `label` и часть `deviceId`. Глобальная пауза голосовой активации на страницу и её распознавание не влияет — она останавливает только оверлей `/speech-recognition` ([Голосовая активация медиа-алертов](media-voice-activation.md)).

ASR-слой изолирован интерфейсом `AsrEngine` (`init`, `start(language)`, `push`, `finish`, `dispose`) в `src/MARS.ClientUi/src/shared/asr/types.ts`; UI и `audioCapture.ts` работают только с ним. Чтобы заменить модель или движок, нужно реализовать `AsrEngine` и подставить новый класс на странице, не меняя матчер и захват аудио. Подробнее — в `src/MARS.ClientUi/src/shared/asr/README.md`.

## Ассеты tinyasr и лицензия

Ассеты лежат в `src/MARS.ClientUi/public/tinyasr/` и вендорятся из репозитория `dkaraush/tinyasr` на коммите `39021c5372df3d311c9968583c60331e03ab097b` (таблица соответствия — `src/MARS.ClientUi/public/tinyasr/NOTICE.md`):

| Файл | Назначение |
|---|---|
| `tinyasr.wasm` | обычная сборка WASM |
| `tinyasr-relaxed.wasm` | relaxed-сборка; Worker выбирает её, если `WebAssembly.validate` проходит, иначе берёт `tinyasr.wasm` |
| `silero_vad.onnx.gz` | модель Silero VAD в gzip, ~1,9 МБ |
| `en-ru-uk.tzf.gz` | модель распознавания (в UI доступны `ru`/`en`) в gzip, ~33,4 МБ |
| `LICENSE`, `NOTICE.md` | текст лицензии и сведения об источнике и коммите |

tinyasr (библиотека и WASM) и модели распространяются под `GPL-3.0-or-later`; при распространении сборки с этими ассетами нужно выполнять обязательства GPL (в частности, предоставлять соответствующий исходный код и лицензию). Silero VAD распространяется под MIT. Модель и WASM загружаются с нашего origin по `assetsBaseUrl` (по умолчанию `${BASE_URL}tinyasr/`); распознавание полностью локальное, аудио на сервер не отправляется. Файлы `.gz` распаковываются через `DecompressionStream`; если браузер его не поддерживает, Worker возвращает ошибку `unsupported`.

## Настройки, кулдаун и история

Хранение — PostgreSQL, схема `twitch`. Миграция `20261228080344_AddVoiceClips` создаёт таблицы `VoiceClipHistoryEntries` (с индексом по `CreatedAtUtc`) и `VoiceClipSettings`. Миграция `20261228152430_AddVoiceClipNotifications` добавляет в `VoiceClipSettings` колонки `NotifyTwitchChat`, `NotifyTelegram`, `TwitchNotificationTemplate`, `TelegramNotificationTemplate`, а в `VoiceClipHistoryEntries` — `NotificationProcessedAtUtc` (`timestamp with time zone`, nullable) и индекс `IX_VoiceClipHistoryEntries_NotificationProcessedAtUtc_CreatedA~` по `(NotificationProcessedAtUtc, CreatedAtUtc)`.

`VoiceClipSettings` — одна активная строка с `Id = VoiceClipConstants.SettingsId` (`1`). Если строки нет, `VoiceClipsService.GetOrCreateSettingsAsync` создаёт её при первом чтении/записи/триггере. Поля и значения по умолчанию:

| Поле | По умолчанию | Ограничения |
|---|---|---|
| `Phrases` | `[]` | до 50 фраз, каждая до 200 символов; пустые отбрасываются, пробелы обрезаются, дубликаты без учёта регистра схлопываются |
| `Language` | `ru` | `ru` или `en` |
| `CooldownSeconds` | `60` | 0–3600 |
| `Sensitivity` | `50` | 0–100 |
| `LastAutoTriggeredAtUtc` | `null` | время последнего авто-триггера (UTC) |
| `NotifyTwitchChat` | `false` | уведомлять чат Twitch |
| `NotifyTelegram` | `false` | уведомлять администраторов Telegram |
| `TwitchNotificationTemplate` | `VoiceClipConstants.DefaultTwitchNotificationTemplate` | до 1000 символов; пустой допустим только при выключенном канале |
| `TelegramNotificationTemplate` | `VoiceClipConstants.DefaultTelegramNotificationTemplate` | до 1000 символов; пустой допустим только при выключенном канале |

`PUT /settings` требует скалярные поля `language`, `cooldownSeconds`, `sensitivity` и нормализует `phrases`; поля уведомлений (`notifyTwitchChat`, `notifyTelegram`, `twitchNotificationTemplate`, `telegramNotificationTemplate`) опциональны — отсутствующее в запросе поле сохраняет текущее значение. При нарушении ограничений или правил шаблонов возвращается `400` с текстом ошибки. `VoiceClipSettingsDto` дополнительно содержит вычисляемое `cooldownRemainingSeconds`, `lastAutoTriggeredAtUtc` в формате ISO 8601 UTC и сохранённые поля уведомлений.

Правила триггера и кулдауна:

- Авто-триггер (`source: "auto"`) принимает только фразу из сохранённых настроек (`Phrases`, сравнение без учёта регистра после `Trim`); иначе `400`. Авто-триггер расходует общий серверный кулдаун: `LastAutoTriggeredAtUtc` обновляется одним условным SQL-запросом, поэтому две вкладки или устройства не могут одновременно пройти кулдаун. Если кулдаун ещё не истёк, возвращается `409`. Попытка авто-триггера расходует кулдаун даже при последующей ошибке Twitch.
- Ручной триггер (`source: "manual"`) обходит кулдаун и не расходует его; `cooldownRemainingSeconds` в ответе отражает оставшийся кулдаун от последнего авто-триггера. Фраза обязательна и не может быть пустой.
- `POST /cooldown/reset` очищает `LastAutoTriggeredAtUtc`.
- При ошибке Twitch (нет токена владельца, не настроен `Client-Id`, HTTP-ошибка, пустой ответ с идентификатором) запись истории сохраняется со статусом `failed` и санитизированным текстом `error`: токены `Bearer`, `access_token` и `client_secret` заменяются на `[redacted]`, переводы строк схлопываются, длина ограничивается 500 символами. `POST /trigger` при этом возвращает `200` с записью `failed` (ошибка Twitch не является ошибкой валидации запроса). Отмена запроса после вставки записи переводит её в `failed` с текстом «Создание клипа отменено.» и пробрасывается дальше; кулдаун авто-триггера при этом уже израсходован.
- `VoiceClipHistoryEntry` хранит `Id`, `CreatedAtUtc`, `Phrase`, `Source`, `Status`, `TwitchClipId`, `EditUrl`, `ClipUrl`, `Error` и служебное `NotificationProcessedAtUtc` (в DTO истории не входит). После вставки `PruneHistoryAsync` удаляет обработанные (`NotificationProcessedAtUtc IS NOT NULL`) записи старше последних 100 (`MaxStoredHistoryEntries`); необработанные pending сохраняются до обработки; API истории отдаёт не более 50 записей (`DefaultHistoryLimit`/`MaxHistoryLimit`, `limit` зажимается в 1–50). Записи возвращаются новыми сверху (`CreatedAtUtc`, затем `Id` по убыванию).
- Успешное создание и ошибка пишутся в бизнес-журнал через `IBusinessActivityLogger` с `Category = "voice-clips"`, действиями `clip-created` и `clip-create-failed` (см. [Бизнес-логирование в MARS](../architecture/business-activity-logging.md)).

Нативный клип создаёт сам Twitch: он захватывает примерно последние 30 секунд эфира, требует активной трансляции и действующего токена владельца канала. Scope `clips:edit` (а также `channel:manage:clips`, `editor:manage:clips`) уже входит в набор прав владельца в `TwitchAuthorizationLink.Scopes`. Фактическая длительность, задержка появления клипа и доступность ссылки зависят от Twitch.

## Уведомления о готовности клипа

Уведомления отправляет фоновая служба в `MARS.Twitch`, без участия ClientUi или OBS: страница может быть закрыта, запись истории не обязана быть в UI. Работает для всех успешно созданных клипов — и `auto`, и `manual`.

### Обработка и доставка

`VoiceClipNotificationWorker` (`BackgroundService`) зарегистрирован в `src/MARS.Twitch/MARS.Twitch.Host/Program.cs` и вызывает `VoiceClipNotificationProcessor.ProcessPendingAsync` каждые `VoiceClipConstants.NotificationPollIntervalSeconds` (5 секунд), сразу при старте и далее с интервалом. Процессор выбирает из `VoiceClipHistoryEntries` записи с `NotificationProcessedAtUtc IS NULL`, исключая молодые `creating` без `twitchClipId` (они всё равно не обрабатываются до появления id или истечения таймаута), сортирует по `CreatedAtUtc`, затем `Id`, берёт не более `VoiceClipConstants.NotificationBatchSize` (50) за проход и один раз читает `VoiceClipSettings` (при отсутствии строки — значения по умолчанию).

Для каждой записи:

- `failed` (и неизвестный статус) — уведомление не отправляется, условно выставляется `NotificationProcessedAtUtc` (`WHERE NotificationProcessedAtUtc IS NULL`).
- `ready` с непустым `clipUrl` — отправка во включённые каналы, затем условная отметка `NotificationProcessedAtUtc`. `ready` без `clipUrl` — только отметка processed.
- `creating` без `twitchClipId` — остаётся в очереди до возраста `VoiceClipConstants.ClipCreationTimeoutSeconds` (120 секунд), затем условным обновлением (`WHERE Status = 'creating' AND NotificationProcessedAtUtc IS NULL AND twitchClipId пуст`) переводится в `failed` с ошибкой «Twitch не вернул идентификатор клипа.» и помечается processed без отправки.
- `creating` с `twitchClipId` — процессор сам обращается к Twitch Get Clips через `ITwitchClipsApi.GetClipUrlAsync`: при получении ссылки запись условным обновлением переводится `creating` → `ready` с `clipUrl` (ошибка очищается), только после подтверждённого перехода отправляется уведомление и условно ставится отметка processed; если переход не затронул строку (UI или другой проход уже сменил статус), запись не перезаписывается и обрабатывается на следующем проходе. Без ссылки запись остаётся `creating` до таймаута; по истечении 120 секунд условным обновлением переводится в `failed` с ошибкой «Twitch не вернул клип за отведённое время.» и помечается processed. Ошибка Get Clips пишется предупреждением `Не удалось получить ссылку на клип Twitch {ClipId}` и не меняет запись.

Если оба канала выключены, уведомление не отправляется, но запись помечается processed. Уже помеченные записи повторно не обрабатываются: включение уведомлений позже не присылает уведомления по старым клипам. Доставка — at-least-once: при штатной работе на каждый включённый канал делается одна попытка; ошибка одного канала логируется и не блокирует второй канал, повторов нет — запись всё равно получает `NotificationProcessedAtUtc`. При падении/остановке процесса между успешной отправкой и сохранением `NotificationProcessedAtUtc` или при нескольких экземплярах сервиса возможен повтор уведомления. Отмена запроса не глотается: исключение `OperationCanceledException` пробрасывается, запись остаётся необработанной.

Доставка:

- **Twitch** — `VoiceClipNotificationSender.SendToTwitchChatAsync` отправляет обычный текст в чат канала через `ITwitchClient.SendMessageToChannelAsync` для `TwitchConstants.Channel`. Если чат не подключён (`ITwitchClient.IsConnected == false`), возвращается ошибка «Twitch чат не подключён.» без отправки; успех — «Сообщение отправлено в чат канала.».
- **Telegram** — `VoiceClipNotificationSender.SendToTelegramAsync` вызывает gRPC `SendToAdminsAsync` (`IMarsGrpcClient.Telegram.Admin`) с `AdminMessageRequest { Service = "MARS.TwitchCore", Message = ... }`; `MARS.Telegram` рассылает HTML-сообщение в ЛС всем `Telegram:AdminIds`. Успех засчитывается при `AdminMessageReply.Recipients > 0` (сообщение «Отправлено администраторам: N»); при нуле получателей — «Сообщение не доставлено администраторам.», при `RpcException`/другой ошибке — «Не удалось отправить сообщение администраторам.» без деталей исключения. Для `RpcException` в лог пишется только статус-код без `detail` и самого объекта исключения.

Логирование: `ILogger<VoiceClipNotificationProcessor>` пишет информацией успешную отправку и предупреждением — неуспешную или исключение; `VoiceClipNotificationSender` пишет предупреждения и ошибки об отказах Twitch/Telegram, `VoiceClipNotificationWorker` — ошибку цикла `Ошибка обработки уведомлений о голосовых клипах`. Бизнес-активности: `Category = "voice-clips"`, действия `notification-sent` (`Succeeded`) и `notification-failed` (`Failed`, уровень `Error`), `SubjectType = "voice-clip"`, `SubjectId` — ID записи истории, в `Metadata` ключ `channel` (`twitch` или `telegram`).

### Шаблоны

Для каналов используются отдельные шаблоны `TwitchNotificationTemplate` (обычный текст, значения переменных не HTML-кодируются) и `TelegramNotificationTemplate` (HTML; подставленные значения переменных кодируются через `WebUtility.HtmlEncode`, теги самого шаблона сохраняются). Оба валидируются `VoiceClipNotificationTemplates.Validate` одинаково:

- длина — не более `VoiceClipConstants.MaxNotificationTemplateLength` (1000 символов), проверяется даже у выключенного канала;
- неизвестные `{...}` запрещены (имена чувствительны к регистру, `{}` тоже отклоняется), проверяются даже у выключенного канала; допустимы только `{phrase}`, `{clipUrl}`, `{editUrl}`, `{clipId}`, `{source}`, `{createdAt}`;
- пустой или пробельный шаблон допустим только у выключенного канала; для включённого требуется непустой текст.

Переменные (`VoiceClipNotificationTemplates.Render`, данные — `VoiceClipNotificationData`):

| Переменная | Значение |
|---|---|
| `{phrase}` | фраза клипа |
| `{clipUrl}` | публичная ссылка на клип; пустая строка, если ссылки нет |
| `{editUrl}` | ссылка редактирования; пустая строка, если её нет |
| `{clipId}` | `twitchClipId`; пустая строка, если его нет |
| `{source}` | `голос` для `auto`, `вручную` для `manual` |
| `{createdAt}` | `CreatedAtUtc` в формате `dd.MM.yyyy HH:mm UTC`, например `28.12.2026 18:30 UTC` |

Шаблоны по умолчанию (`VoiceClipConstants`):

```text
🔔 Создан клип по фразе «{phrase}»: {clipUrl}
```

```text
<b>Клип Twitch готов</b>

Фраза: «{phrase}»
<a href="{clipUrl}">Открыть клип</a>
```

### Секция «Уведомления о клипах» в ClientUi

На `/voice-clips` в карточке «Настройки фраз» (`src/MARS.ClientUi/src/pages/VoiceClipsPage/components/VoiceClipsSettingsCard.tsx`) находится секция «Уведомления о клипах»:

- чекбоксы «Отправлять в чат Twitch» и «Отправлять в Telegram (ЛС администраторам)»;
- два `textarea` — «Шаблон для чата Twitch» и «Шаблон для Telegram» с подсказками о доступных переменных, лимите 1000 символов и HTML-разметке Telegram (`<b>…</b>`, `<a href="{clipUrl}">…</a>`);
- клиентская валидация в `voiceClipsUi.ts` (`validateNotificationTemplate`, `validateSettingsForm`): длина, непустой шаблон включённого канала, неизвестные `{...}` (с учётом регистра, даже у выключенного канала); ошибки показываются в блоке «Проверьте настройки» и блокируют сохранение и тест;
- кнопка «Отправить тестовое уведомление» и пояснение «Тест берёт текущие значения формы и ничего не сохраняет.».

Кнопка теста:

1. Проверяет текущую форму: ошибки шаблонов и что выбран хотя бы один канал («Выберите хотя бы один канал для тестового уведомления.»); при ошибках запрос не отправляется.
2. Вызывает `POST /api/Twitch/voice-clips/notifications/test` с текущими `notifyTwitchChat`, `notifyTelegram`, `twitchNotificationTemplate`, `telegramNotificationTemplate` из формы; `PUT /settings` при этом не вызывается, сохранённые настройки не меняются.
3. Показывает по одному `Alert` на результат из `results`: заголовок `Twitch: успешно`/`Twitch: ошибка` (или `Telegram: ...`) и сообщение `message`. Ошибка HTTP/сети показывается отдельным `Alert` «Не удалось отправить тестовое уведомление». Во время запроса кнопка в состоянии загрузки и заблокирована; изменение любого поля формы скрывает предыдущие результаты и ошибки.

## REST API

Базовый путь — `/api/Twitch/voice-clips` (`[Route("api/Twitch/voice-clips")]` в `VoiceClipsController`). Gateway проксирует маршрут `/api/Twitch/{**remainder}` на `twitch-core` (`src/MARS.Gateway/appsettings.json`). DTO лежат в `src/MARS.Twitch/MARS.Twitch.Application/Models` и сериализуются с camelCase-именами полей. Оверлей `/speech-recognition` дополнительно обращается к `GET /api/Alerts/voice-activation/settings` и `POST /api/Alerts/speech/commits`; их контракт описан в [Голосовая активация медиа-алертов](media-voice-activation.md).

| Метод и путь | Тело/параметры | Ответ | Статусы |
|---|---|---|---|
| `GET /settings` | — | `VoiceClipSettingsDto` (`phrases`, `language`, `cooldownSeconds`, `sensitivity`, `lastAutoTriggeredAtUtc`, `cooldownRemainingSeconds`, `notifyTwitchChat`, `notifyTelegram`, `twitchNotificationTemplate`, `telegramNotificationTemplate`) | `200`, `500` |
| `PUT /settings` | `UpdateVoiceClipSettingsRequest` (`phrases`, `language`, `cooldownSeconds`, `sensitivity`; опционально `notifyTwitchChat`, `notifyTelegram`, `twitchNotificationTemplate`, `telegramNotificationTemplate`) | `VoiceClipSettingsDto` | `200`, `400`, `500` |
| `POST /notifications/test` | `TestVoiceClipNotificationRequest` (`notifyTwitchChat`, `notifyTelegram`, `twitchNotificationTemplate`, `telegramNotificationTemplate`) | `VoiceClipNotificationTestResponse` (`results`: `[{ channel, success, message }]`) | `200`, `400`, `500` |
| `POST /trigger` | `TriggerVoiceClipRequest` (`phrase`, `source`: `auto` или `manual`) | `VoiceClipTriggerResponse` (`entry`, `cooldownRemainingSeconds`) | `200`, `400`, `409`, `500` |
| `POST /cooldown/reset` | — | `VoiceClipSettingsDto` | `200`, `500` |
| `GET /history?limit=` | `limit` (необязательный; по умолчанию 50, зажимается в 1–50) | массив `VoiceClipHistoryEntryDto`; зависшие `creating` старше 120 с переводятся в `failed` | `200`, `500` |
| `GET /history/{id:guid}` | — | `VoiceClipHistoryEntryDto`; для `creating` с `twitchClipId` пробует получить `clipUrl` через Twitch Get Clips, зависшие `creating` старше 120 с переводятся в `failed` | `200`, `404`, `500` |

`VoiceClipHistoryEntryDto` содержит `id`, `createdAtUtc`, `phrase`, `source`, `status`, `twitchClipId`, `editUrl`, `clipUrl`, `error`. Статусы: `creating`, `ready`, `failed`; источники: `auto`, `manual`.

`POST /notifications/test` не сохраняет настройки: валидирует переданные каналы/шаблоны (оба выключенных канала — `400` «Включите хотя бы один канал уведомлений.»; ошибка шаблона — `400` с её текстом), подставляет пример данных (`phrase` = «Пример фразы», `clipUrl` = `https://clips.twitch.tv/ExampleClip`, `editUrl` = `https://clips.twitch.tv/edit?clip=ExampleClip`, `clipId` = `ExampleClip`, `source` = `auto`, `createdAt` = текущее время UTC) и отправляет только во включённые каналы (Twitch, затем Telegram). Неудача или исключение доставки в одном канале не превращается в `500` и не останавливает второй канал: это `200` с `success: false` и безопасным `message` в элементе `results` этого канала. Непредвиденное исключение сервиса — `500` с общим текстом внутренней ошибки.

Формат ошибок — JSON-объект `{ "error": "текст" }`. Конфликт кулдауна (`409`) дополнительно содержит `cooldownRemainingSeconds` и `message`, а `error` равен `cooldown`. Отсутствующая запись истории (`GET /history/{id}`) возвращает `404` с `{ "error": "Запись истории не найдена." }`. Внутренние ошибки контроллера логируются и возвращают `500` с `{ "error": "Внутренняя ошибка сервиса голосовых клипов." }`; отмена запроса пробрасывается без преобразования в `500`.

## OBS-оверлей и Storybook

### Маршрут и обычный режим

Маршрут `/speech-recognition` объявлен в `obsComponentRoutes` (`src/MARS.ClientUi/src/routes/config/obsComponentRoutes.tsx`) с названием «Распознавание речи (OBS)» и типом `obs`. Компонент `VoiceClipsOverlay` загружается лениво через `lazy`/`Suspense` с заглушкой `OBSLazyLoader` и обёрнут в `OBSComponentWrapperNoHub` (`src/MARS.ClientUi/src/overlays/wrapper.tsx`): обёртка делает фон `body` прозрачным и не открывает соединение с оверлейным хабом. Прежний путь `/voice-clips-overlay` объявлен в `specialRoutes` (`src/MARS.ClientUi/src/routes/config/specialRoutes.tsx`) с названием «Голосовые клипы (OBS)» и типом `special`: `LegacyVoiceClipsOverlayRedirect` (`src/MARS.ClientUi/src/routes/config/legacy-voice-clips-overlay-redirect.tsx`) на клиенте перенаправляет на `/speech-recognition`, сохраняя query string (включая `?debug=1`) и hash с `replace`. Оба маршрута и перенос `?debug=1` проверяются тестом `routes.test.tsx`, а в списке покрытия `OverlayTestPanel` (`src/MARS.ClientUi/src/pages/OverlayTestPanel/OverlayTestPanel.tsx`) оверлей отображается как «без хаба», потому что не привязан ни к одному событию оверлейного хаба.

`VoiceClipsOverlay` определяет режим по `?debug=1` (`isVoiceClipsOverlayDebug` в `voiceClipsOverlayUi.ts`: только значение `1`, а не `0` или `true`). В обычном режиме компонент возвращает `null` и не рендерит видимый UI, но `useVoiceClipsOverlay` продолжает работать: слушает микрофон, распознаёт речь и срабатывает на фразы. Закрывать или показывать панель в OBS не требуется — оверлей можно держать отдельным браузерным источником с прозрачным фоном.

Поведение `useVoiceClipsOverlay`:

- **Автозапуск и настройки.** Хук сразу запрашивает `GET /api/Twitch/voice-clips/settings` и опрашивает его каждые 30 секунд (`VOICE_CLIPS_SETTINGS_POLL_MS`). Ошибка загрузки или опроса не останавливает уже запущенную сессию; в debug рядом со статусом показывается текст ошибки настроек. Запуск ASR дополнительно ждёт первого успешного ответа о паузе голосовой активации (см. ниже).
- **Пустой список фраз.** Распознавание запускается независимо от списка сохранённых фраз. Если после `trim` список пуст, матчер голосовых клипов не создаётся и триггеры `POST /api/Twitch/voice-clips/trigger` не срабатывают, но движок и микрофон работают, а коммиты продолжают уходить в голосовую активацию; статус — «Слушаю речь: фразы голосовых клипов не заданы.» (`kind: "listening"`). Появление фраз в следующем опросе создаёт `KeywordStreamMatcher` без перезапуска ASR; очистка списка убирает матчер и также не останавливает сессию.
- **Пауза голосовой активации.** Хук опрашивает `GET /api/Alerts/voice-activation/settings` каждые 2 секунды (`VOICE_ACTIVATION_POLL_MS`). Начальное состояние паузы считается неизвестным: до первого успешного ответа движок и микрофон не запускаются, статус — «Проверка статуса паузы…» (`kind: "checking-pause"`). Если первый запрос не удался, распознавание не стартует, а опрос продолжается до успешного ответа. После того как состояние стало известно, ошибка очередного опроса игнорируется и не останавливает распознавание. Перекрывающиеся ответы опроса отбрасываются по номеру запроса: применяется только ответ последнего запроса, поэтому устаревший `isPaused: false` не возобновляет сессию после более нового `isPaused: true`. При `isPaused: true` хук останавливает текущую сессию, освобождает микрофон и движок, очищает матчер, таймер повтора и транскрипт, переводит статус в «Распознавание речи приостановлено.» и не запускает новую сессию, даже если настройки фраз изменились; после снятия паузы сессия запускается заново независимо от списка фраз. В debug-панели при этом показывается бейдж «Пауза».
- **Коммиты в голосовую активацию.** На каждом событии `commit` при известной снятой паузе хук отправляет `POST /api/Alerts/speech/commits` с `{ sessionId, text }` (`VoiceActivationApi.postSpeechCommit`), где `sessionId` — UUID, созданный при старте сессии ASR (новый после перезапуска), а `text` — слова коммита через пробел после `trim`. Запрос не ожидается, а его ошибка игнорируется; отправка не влияет на `KeywordStreamMatcher` и триггер клипа. Подробнее — в [Голосовая активация медиа-алертов](media-voice-activation.md).
- **Применение настроек без перезапуска ASR.** Изменение списка фраз или чувствительности при активной сессии создаёт, пересоздаёт или убирает `KeywordStreamMatcher` с новыми параметрами, не перезапуская движок и микрофон. Смена языка (`ru` ↔ `en`) перезапускает сессию распознавания с новым языком (в том числе при пустом списке фраз).
- **Ошибки и повтор.** Ошибка запуска движка, открытия микрофона или отсутствие `navigator.mediaDevices` переводят сессию в статус повтора с задержками 2, 5, 10 и 30 секунд (`VOICE_CLIPS_RETRY_DELAYS_MS`, далее 30 секунд); после успешного запуска счётчик попыток сбрасывается. Текст повтора — «Повтор через N с: причина».
- **Размонтирование.** При размонтировании хук останавливает микрофон, завершает и освобождает движок, сбрасывает таймер повтора, отменяет текущий `POST /trigger` через `AbortController` и игнорирует поздние ответы и события старой сессии.

Микрофон по умолчанию — системный (`openMicrophone(undefined, ...)`). Выбор устройства доступен только в debug-панели: выбранный `deviceId` хранится в `localStorage` под ключом `voiceClipsOverlay.microphoneId` (`OVERLAY_MICROPHONE_STORAGE_KEY`), список устройств запрашивается через `listMicrophones` только в debug, а смена устройства перезапускает сессию. В обычном режиме сохранённый `deviceId` игнорируется, и всегда используется системный микрофон.

### Триггер и debug-панель

На каждом событии `commit` от `TinyAsrEngine` хук передаёт слова в `KeywordStreamMatcher.addCommit`; при совпадении сохранённой фразы отправляется `POST /api/Twitch/voice-clips/trigger` с телом `{ phrase, source: "auto" }`. Параллельно, если голосовая активация не на паузе, коммит отправляется в `POST /api/Alerts/speech/commits`. Локально подавляются параллельные запросы (пока предыдущий триггер в полёте, новый не отправляется) и запросы во время известного кулдауна. Дедлайн кулдауна обновляется из `cooldownRemainingSeconds` ответа `POST /trigger`, из тела `409` (`VoiceClipsApiError.cooldownRemainingSeconds`) и из периодического `GET /settings`; сервер остаётся авторитетным источником кулдауна и правил авто-триггера. Последний результат триггера (`creating`, `ready`, `failed`, `cooldown`, `error`) и остаток кулдауна хранятся в состоянии хука и видны только в debug-панели; ошибки триггера не останавливают распознавание.

При `?debug=1` рендерится `VoiceClipsDebugPanel` (`aside` с `aria-label="Отладка голосовых клипов"`, бейдж «OBS · debug»). Панель показывает:

- статус распознавания с текстом ошибки настроек, если она есть, и бейджем «Пауза» при включённой паузе голосовой активации;
- выбор микрофона (`select` с пунктом «Системный по умолчанию», устройствами из `listMicrophones` и сохранённым устройством «Сохранённый микрофон», если его нет в списке);
- живой транскрипт (committed и partial слова; при отсутствии текста — «Пока ничего не распознано.»);
- сохранённые настройки только для чтения: язык («Русский»/«English»), чувствительность и список фраз (или «Фразы не заданы.», «Настройки ещё не загружены.»);
- последний триггер: фраза, статус («Создаётся», «Готов», «Ошибка», «Кулдаун», «Ошибка запроса»), сообщение ошибки или кулдауна, ссылки «Открыть клип» (`clipUrl`) и «Редактировать клип» (`editUrl`);
- остаток кулдауна через `useCooldownRemaining` (`formatDuration`) или «не активен».

В обычном режиме debug-панель не рендерится.

### Storybook-демо распознавания

История `OBS Components/VoiceClips` (`src/MARS.ClientUi/src/overlays/VoiceClips/VoiceClips.stories.tsx`, теги `autodocs` и `overlay`, история `Default`) показывает компонент `VoiceClipsDemo` с хуком `useVoiceClipsDemo`. Демо использует только `TinyAsrEngine` и `openMicrophone`: кнопка «Начать запись» / «Остановить запись», статус, ошибки, прогресс загрузки модели, живой транскрипт и переключатель языка `ru`/`en`. Переключение языка во время записи (в том числе во время загрузки модели) перезапускает сессию с новым языком; без `navigator.mediaDevices` кнопка запуска заблокирована и показано предупреждение. Запросов к backend, `KeywordStreamMatcher` и создания клипов в демо нет — только локальное распознавание речи. При остановке и размонтировании микрофон и движок освобождаются.

Тег `overlay` обязателен: `overlayStoriesCoverage.test.ts` требует у каждого каталога в `src/MARS.ClientUi/src/overlays` собственную историю `<Каталог>.stories.tsx` с тегом `overlay`, иначе история не попадает в браузерный прогон `npx vitest run --project storybook`.

## Проверка и диагностика

Сборка сервиса:

```powershell
dotnet build src/MARS.Twitch/MARS.Twitch.Host/MARS.Twitch.Host.csproj -c Release
```

Тесты backend (фильтры Microsoft.Testing.Platform передаются после `--`):

```powershell
dotnet test tests/MARS.Twitch.Tests/MARS.Twitch.Tests.csproj -c Release -- --filter-class "*VoiceClip*" --filter-class "*TwitchClipsApi*"
```

`VoiceClipsControllerTests` проверяют контракт статусов/полей на моках `IVoiceClipsService`, включая `POST /notifications/test`; `VoiceClipsServiceTests` и `VoiceClipsNotificationSettingsTests` используют `TwitchTestDbContextFactory` поверх `PostgresTestDbContextFactory<TwitchDbContext>` — реальный PostgreSQL через Testcontainers и настоящие миграции; `TwitchClipsApiTests` подменяют HTTP/Twitch API заглушками. `VoiceClipNotificationProcessorTests` проверяют обработку `creating`/`ready`/`failed`, повторный проход и ошибки каналов на реальной БД с `FakeClipsApi` и `FakeVoiceClipNotificationSender`; `VoiceClipNotificationSenderTests` — на моках `ITwitchClient` и `IMarsGrpcClient`; `VoiceClipNotificationTemplatesTests` — валидацию и рендер шаблонов. Живые вызовы Twitch Create Clip/Get Clips, отправка в чат Twitch и рассылка Telegram администраторам в автоматических тестах не выполняются: для них нужны действующий токен владельца и активный эфир, подключённый чат и настроенные Telegram-бот и администраторы.

Проверка frontend:

```bash
cd src/MARS.ClientUi && npx tsc -b --noEmit && yarn test --run src/shared/asr src/shared/voiceClips src/shared/api/manual/voiceClips.test.ts src/shared/api/manual/voiceActivation.test.ts src/pages/VoiceClipsPage && yarn build
```

Проверка OBS-оверлея и Storybook-демо:

```bash
cd src/MARS.ClientUi && npx vitest run src/overlays/VoiceClips src/routes/config/routes.test.tsx src/overlays/overlayStoriesCoverage.test.ts && npx vitest run --project storybook src/overlays/VoiceClips/VoiceClips.stories.tsx
```

Где смотреть причины проблем:

- **UI и браузер.** Страница `/voice-clips` и отладочная панель оверлея `/speech-recognition?debug=1` (старый адрес `/voice-clips-overlay` перенаправляет туда с сохранением query string); в DevTools → Network — запросы к `/api/Twitch/voice-clips/...` (включая `POST /notifications/test`), а при активном распознавании также `GET /api/Alerts/voice-activation/settings` и `POST /api/Alerts/speech/commits`; в Console/Worker — ошибки `AsrError` с `code` (`unsupported`, `worker`, `asset`, `model`, `session`, `permission`, `no-device`, `device-busy`, `decode`, `disposed`, `unknown`) и прогресс загрузки (`wasm`, `vad`, `model`). В `localStorage` хранится только выбранный микрофон (на странице и в debug-панели оверлея под ключом `voiceClipsOverlay.microphoneId`).
- **API.** `GET /api/Twitch/voice-clips/settings` показывает сохранённые фразы, язык, кулдаун, `cooldownRemainingSeconds` и поля уведомлений (`notifyTwitchChat`, `notifyTelegram`, шаблоны); `GET /history?limit=10` и `GET /history/{id}` — статус, `error`, `twitchClipId`, `editUrl`, `clipUrl`. Запись `failed` содержит санитизированную причину сбоя Create Clip. Для диагностики доставки без реального клипа используйте `POST /api/Twitch/voice-clips/notifications/test` с текущими настройками — он не сохраняет форму и возвращает результат по каждому включённому каналу.
- **Логи и БД сервиса.** Ошибки получения ссылки на клип пишутся предупреждением `Не удалось получить ссылку на клип Twitch {ClipId}`; ошибки контроллера — `ILogger<VoiceClipsController>`; успех/ошибка создания клипа — бизнес-активности `voice-clips`/`clip-created` и `voice-clips`/`clip-create-failed`; доставка уведомлений — `voice-clips`/`notification-sent` и `voice-clips`/`notification-failed` с `channel` в `Metadata`, плюс предупреждения `VoiceClipNotificationSender`/`VoiceClipNotificationProcessor` и ошибка цикла `VoiceClipNotificationWorker`. В `twitch."VoiceClipHistoryEntries"` поле `NotificationProcessedAtUtc IS NULL` показывает записи, ещё ожидающие обработки уведомлений; если у записи `status = 'creating'` и есть `TwitchClipId`, процессор опрашивает Twitch Get Clips сам.

## Ограничения

- tinyasr — single-thread WASM; многопоточный режим и заголовки COOP/COEP не используются, поэтому модель и распознавание работают в одном Worker-потоке.
- Модель (~33 МБ) и WASM загружаются с нашего origin при каждом холодном старте; офлайн-кеша модели нет. Требуется поддержка `DecompressionStream` для gzip-ассетов.
- Микрофон доступен только в защищённом контексте (HTTPS или `localhost`) и после разрешения браузера; без разрешения или устройства запись невозможна.
- Нативный клип Twitch не гарантирует ровно 30 секунд, требует активного эфира и действующего токена владельца со scope клипов; готовность ссылки зависит от Twitch, поэтому UI опрашивает `GET /history/{id}` и её же опрашивает фоновая служба уведомлений.
- Уведомление отправляется только для клипа, ставшего `ready` с непустым `clipUrl`; при `failed`, таймауте или отсутствии ссылки уведомления нет, а запись помечается обработанной. При штатной работе доставка выполняется один раз (at-least-once: возможен повтор при падении/остановке между отправкой и сохранением `NotificationProcessedAtUtc` или при нескольких экземплярах сервиса); ошибки доставки не повторяются, выключение обоих каналов отключает отправку, а включение позже не уведомляет о старых клипах.
- Twitch-уведомление требует подключённого чата `MARS.Twitch`, Telegram-уведомление — запущенного `MARS.Telegram` с непустым `Telegram:AdminIds` и доставкой хотя бы одному администратору; живые доставки в автотестах не проверяются.
- Авто-триггер срабатывает только на фразу из сохранённых настроек и расходует общий серверный кулдаун (в том числе при ошибке Twitch); ручной триггер обходит кулдаун и не расходует его.
- Доступны только языки `ru` и `en`; автоопределение языка и `tinypar` не подключены.
- OBS-оверлей `/speech-recognition` (прежний адрес `/voice-clips-overlay` перенаправляется на него) подчиняется тем же ограничениям микрофона (защищённый контекст и разрешение браузера) и автоматически запускает распознавание при открытии после первого успешного ответа о паузе (при пустом списке фраз — без матчера голосовых клипов); видимую debug-панель включает только параметр `?debug=1`. Глобальная пауза голосовой активации останавливает распознавание в оверлее до снятия паузы; страница `/voice-clips` от паузы не зависит.
