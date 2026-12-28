# Голосовые клипы Twitch

Автоматическое и ручное создание нативных клипов Twitch по фразам, распознанным локально в браузере: ClientUi слушает микрофон или проверяет файл через tinyasr, сопоставляет текст с сохранёнными фразами и вызывает API `MARS.Twitch`, который ведёт настройки, серверный кулдаун и историю в PostgreSQL и обращается к Twitch Helix. Источник истины — `src/MARS.ClientUi/src/shared/asr`, `src/MARS.ClientUi/src/shared/voiceClips/keywordMatcher.ts`, `src/MARS.ClientUi/public/tinyasr`, `src/MARS.Twitch/MARS.Twitch.Api/Controllers/VoiceClipsController.cs`, `src/MARS.Twitch/MARS.Twitch.Infrastructure/Services/VoiceClips`, `src/MARS.Twitch/MARS.Twitch.Domain/Entities/VoiceClipSettings.cs`, `src/MARS.Twitch/MARS.Twitch.Domain/Entities/VoiceClipHistoryEntry.cs`, `src/MARS.Twitch/MARS.Twitch.Infrastructure/Data/Migrations/20261228080344_AddVoiceClips.cs`, `src/MARS.Shared/MARS.Shared.Constants/Twitch/VoiceClipConstants.cs`, `src/MARS.Twitch/MARS.Twitch.Host/Program.cs`, `src/MARS.Gateway/appsettings.json`, тесты `tests/MARS.Twitch.Tests/Controllers/VoiceClipsControllerTests.cs`, `tests/MARS.Twitch.Tests/Services/VoiceClipsServiceTests.cs`, `tests/MARS.Twitch.Tests/Services/TwitchClipsApiTests.cs` и тесты `src/MARS.ClientUi/src/shared/asr/*.test.ts`, `src/MARS.ClientUi/src/shared/voiceClips/keywordMatcher.test.ts`.

## Устройство и поток данных

1. **Распознавание в браузере.** `TinyAsrEngine` (`src/MARS.ClientUi/src/shared/asr/TinyAsrEngine.ts`) запускает Worker `tinyAsr.worker.ts` с single-thread WebAssembly tinyasr. Аудио режется на чанки по 640 сэмплов (40 мс) при частоте 16 кГц (`ASR_SAMPLE_RATE`, `ASR_CHUNK_SAMPLES` в `audioCapture.ts`); Silero VAD выделяет речь, модель `en-ru-uk.tzf` распознаёт текст. Язык выбирается вручную (`ru` или `en`; `uk` в `AsrLanguage` не входит), автоопределение языка и `tinypar` не подключены. Движок возвращает события `commit`, `replace`, `partial` и `reset` (`AsrEvent` в `src/MARS.ClientUi/src/shared/asr/types.ts`).
2. **Сопоставление фраз.** `KeywordStreamMatcher` в `src/MARS.ClientUi/src/shared/voiceClips/keywordMatcher.ts` получает `commit`-слова и хранит слова сессии, поэтому фраза, начавшаяся в одном коммите и закончившаяся в следующем, тоже находится. Нормализация: нижний регистр, `ё` → `е`, удаление пунктуации, одиночные пробелы. Нечёткое сравнение по словам зависит от чувствительности 0–100: при 0 или длине слова меньше 3 требуется точное совпадение, иначе допускается не более `min(floor(len / 3), floor(len * 0.4 * sensitivity / 100))` правок. `findAllMatches` используется для проверки полного массива слов в режиме «Проверка».
3. **Триггер.** UI отправляет `POST /api/Twitch/voice-clips/trigger` с `source: "auto"` для распознанной сохранённой фразы или `source: "manual"` для ручной кнопки (в UI фраза по умолчанию — «Ручной клип»).
4. **Создание клипа.** `VoiceClipsService.TriggerAsync` проверяет вход, для авто-триггера проверяет фразу по сохранённым настройкам и атомарно расходует кулдаун в PostgreSQL, создаёт запись истории со статусом `creating` и вызывает `TwitchClipsApi.CreateClipAsync`. `PruneHistoryAsync` выполняется до обращения к Twitch как best-effort: её ошибка пишется предупреждением в лог и не прерывает создание клипа. Любая ошибка или отмена запроса после вставки записи и до сохранения `twitchClipId` переводит запись в `failed` (сохранение идёт через `CancellationToken.None`), после чего отмена пробрасывается дальше. `TwitchClipsApi` делает прямой HTTP-запрос `POST https://api.twitch.tv/helix/clips` с `broadcaster_id` из `TwitchConstants.ChannelId` и `title`, потому что TwitchLib 3.10.2 не передаёт `title` в Create Clip; используются действующий токен владельца канала из `TokenService` и `Client-Id` из настроек TwitchLib. Название клипа — фраза, обрезанная до 140 символов (`VoiceClipConstants.MaxClipTitleLength`).
5. **История и ссылка.** После успешного Create Clip `twitchClipId` и `editUrl` сохраняются через `CancellationToken.None` (идентификатор не теряется, даже если HTTP-запрос отменён после ответа Twitch; отмена при этом пробрасывается), статус остаётся `creating`. `GET /history/{id}` для записи в статусе `creating` с непустым `twitchClipId` вызывает `GetClipUrlAsync` (Twitch Helix Get Clips через `ITwitchAPI.Helix.Clips.GetClipsAsync`): при получении ссылки запись становится `ready` с `clipUrl`, без ссылки остаётся `creating`, ошибка запроса пишется предупреждением в лог и не меняет запись. Запись `creating` старше `VoiceClipConstants.ClipCreationTimeoutSeconds` (120 секунд, согласовано с таймаутом опроса UI) считается зависшей: без `twitchClipId` она переходит в `failed` с ошибкой «Twitch не вернул идентификатор клипа.», с `twitchClipId` и без ссылки — в `failed` с ошибкой «Twitch не вернул клип за отведённое время.»; `GET /history` также переводит такие записи в `failed` без вызовов Twitch.

## Страница ClientUi и локальные модули

Страница ClientUi доступна по маршруту `/voice-clips` и открывается из меню «Голосовые клипы» в Layout. На странице два взаимоисключающих режима:

- **«Прослушивание»** — непрерывная запись с выбранного микрофона, потоковое распознавание и автоматический вызов `POST /trigger` при совпадении сохранённой фразы;
- **«Проверка»** — запись с микрофона или загрузка аудио/видео файла, распознавание и подсветка совпадений без создания клипов; файл декодируется `decodeAudioFile` в моно `Float32Array` 16 кГц и подаётся в движок теми же чанками.

На странице также есть выбор микрофона (`listMicrophones`/`openMicrophone` в `audioCapture.ts`), редактирование настроек, отображение серверного кулдауна и история с опросом `GET /history/{id}` для записи в статусе `creating`. Выбранное устройство микрофона хранится в `localStorage` браузера, а не на сервере; настройки, кулдаун и история живут на сервере. Для доступа к микрофону нужен защищённый контекст (HTTPS или `localhost`) и разрешение браузера; без разрешения `getUserMedia` возвращает ошибку с кодом `permission`, без подходящего устройства — `no-device`. Список подписей устройств доступен после выдачи разрешения, иначе браузер скрывает `label` и часть `deviceId`.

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

Хранение — PostgreSQL, схема `twitch`, миграция `20261228080344_AddVoiceClips` создаёт таблицы `VoiceClipHistoryEntries` (с индексом по `CreatedAtUtc`) и `VoiceClipSettings`.

`VoiceClipSettings` — одна активная строка с `Id = VoiceClipConstants.SettingsId` (`1`). Если строки нет, `VoiceClipsService.GetOrCreateSettingsAsync` создаёт её при первом чтении/записи/триггере. Поля и значения по умолчанию:

| Поле | По умолчанию | Ограничения |
|---|---|---|
| `Phrases` | `[]` | до 50 фраз, каждая до 200 символов; пустые отбрасываются, пробелы обрезаются, дубликаты без учёта регистра схлопываются |
| `Language` | `ru` | `ru` или `en` |
| `CooldownSeconds` | `60` | 0–3600 |
| `Sensitivity` | `50` | 0–100 |
| `LastAutoTriggeredAtUtc` | `null` | время последнего авто-триггера (UTC) |

`PUT /settings` требует все скалярные поля (`language`, `cooldownSeconds`, `sensitivity`) и нормализует `phrases`; при нарушении ограничений возвращается `400` с текстом ошибки. `VoiceClipSettingsDto` дополнительно содержит вычисляемое `cooldownRemainingSeconds` и `lastAutoTriggeredAtUtc` в формате ISO 8601 UTC.

Правила триггера и кулдауна:

- Авто-триггер (`source: "auto"`) принимает только фразу из сохранённых настроек (`Phrases`, сравнение без учёта регистра после `Trim`); иначе `400`. Авто-триггер расходует общий серверный кулдаун: `LastAutoTriggeredAtUtc` обновляется одним условным SQL-запросом, поэтому две вкладки или устройства не могут одновременно пройти кулдаун. Если кулдаун ещё не истёк, возвращается `409`. Попытка авто-триггера расходует кулдаун даже при последующей ошибке Twitch.
- Ручной триггер (`source: "manual"`) обходит кулдаун и не расходует его; `cooldownRemainingSeconds` в ответе отражает оставшийся кулдаун от последнего авто-триггера. Фраза обязательна и не может быть пустой.
- `POST /cooldown/reset` очищает `LastAutoTriggeredAtUtc`.
- При ошибке Twitch (нет токена владельца, не настроен `Client-Id`, HTTP-ошибка, пустой ответ с идентификатором) запись истории сохраняется со статусом `failed` и санитизированным текстом `error`: токены `Bearer`, `access_token` и `client_secret` заменяются на `[redacted]`, переводы строк схлопываются, длина ограничивается 500 символами. `POST /trigger` при этом возвращает `200` с записью `failed` (ошибка Twitch не является ошибкой валидации запроса). Отмена запроса после вставки записи переводит её в `failed` с текстом «Создание клипа отменено.» и пробрасывается дальше; кулдаун авто-триггера при этом уже израсходован.
- `VoiceClipHistoryEntry` хранит `Id`, `CreatedAtUtc`, `Phrase`, `Source`, `Status`, `TwitchClipId`, `EditUrl`, `ClipUrl`, `Error`. После вставки `PruneHistoryAsync` удаляет всё старше последних 100 записей (`MaxStoredHistoryEntries`); API истории отдаёт не более 50 записей (`DefaultHistoryLimit`/`MaxHistoryLimit`, `limit` зажимается в 1–50). Записи возвращаются новыми сверху (`CreatedAtUtc`, затем `Id` по убыванию).
- Успешное создание и ошибка пишутся в бизнес-журнал через `IBusinessActivityLogger` с `Category = "voice-clips"`, действиями `clip-created` и `clip-create-failed` (см. [Бизнес-логирование в MARS](../architecture/business-activity-logging.md)).

Нативный клип создаёт сам Twitch: он захватывает примерно последние 30 секунд эфира, требует активной трансляции и действующего токена владельца канала. Scope `clips:edit` (а также `channel:manage:clips`, `editor:manage:clips`) уже входит в набор прав владельца в `TwitchAuthorizationLink.Scopes`. Фактическая длительность, задержка появления клипа и доступность ссылки зависят от Twitch.

## REST API

Базовый путь — `/api/Twitch/voice-clips` (`[Route("api/Twitch/voice-clips")]` в `VoiceClipsController`). Gateway проксирует маршрут `/api/Twitch/{**remainder}` на `twitch-core` (`src/MARS.Gateway/appsettings.json`). DTO лежат в `src/MARS.Twitch/MARS.Twitch.Application/Models` и сериализуются с camelCase-именами полей.

| Метод и путь | Тело/параметры | Ответ | Статусы |
|---|---|---|---|
| `GET /settings` | — | `VoiceClipSettingsDto` (`phrases`, `language`, `cooldownSeconds`, `sensitivity`, `lastAutoTriggeredAtUtc`, `cooldownRemainingSeconds`) | `200`, `500` |
| `PUT /settings` | `UpdateVoiceClipSettingsRequest` (`phrases`, `language`, `cooldownSeconds`, `sensitivity`) | `VoiceClipSettingsDto` | `200`, `400`, `500` |
| `POST /trigger` | `TriggerVoiceClipRequest` (`phrase`, `source`: `auto` или `manual`) | `VoiceClipTriggerResponse` (`entry`, `cooldownRemainingSeconds`) | `200`, `400`, `409`, `500` |
| `POST /cooldown/reset` | — | `VoiceClipSettingsDto` | `200`, `500` |
| `GET /history?limit=` | `limit` (необязательный; по умолчанию 50, зажимается в 1–50) | массив `VoiceClipHistoryEntryDto`; зависшие `creating` старше 120 с переводятся в `failed` | `200`, `500` |
| `GET /history/{id:guid}` | — | `VoiceClipHistoryEntryDto`; для `creating` с `twitchClipId` пробует получить `clipUrl` через Twitch Get Clips, зависшие `creating` старше 120 с переводятся в `failed` | `200`, `404`, `500` |

`VoiceClipHistoryEntryDto` содержит `id`, `createdAtUtc`, `phrase`, `source`, `status`, `twitchClipId`, `editUrl`, `clipUrl`, `error`. Статусы: `creating`, `ready`, `failed`; источники: `auto`, `manual`.

Формат ошибок — JSON-объект `{ "error": "текст" }`. Конфликт кулдауна (`409`) дополнительно содержит `cooldownRemainingSeconds` и `message`, а `error` равен `cooldown`. Отсутствующая запись истории (`GET /history/{id}`) возвращает `404` с `{ "error": "Запись истории не найдена." }`. Внутренние ошибки контроллера логируются и возвращают `500` с `{ "error": "Внутренняя ошибка сервиса голосовых клипов." }`; отмена запроса пробрасывается без преобразования в `500`.

## Проверка и диагностика

Сборка сервиса:

```powershell
dotnet build src/MARS.Twitch/MARS.Twitch.Host/MARS.Twitch.Host.csproj -c Release
```

Тесты backend (фильтры Microsoft.Testing.Platform передаются после `--`):

```powershell
dotnet test tests/MARS.Twitch.Tests/MARS.Twitch.Tests.csproj -c Release -- --filter-class "*VoiceClipsController*" --filter-class "*VoiceClipsService*" --filter-class "*TwitchClipsApi*"
```

`VoiceClipsControllerTests` проверяют контракт статусов/полей на моках `IVoiceClipsService`; `VoiceClipsServiceTests` используют `TwitchTestDbContextFactory` поверх `PostgresTestDbContextFactory<TwitchDbContext>` — реальный PostgreSQL через Testcontainers и настоящие миграции; `TwitchClipsApiTests` подменяют HTTP/Twitch API заглушками. Живой вызов Twitch Create Clip/Get Clips в автоматических тестах не выполняется: для него нужны действующий токен владельца и активный эфир.

Проверка frontend:

```bash
cd src/MARS.ClientUi && npx tsc -b --noEmit && yarn test --run src/shared/asr src/shared/voiceClips && yarn build
```

Где смотреть причины проблем:

- **UI и браузер.** Страница `/voice-clips`; в DevTools → Network — запросы к `/api/Twitch/voice-clips/...`, в Console/Worker — ошибки `AsrError` с `code` (`unsupported`, `worker`, `asset`, `model`, `session`, `permission`, `no-device`, `device-busy`, `decode`, `disposed`, `unknown`) и прогресс загрузки (`wasm`, `vad`, `model`). В `localStorage` хранится только выбранный микрофон.
- **API.** `GET /api/Twitch/voice-clips/settings` показывает сохранённые фразы, язык, кулдаун и `cooldownRemainingSeconds`; `GET /history?limit=10` и `GET /history/{id}` — статус, `error`, `twitchClipId`, `editUrl`, `clipUrl`. Запись `failed` содержит санитизированную причину сбоя Create Clip.
- **Логи сервиса.** Ошибки получения ссылки на клип пишутся предупреждением `Не удалось получить ссылку на клип Twitch {ClipId}`; ошибки контроллера — `ILogger<VoiceClipsController>`; успех/ошибка создания клипа — бизнес-активности `voice-clips`/`clip-created` и `voice-clips`/`clip-create-failed`.

## Ограничения

- tinyasr — single-thread WASM; многопоточный режим и заголовки COOP/COEP не используются, поэтому модель и распознавание работают в одном Worker-потоке.
- Модель (~33 МБ) и WASM загружаются с нашего origin при каждом холодном старте; офлайн-кеша модели нет. Требуется поддержка `DecompressionStream` для gzip-ассетов.
- Микрофон доступен только в защищённом контексте (HTTPS или `localhost`) и после разрешения браузера; без разрешения или устройства запись невозможна.
- Нативный клип Twitch не гарантирует ровно 30 секунд, требует активного эфира и действующего токена владельца со scope клипов; готовность ссылки зависит от Twitch, поэтому UI опрашивает `GET /history/{id}`.
- Авто-триггер срабатывает только на фразу из сохранённых настроек и расходует общий серверный кулдаун (в том числе при ошибке Twitch); ручной триггер обходит кулдаун и не расходует его.
- Доступны только языки `ru` и `en`; автоопределение языка и `tinypar` не подключены.
