# Управляемые cookies YouTube и Яндекс.Музыки

Как `MARS.YouTube` принимает, проверяет, шифрует и активирует Netscape-файлы cookies для yt-dlp, а также как работает редактируемый userscript синхронизации cookies из браузера. Источник истины — код `src/MARS.YouTube`, `src/MARS.Gateway/appsettings.json`, `docker-compose.yml`, `.env.*.example` и тесты `tests/MARS.YouTube.Tests`, `tests/MARS.YouTube.Integration.Tests`, `tests/MARS.Gateway.Tests`.

## Назначение и границы

В Control Room cookies загружаются отдельно для двух провайдеров: `youtube` (YouTube) и `yandex-music` (Яндекс.Музыка). Файл каждого провайдера хранится отдельно в зашифрованном виде в собственной БД `mars_youtube` сервиса `MARS.YouTube`. yt-dlp принимает один `--cookies`, поэтому сервис собирает один общий активный Netscape-файл из сохранённых провайдерских jar-ов в tmpfs.

Содержимое cookies не возвращается API управления, не пишется в логи, бизнес-активности, БД, образ или постоянный диск. Наружу доступны только метаданные: количество cookies, домены, ревизия, время и результат проверки. Исключение — открытый `userscript.user.js`: он отдаёт полный JS-код userscript с уже вшитым активным телом редактируемого скрипта (и оставленный для старых загрузчиков `userscript-runtime`), но не cookies.

## REST API: защищённые методы

Все методы ниже требуют заголовок `X-Api-Key` (или `Api-Key`) с `ServiceAuth:ApiKey`. Через Gateway они идут через узкие маршруты `/api/YouTube/cookies` и `/api/YouTube/cookies/{**remainder}` с политикой `ServiceApiKey`; общего маршрута `/api/YouTube` нет. Gateway проверяет ключ и проксирует заголовок в `MARS.YouTube`, где контроллер повторно проверяет ту же политику.

| Метод | Путь | Назначение |
|---|---|---|
| `GET` | `/api/YouTube/cookies` | Статус обоих провайдеров, доступность БД и резервного файла |
| `GET` | `/api/YouTube/cookies/health` | Панель здоровья cookies: вердикты, userscript, backend, sync, проба и canary-треки (`OperationResult<CookieHealthDto>`) |
| `PUT` | `/api/YouTube/cookies/{provider}` | Загрузка/замена multipart-файла; поле файла — `file` |
| `DELETE` | `/api/YouTube/cookies/{provider}` | Удаление managed-cookies провайдера и возврат к env-fallback |
| `POST` | `/api/YouTube/cookies/{provider}/verify` | Живая перепроверка активных cookies без удаления/отключения |
| `GET` | `/api/YouTube/cookies/userscript` | Активный редактируемый JS-скрипт (`CookieUserscriptDocumentDto`) |
| `PUT` | `/api/YouTube/cookies/userscript` | Сохранить новую ревизию скрипта; тело `CookieUserscriptSaveRequest` |
| `POST` | `/api/YouTube/cookies/userscript/reset` | Создать новую ревизию из встроенного скрипта |
| `GET` | `/api/YouTube/cookies/userscript/revisions` | Закреплённые + последние 10 незакреплённых ревизий (`CookieUserscriptRevisionDto`) |
| `GET` | `/api/YouTube/cookies/userscript/revisions/{revision:int}` | Документ конкретной ревизии |
| `POST` | `/api/YouTube/cookies/userscript/revisions/{revision:int}/restore` | Создать новую ревизию копированием старой |
| `PUT` | `/api/YouTube/cookies/userscript/revisions/{revision:int}/pin` | Закрепить/открепить ревизию; тело `CookieUserscriptPinRequest` |
| `GET` | `/api/YouTube/cookies/logs` | Журнал событий; фильтры `provider`, `source`, `limit` (по умолчанию 200, максимум 500) |
| `POST` | `/api/YouTube/cookies/{provider}/userscript/sync-request` | Запросить у userscript внеплановую синхронизацию cookies |
| `POST` | `/api/YouTube/cookies/{provider}/userscript/ping` | Запросить у userscript внеплановый heartbeat |

`provider`: `youtube` или `yandex-music`. Неизвестный провайдер в пути — `400 application/problem+json`. Максимальный размер файла cookies — 256 КБ, запроса — 512 КБ.

Все ответы обёрнуты в `OperationResult<T>` (`success`, `result`, `errorMessage`, `statusCode`). Бизнес-отказы, включая ошибки валидации и недоступность БД для методов управления скриптом/журналом, возвращаются с HTTP `200`, `success=false` и текстом в `errorMessage`; `UploadAsync`/verify дополнительно заполняют `result` актуальным `CookieOperationResultDto`.

### DTO управления

- `CookieUserscriptDocumentDto(revision, content, isBuiltin, isPinned, updatedAtUtc, sizeBytes)` — при пустой таблице возвращается встроенный скрипт с `revision=0`, `isBuiltin=true`, `updatedAtUtc=null`. Для сохранённой ревизии `isBuiltin=false`, `updatedAtUtc` — время создания.
- `CookieUserscriptRevisionDto(revision, isPinned, isActive, sizeBytes, createdAtUtc)` — `isActive` истинно для максимальной ревизии.
- `CookieUserscriptRuntimeDto(revision, content, updatedAtUtc)` — ответ legacy-эндпоинта `userscript-runtime` для старых загрузчиков.
- `CookieEventDto(id, occurredAtUtc, provider, source, action, outcome, level, message, durationMs, revision)`.
- `CookieUserscriptSaveRequest(content)`, `CookieUserscriptPinRequest(pinned)`, `CookieClientLogRequest(provider, level, action, message, loaderVersion?, scriptRevision?)` — два последних поля опциональны и обратно совместимы со старыми userscript. `CookieUserscriptHeartbeatRequest(provider, loaderVersion?, scriptRevision?, capabilities?)`, `CookieUserscriptHeartbeatResultDto(syncRequested)` и `CookieUserscriptCapabilityDto(key, available)` описывают команду heartbeat и доступные права.
- `CookieHealthDto(providers, databaseAvailable, databaseMessage)` и вложенные DTO здоровья: `CookieProviderHealthDto`, `CookieUserscriptHealthDto`, `CookieClientLogHealthDto`, `CookieBackendHealthDto`, `CookieSyncHealthDto`, `CookieProbeHealthDto`, `CookieProbeTargetRefDto`, `CookieTracksHealthDto`, `CookieProbeTargetHealthDto`. `CookieUserscriptHealthDto` дополнительно содержит `capabilities` (список `{key, available}` или `null`, если права ещё не сообщались), `syncRequestPending` и `pingPending`. Имена JSON — camelCase. Сырые URL целей и значения cookies наружу не отдаются.

Валидация сохранения скрипта: непустое/не пробельное содержимое, корректный UTF-8, размер не более 128 КБ (`131072` байта). Новая ревизия всегда создаётся с `isPinned=false`. `reset` тоже создаёт новую сохранённую ревизию (строка в БД не заводится заранее). Прунинг при каждом создании ревизии (save/restore/reset) удаляет старые незакреплённые ревизии, оставляя все закреплённые и последние 10 незакреплённых. Открепление само по себе ничего не удаляет — чистка произойдёт при следующем сохранении.

`PUT /api/YouTube/cookies/{provider}` (multipart, поле `file`), `DELETE` и `POST .../verify` возвращают `CookieOperationResultDto` в `result`:

```json
{
  "succeeded": true,
  "outcome": "saved",
  "message": "Cookies проверены и сохранены.",
  "status": { "providers": [], "databaseAvailable": true, "databaseMessage": null }
}
```

`outcome`:

- загрузка/синхронизация: `saved`, `invalid`, `rejected`, `verification-unavailable`, `storage-unavailable`;
- удаление: `deleted`, `conflict`, `storage-unavailable`;
- перепроверка: `verified`, `rejected`, `verification-unavailable`, `not-configured`, `unavailable`, `conflict`, `storage-unavailable`.

`succeeded=true` только для `saved`, `deleted`, `verified`.

## REST API: открытые методы для userscript

Эти маршруты доступны анонимно через отдельные открытые правила Gateway без `AuthorizationPolicy` (они имеют приоритет над защищённым catch-all `/api/YouTube/cookies/{**remainder}`) и не требуют `X-Api-Key`:

| Метод | Путь | Назначение |
|---|---|---|
| `POST` | `/api/YouTube/cookies/{provider}/sync` | Синхронизация Netscape cookies из userscript |
| `GET` | `/api/YouTube/cookies/userscript.user.js` | Полный userscript для Tampermonkey/Violentmonkey с вшитым активным телом и ревизией (`@version 2.1.0.<revision>`) |
| `GET` | `/api/YouTube/cookies/userscript-runtime` | Legacy для старых загрузчиков `1.1.x`: активный runtime скрипта (`OperationResult<CookieUserscriptRuntimeDto>`) |
| `POST` | `/api/YouTube/cookies/userscript/client-log` | Клиентский журнал userscript (`CookieClientLogRequest`) |
| `POST` | `/api/YouTube/cookies/userscript/heartbeat` | Heartbeat с версией и правами userscript (`CookieUserscriptHeartbeatRequest` → `OperationResult<CookieUserscriptHeartbeatResultDto>`) |

### Sync

`POST /api/YouTube/cookies/{provider}/sync` принимает только `Content-Type: text/plain` (параметр charset допустим), тело — сырой Netscape cookies.txt, лимит запроса 512 КБ, чтение в сервисе ограничено 256 КБ. Неверный Content-Type — `415 application/problem+json`, неизвестный провайдер — `400 application/problem+json`. Семантика строгой живой проверки та же, что у ручной загрузки: cookies сохраняются только после успешной проверки yt-dlp. Ответ — `OperationResult<CookieOperationResultDto>` с HTTP `200` даже при `success=false`; `result` заполнен исходом (`saved`, `invalid`, `rejected`, `verification-unavailable`, `storage-unavailable` и т. д.). Обрыв или усечение тела запроса (`IOException`/`BadHttpRequestException`) не считается необработанной ошибкой сервера: возвращается fail-envelope с `outcome=invalid` и сообщением «Не удалось прочитать тело запроса.». Тело не логируется и не возвращается.

Опциональные заголовки sync: `X-MARS-Loader-Version` (обрезается/очищается, максимум 64 символа) и `X-MARS-Script-Revision` (целое неотрицательное число). Старые userscript без заголовков продолжают работать: значения сохраняются как `null`. Версия и ревизия записываются в состояние userscript (`cookie_userscript_state`) и участвуют в вердикте `attention` (устаревший загрузчик или несовпадение ревизии). После каждой попытки sync (включая `invalid`/`rejected`/`verification-unavailable`/`storage-unavailable`) сохраняется `last_sync_*`: исход, сообщение, число cookies и домены (только при успешном разборе), ревизия и `last_sync_compared_jar_revision`/`last_sync_matches_jar` — результат сравнения канонического кандидата с текущим сохранённым jar на сервере (расшифровка только на сервере, plaintext не хранится). Для успешного `saved` сравнение указывает на новую ревизию и равно `true`; ошибка записи состояния не ломает sync.

### Полный userscript `userscript.user.js`

Отдаётся как `application/javascript; charset=utf-8` с `Cache-Control: no-store`. Это готовый userscript для Tampermonkey/Violentmonkey: в момент генерации в статическую функцию-обёртку `__marsRunBody()` дословно вставляется активное тело ревизии из `userscript_revisions` (или встроенное `UserscriptTemplateConstants.DefaultBody` с ревизией `0`, если сохранённых ревизий нет). Публичный origin (`baseUrl`) вычисляется из `X-Forwarded-Proto`/`X-Forwarded-Host` (если заданы и валидны) иначе из `Request.Scheme`/`Request.Host`; host санитизируется, некорректные значения игнорируются. Окружение берётся из `IHostEnvironment.EnvironmentName` (`Development` → `dev`, `Production` → `prod`, прочее значение приводится к нижнему регистру, недопустимые символы заменяются на `-` и метка обрезается до 32 символов; пустое — `unknown`). Генератор валидирует `baseUrl` (абсолютный `http`/`https` с непустым host) и нормализует его до схемы и authority.

Заголовок Tampermonkey/Violentmonkey содержит:

- `@name MARS Cookies Sync Loader (<окружение> · <authority>)` и `@namespace https://github.com/RXDCODX/MARS/<authority>` — идентичность скрипта различается по окружению и публичному адресу (`localhost:6001` для dev, домен/порт prod), поэтому dev- и prod-копии устанавливаются отдельными скриптами и не заменяют друг друга; установленные обе копии работают одновременно, каждая синхронизирует cookies в свой MARS;
- `@version 2.1.0.<activeRevision>` (для встроенной ревизии `0` — `2.1.0.0`): версия загрузчика `2.1.0` и ревизия вшитого тела;
- `@description Синхронизирует cookies MARS с выбранным провайдером`;
- `@match`: `https://*.youtube.com/*` (покрывает YouTube и YouTube Music); для доступа `GM_cookie` к cookie-доменам YouTube — `https://*.google.com/*` и `https://*.googlevideo.com/*`; для доступа `GM_cookie` к cookie-доменам Яндекс.Музыки — `https://*.yandex.ru/*`, `https://*.yandex.com/*`, `https://*.yandex.net/*`, `https://*.yandex.kz/*`, `https://*.yandex.by/*`, `https://*.yandex.ua/*`; для воспроизведения SoundCloud — `https://*.soundcloud.com/*` (только playback-only: без cookie-провайдера, без вызовов provider-only эндпоинтов). Скрипт разделяет cookie-провайдера (`provider`: `youtube` для `youtube.com` и его поддоменов, включая `music.youtube.com`; `yandex-music` для `music.yandex.ru`/`.com`/`.kz`/`.by`/`.ua`) и playback site (`playbackSite`: `youtube`, `yandex-music`, `soundcloud` для `soundcloud.com` и поддоменов). Хосты без `provider` и `playbackSite` завершают работу сразу;
- `@grant GM_cookie, GM_xmlhttpRequest, GM_getValue, GM_setValue, GM_notification, GM_registerMenuCommand, unsafeWindow` (набор прав не меняется; новых `@grant` для отчёта о треке нет);
- `@connect <host публичного MARS>`, `@run-at document-idle`, `@updateURL` и `@downloadURL` на `<baseUrl>/api/YouTube/cookies/userscript.user.js`.

В Violentmonkey доступ `GM_cookie` к HttpOnly-cookies по умолчанию отключён и требует двух галочек «Allow GM_cookie to access HTTP-only cookies» (рус. «Разрешить GM_cookie доступ к куки только для HTTP»): глобальной в настройках расширения и персональной у скрипта в «Настройках скрипта» формы правки (после включения сохранить скрипт). Иначе `GM_cookie.list` вернёт только обычные cookies, и авторизованные сессии YouTube/Яндекс.Музыки не попадут в sync. В Tampermonkey доступ к HttpOnly-cookies открывается вместе с `@grant GM_cookie`.

Преамбула скрипта задаёт `baseUrl`, `loaderVersion = '2.1.0'`, `scriptRevision` (ревизия вшитого тела, `0` для встроенного), `providerRoots` — объект `{ "youtube": ["youtube.com", "google.com", "googlevideo.com"], "yandex-music": ["yandex.ru", "yandex.com", "yandex.net", "yandex.kz", "yandex.by", "yandex.ua"] }`, и раздельно определяет cookie-провайдера `provider` и playback site `playbackSite` по hostname. Она содержит `sanitizeLogText`, `reportClientLog` (`POST <baseUrl>/api/YouTube/cookies/userscript/client-log` с `loaderVersion` и `scriptRevision`; вызов блокируется без известного `provider`), `notify` (`GM_notification`), heartbeat загрузчика через client-log (`action=heartbeat`, `level=info` при старте, раз в 5 минут и по `focus`, если с прошлого heartbeat прошло не менее 5 минут) и проверку `GM_cookie`. Отчёт о воспроизводимом треке отвязан от `GM_cookie`: если тело поддерживает репортёр, `__marsRunBody()` вызывается сразу (на `youtube`/`yandex-music` даже без `GM_cookie`, и всегда на SoundCloud), а cookie-функции тела (`__marsCookieSyncStart`) активируются только после успешной проверки `GM_cookie` при наличии cookie-провайдера. При отсутствии/запрете `GM_cookie` (нет `GM_cookie.list`, ошибка или нет ответа за 10 секунд) для cookie-провайдера скрипт по-прежнему отправляет client-log `gm-cookie-unavailable`, показывает уведомление и не запускает cookie-синхронизацию; `GM_cookie`-проверка выполняется только при наличии `provider`, поэтому SoundCloud не делает provider-only запросов. При успешной проверке `GM_cookie.list({ url: location.href })` вызывается `startCookieFeatures()`, которая запускает heartbeat преамбулы и `__marsCookieSyncStart()` (или `__marsRunBody()` для старых тел без репортёра); тело выполняется в области видимости преамбулы с сохранением `return`.

В отдаваемом скрипте нет динамической компиляции: отсутствуют `eval`, `new Function`, Trusted Types-политики, runtime-кеш и запрос `/userscript-runtime`. Если `ICookieUserscriptService.GetActiveAsync` не смог прочитать БД, `userscript.user.js` всё равно возвращается (HTTP 200) со встроенным телом `DefaultBody` и ревизией `0` (`@version 2.1.0.0`, `scriptRevision = 0`).

Правки из редактора применяются не на следующей загрузке страницы: после сохранения новой ревизии нужно обновить userscript в Tampermonkey/Violentmonkey — автоматически по `@updateURL`/`@downloadURL` (менеджер сравнивает `@version`) или вручную переустановить/обновить скрипт со страницы `/media-cookies`. Старые установленные загрузчики `1.1.x` с той же идентичностью (`@name`/`@namespace`) подтянут новую версию `2.1.0.<activeRevision>` (при встроенной ревизии — `2.1.0.0`) по автообновлению; скрипты прежней идентичности (до разделения по окружению/authority) автоматически не обновляются и требуют переустановки. До обновления health-панель показывает `loaderOutdated` (`latestLoaderVersion` `2.1.0`).

### Встроенный редактируемый скрипт и автосинхронизация

Встроенное тело (константа `UserscriptTemplateConstants.DefaultBody`) читает cookies текущего провайдера через `GM_cookie.list` по allowlist-доменам из `providerRoots[provider]`, собирает валидный Netscape cookies.txt (7 tab-полей, `#HttpOnly_` для `httpOnly`, `TRUE`/`FALSE` для `hostOnly`, путь, `secure`, `floor(expirationDate)` или `0`, фильтр некорректных имён/значений/control-символов, дедупликация, заголовок `# Netscape HTTP Cookie File`) и отправляет его `POST <baseUrl>/api/YouTube/cookies/{provider}/sync` с `Content-Type: text/plain;charset=utf-8`.

Проверка выполняется при загрузке страницы, по событию `focus` и каждые 60 секунд; одновременно допускается только один цикл. Таймаут `postSync` — 120 000 мс (проверка cookies теперь включает canary-прогоны). `postSync` отправляет заголовки `X-MARS-Loader-Version` (`2.1.0`) и `X-MARS-Script-Revision` (ревизия вшитого в скрипт тела, `scriptRevision`). Перед отправкой считается простой hash Netscape-текста и сравнивается с последним отправленным hash в `GM_getValue/GM_setValue`; неизменившийся снимок после `rejected`/`verification-unavailable` не отправляется повторно до ручной команды меню `Синхронизировать cookies MARS`, которая форсирует sync и показывает результат через `GM_notification`. Сетевые ошибки/лимит 429/отсутствие cookies не бросают исключение, а пишутся через `reportClientLog(level, action, message)` в `<baseUrl>/api/YouTube/cookies/userscript/client-log` (payload включает `loaderVersion` и `scriptRevision`); значения cookies не логируются и не показываются. Версия загрузчика — `2.1.0`.

Тело раз в 15 секунд (`15000` мс), сразу при старте и дополнительно по `focus`/`visibilitychange` (не чаще раза в 5 секунд) отправляет `POST <baseUrl>/api/YouTube/cookies/userscript/heartbeat` с `provider`, `loaderVersion`, `scriptRevision` и `capabilities`. `capabilities` вычисляется по фактически доступным в теле API: `gm-cookie` (есть `GM_cookie.list`), `gm-xmlhttp-request`, `gm-get-value`, `gm-set-value`, `gm-notification`, `gm-register-menu-command`, `unsafe-window`. Если ответ `success=true` и `result.syncRequested=true`, тело вызывает `checkAndSync(true)` (форс-синк даже при неизменном hash; пока идёт текущий sync, следующий heartbeat повторит команду). Сетевые ошибки, прерывание или таймаут heartbeat тихо игнорируются и не пишутся в client-log. Новые `@grant` не добавляются.

### Отчёт о воспроизводимом треке (`browser-track`)

Встроенное тело содержит репортёр текущего трека для `MARS.SoundRequest`; он работает на `youtube.com` (включая YouTube Music), `music.yandex.*` и `soundcloud.com` (включая поддомены), независимо от синхронизации cookies и без `GM_cookie`, и только сообщает о воспроизведении (без действий с очередью SoundRequest). Каждые ~1.5 с (`reconcileMs = 1500`) и по событиям `play`/`pause`/`ended`/`seeked`/`loadedmetadata` репортёр сверяет фактическое воспроизведение и метаданные; при реальном воспроизведении (`!paused && !ended`) отправляет `POST <baseUrl>/api/SoundRequest/userscript/browser-track` через `GM_xmlhttpRequest` с `Content-Type: application/json`, таймаутом 5000 мс и без логирования/передачи cookies. Не-2xx и сетевые ошибки игнорируются.

JSON-тело (camelCase): `source` (`youtube` | `yandex-music` | `soundcloud`), `title` (непустой при `playing=true`), `artist`, `album`, `artworkUrl` (абсолютный `http`/`https` URL или `null`), `url` (абсолютный `http`/`https` URL трека или `null`), `durationSeconds` (finite > 0 или `null`), `positionSeconds` (finite >= 0, округление вниз до 2 знаков), `playing` (boolean), `tabId` (стабильный случайный id вкладки в `sessionStorage`), `startedAt` (мс epoch начала текущего воспроизведения/трека). Длительность/позиция берутся из играющего `<video>`/`<audio>` (fallback — таймлайн/DOM), метаданные — в первую очередь из `navigator.mediaSession.metadata`/`playbackState` с DOM/`unsafeWindow.externalAPI` fallback по сайтам: YouTube/YouTube Music (`.title.ytmusic-player-bar`, `.byline.ytmusic-player-bar`, artwork плеера, videoId из URL/канонического URL/`og:url`/media src → `https://www.youtube.com/watch?v=<id>`), Яндекс.Музыка (пустые/сброшенные метаданные с title, равным `document.title`, и radio/generic-мусор игнорируются; `externalAPI.getCurrentTrack` — title/artists/album/cover/duration; DOM-плеер), SoundCloud (`.playbackSoundBadge__titleLink` с href/title, `.playbackSoundBadge__lightLink` для артиста, artwork из background/`og:image`, `.playControl.playing`, `.playbackTimeline__timePassed`/`.playbackTimeline__duration`, permalink трека). `artworkUrl` выбирается наибольшим из MediaSession artwork с проверкой абсолютного `http`/`https` URL.

`startedAt` обновляется при старте воспроизведения и при смене трека во время игры (авто-переход — новый старт). Между вкладками выбран один «победитель» в `GM_setValue('mars_browser_track_winner')` (`{tabId, startedAt, source, playing}` + служебный `updatedAt`); побеждает реально играющая вкладка с самым новым `startedAt`, и только она отправляет отчёты. Победитель опрашивает общее состояние каждые ~1.5 с и по событиям; при паузе/остановке/завершении он сразу отправляет `playing=false` с тем же `source`/`tabId`/`startedAt` и очищает общего победителя, только если всё ещё является им, чтобы другая играющая вкладка могла перехватить лидерство со своим `startedAt`. Пока трек играет, победитель шлёт keepalive каждые ~10 с (`keepaliveMs = 10000`) и при `seeked`/смене трека/старте. На `pagehide`/`beforeunload` отправляется best-effort `playing=false` (запрос может не успеть, но у сервера есть TTL 30 с); на `blur`/скрытие вкладки очистка не отправляется, фоновая музыка продолжает играть. Сервер `MARS.SoundRequest` хранит последний отчёт в памяти с TTL 30 с и экстраполирует прогресс из `positionSeconds` + `reportedAtUtc`, показывая трек в UI только когда очередь SoundRequest пуста.

### Runtime, client-log и heartbeat

`GET /api/YouTube/cookies/userscript-runtime` — legacy-эндпоинт для старых загрузчиков `1.1.x`: возвращает `OperationResult<CookieUserscriptRuntimeDto>`; при пустой таблице — встроенный скрипт ревизии 0, при ошибке БД — fail-envelope. Актуальный `userscript.user.js` его не запрашивает, так как тело вшито в скрипт при генерации.

Актуальный userscript шлёт client-log и heartbeat из преамбулы и вшитого тела.

`POST /api/YouTube/cookies/userscript/client-log` — JSON `CookieClientLogRequest`, лимит запроса 8 КБ. `provider` — `null` или известный slug; `level` — `info|warning|error`; `action` соответствует `^[a-z][a-z0-9-]{0,63}$`; `message` непустое, обрезается и очищается от control-символов до ~1000 символов; опциональные `loaderVersion` (до 64 символов) и `scriptRevision` (неотрицательное целое) очищаются/отбрасываются при некорректном значении. Для любого client-log с известным провайдером обновляется `cookie_userscript_state` (`last_seen_at_utc`, `last_seen_kind`, `loader_version`, `script_revision`). Для `action=heartbeat` обновляется только состояние, запись в `cookie_events` не создаётся. Для остальных действий дополнительно обновляются `last_client_log_*` и пишется событие: `error -> failed`, `warning -> warning`, `info -> recorded`, `source=client`. Ошибки state-store логируются warning и не ломают ответ (`OperationResult.Ok()`). Невалидный запрос возвращает fail-envelope `OperationResult`. Успешный ответ — `OperationResult.Ok()` (`{ "success": true }`).

`POST /api/YouTube/cookies/userscript/heartbeat` — JSON `CookieUserscriptHeartbeatRequest`, лимит запроса 8 КБ. `provider` обязателен и должен быть известен (`youtube`/`yandex-music`); `loaderVersion` и `scriptRevision` санитизируются как в sync; `capabilities` — необязательный список ключей прав, который фильтруется по `UserscriptCapabilityConstants.All` (семь ключей: `gm-cookie`, `gm-xmlhttp-request`, `gm-get-value`, `gm-set-value`, `gm-notification`, `gm-register-menu-command`, `unsafe-window`) и дедуплицируется. Heartbeat обновляет `last_seen_*`, версию/ревизию и сохраняет права с `capabilities_updated_at_utc` при любом переданном `capabilities`, включая пустой список `[]` («права переданы, ни одно не доступно»); только `capabilities=null` не затирает ранее сохранённые права. Ответ — `OperationResult<CookieUserscriptHeartbeatResultDto>` с `syncRequested`. Невалидный запрос — fail-envelope с HTTP `200`; ошибка хранилища логируется warning и возвращает успешный ответ с `syncRequested=false`, чтобы не ломать скрипт.

### Ручное управление синхронизацией и права

Защищённые команды `POST /api/YouTube/cookies/{provider}/userscript/sync-request` и `POST /api/YouTube/cookies/{provider}/userscript/ping` (та же авторизация `X-Api-Key`, что у upload/verify/delete; неизвестный провайдер — `400 application/problem+json`) атомарно поднимают `sync_requested_at_utc`/`ping_requested_at_utc`, не затирая остальные поля строки `cookie_userscript_state`. Более старое время не откатывает уже установленный запрос. Ошибка хранилища возвращает fail-envelope `OperationResult`.

Ожидание команды вычисляется при чтении без отдельных clear-записей: `syncRequestPending = syncRequestedAtUtc != null && (lastSyncAtUtc == null || lastSyncAtUtc < syncRequestedAtUtc)`, `pingPending = pingRequestedAtUtc != null && (lastSeenAtUtc == null || lastSeenAtUtc < pingRequestedAtUtc)`. `syncRequested` в ответе heartbeat использует ту же формулу `syncRequestPending`. Userscript выполняет форс-синк после heartbeat с `syncRequested=true`, а `ping` закрывается любым следующим heartbeat (в том числе новым 15-секундным).

Обязательные права (`UserscriptCapabilityConstants.Required`): `gm-cookie`, `gm-xmlhttp-request`, `gm-get-value`, `gm-set-value`. Если браузер сообщил права, но не хватает хотя бы одного обязательного, health возвращает attention-вердикт с кодом `capabilities-missing` и подсказкой переустановить/обновить userscript и разрешить недостающие права.

### Rate limiting

Открытые `sync`, `client-log` и `heartbeat` защищены встроенным ASP.NET Core rate limiter: фиксированное окно, партиция по первому IP из `X-Forwarded-For` (если есть) иначе по remote IP. Значения по умолчанию: 30/мин для sync, 60/мин для client-log и 120/мин для heartbeat (окно 60 с); настраиваются секцией `CookieRateLimiting` (`SyncPermitLimit`, `ClientLogPermitLimit`, `HeartbeatPermitLimit`, `WindowSeconds`). При превышении — `429 application/problem+json`. В интеграционных тестах лимиты поднимаются явно; отдельный тест проверяет 429. Это базовая защита от случайного/простого флуда, а не строгая аутентификация: при прямом доступе к сервису в обход Gateway заголовок `X-Forwarded-For` можно подделать, поэтому наружу должен быть открыт только Gateway.

## Панель здоровья cookies (`GET /api/YouTube/cookies/health`)

Защищённый метод (`X-Api-Key`, политика `ServiceApiKey`) возвращает `OperationResult<CookieHealthDto>` с двумя провайдерами (`youtube`, `yandex-music`). `CookieHealthDto` содержит `providers`, `databaseAvailable`, `databaseMessage`. Для каждого провайдера:

- `verdict`, `summary`, `actionHint` — вердикт, русский текст и подсказка действия;
- `userscript`: `lastSeenAtUtc`, `lastSeenKind`, `isOnline` (онлайн при `lastSeen <= 15 минут`), `loaderVersion`, `latestLoaderVersion` (`2.1.0`), `loaderOutdated`, `scriptRevision`, `activeScriptRevision`, `lastClientLog`, `capabilities` (`key`/`available` по семи ключам или `null`, если права ещё не сообщались), `syncRequestPending`, `pingPending`;
- `backend`: `configured`, `active`, `source` (`managed`/`environment`/`unavailable`/`none`), `environmentFallbackConfigured`, `cookieCount`, `domains`, `revision`, `updatedAtUtc`, `verifiedAtUtc`, `verificationStatus`, `verificationMessage`;
- `lastSync`: `occurredAtUtc`, `outcome`, `message`, `cookieCount`, `domains`, `revision`, `matchesStoredJar`;
- `probe`: `probedAtUtc`, `source`, `scope` (`candidate`/`active`), `outcome`, `stage` (`precheck`/`reference`/`canary`), `failedTarget` (`label`, `safeUrl`), `message`;
- `tracks`: `totalCount` и до 5 элементов `items` (`label`, `safeUrl`, `failureCount`, `firstFailedAtUtc`, `lastFailedAtUtc`, `lastCheckedAtUtc`, `lastOutcome`, `lastError`).

Вердикты и приоритет (сверху вниз): `rejected` («Cookies отклонены»), `verification_unavailable` («Проверка недоступна»), `unavailable` («Cookies недоступны»), `not_configured` («Не настроено»), `attention` («Требует внимания»), `capabilities-missing` (attention-вердикт: не хватает обязательных прав userscript), `environment_fallback` («Резервный файл»), `ok` («Работает»).

Правила:

- `rejected`/`verification_unavailable` для свежего sync-кандидата явно сообщают, что сохранённый набор cookies не обновлён; при `verification_unavailable` не утверждается, что сохранённые cookies недействительны. Свежий сбой sync учитывается, только если он позже последнего сохранения managed-jar и более новой успешной ручной проверки (`updatedAtUtc`/`verifiedAtUtc`); более новый успешный upload/verify перекрывает старый сбой. Отказ ручного кандидата не переводит активный jar в `rejected`.
- `environment_fallback` при отсутствии managed-cookies нейтральный и не считается предупреждением, даже если ручная проверка не выполнялась.
- Причины `attention` по приоритету: свежий неуспешный/невалидный sync, несовпадение присланного с сохранённым, устаревший loader/несовпадение `scriptRevision`, отсутствие обязательного права при переданных `capabilities` (`capabilities-missing`: «Userscript не получил нужные права: …»), ошибка в последнем client-log, jar старше 7 дней, успешная проверка старше 24 часов или отсутствует у managed.
- `lastSync.matchesStoredJar` — серверное сравнение канонического кандидата с расшифрованным сохранённым jar; `null`, если сравнить нельзя или ревизия jar изменилась после sync; для успешного `saved` — `true` относительно новой ревизии.
- `probe.failedTarget` и `tracks.items[].label/safeUrl` формируются безопасным форматтером: `label` — host+path без query/fragment/userinfo/порта (обрезка до ~100 символов), `safeUrl` только `https` для разрешённых YouTube (`watch?v=<11-символьный id>` и `youtu.be/<id>` канонизируются в `https://www.youtube.com/watch?v=<id>`) и зеркал `music.yandex.*` (чистый путь без query/fragment); остальным `safeUrl=null`, у невалидного URL — безопасная заглушка. Сырой URL никогда не возвращается.
- Треки сортируются сначала `lastOutcome in (rejected, unavailable)` по свежести проверки, затем остальные по свежести падения; возвращаются топ-5 и `totalCount`.
- При недоступности БД или state-store возвращаются частичные данные с `databaseAvailable=false` и безопасным `databaseMessage`; вердикт `ok` не выдаётся.

## Формат и фильтрация Netscape cookies.txt

Принимается только Netscape cookies.txt в UTF-8. Поддерживаются CRLF/LF, BOM, пустые строки, комментарии `#`, строки `#HttpOnly_` (префикс сохраняется). Каждая cookie-строка обязана содержать ровно 7 tab-полей: домен, флаг домена (`TRUE`/`FALSE`), путь, secure (`TRUE`/`FALSE`), неотрицательный Unix-срок, непустое имя, значение. Матчинг только по полному tab-разделителю; malformed-строка отклоняет весь файл с номером строки без эха содержимого.

Ограничения: файл до 256 КБ, до 5000 строк, до 2000 подходящих cookies, до 50 доменов в сводке.

Фильтр allowlist (домен равен или поддомен):

- `youtube`: `youtube.com`, `google.com`, `googlevideo.com`;
- `yandex-music`: `yandex.ru`, `yandex.com`, `yandex.net`, `yandex.kz`, `yandex.by`, `yandex.ua`.

Чужие браузерные cookies отбрасываются. Если после фильтра не осталось ни одной cookie, загрузка отклоняется. Дубликаты по нормализованному `domain/path/name` схлопываются, побеждает последняя строка. Нормализованный jar провайдера шифруется и хранится отдельно; общий активный файл объединяет строки провайдеров.

## Строгая живая проверка

Перед сохранением выполняется структурный разбор, затем реальный запуск yt-dlp с кандидатом cookies через те же прокси, JS-рантайм и плагины, что в production. Медиа не скачивается: используется только метаданные/симуляция (`--dump-single-json --no-playlist --skip-download`). Кандидат пишется только в приватный временный каталог внутри tmpfs (`/run/cookies/private/probe-*`, права владельца) и удаляется в `finally`.

Эталонные URL задаются в `YouTube:CookieProbeYouTubeUrl` и `YouTube:CookieProbeYandexMusicUrl` (`appsettings.json`). Для YouTube перед запуском yt-dlp в кандидате обязательна auth-cookie `__Secure-3PSID` или `LOGIN_INFO`; без неё кандидат сразу отклоняется с просьбой войти в YouTube в браузере с userscript MARS. Для YouTube требуется успешное извлечение метаданных публичного видео без bot-check/auth-ошибки. Для Яндекс.Музыки трек должен быть доступен полностью: `smart_preview` в stderr или preview-формат в JSON считаются отказом.

После успешного эталона проба прогоняет до 3 canary-целей провайдера ротацией по `last_checked_at` (сначала никогда не проверенные, затем самые давние). Canary-цель — запомненный реальный трек, на котором вызов yt-dlp упал с ошибкой cookies; их ведёт `YtDlpRunner` через `CookieProbeTargetRecorder` (оба провайдера, только при активных cookies: расшифрованная managed-строка с готовым активным файлом или env-fallback). Повторное падение того же URL обновляет `failure_count`/`last_failed_at_utc` без дубля; хранится до 100 целей на провайдера, при переполнении вытесняется запись с самым старым `last_failed_at_utc`. Проверка canary записывает `last_checked_at_utc`, `last_checked_outcome` и санитизированное классифицированное `last_checked_message` (не raw stderr): успешная — `verified`, отказ cookies/preview — `rejected`, инфраструктурная недоступность/таймаут — `unavailable` (цель не удаляется). Недоступное видео/трек удаляется из canary, и проверка продолжается. `verified` выставляется только если прошли эталон и все выбранные canary. Длинные ошибки пробы обрезаются до начала и конца сообщения через `…`.

Результат пробы сохраняется в `cookie_probe_state` после каждой реальной пробы через `YtDlpCookieProbe`: precheck отсутствия auth-cookie YouTube даёт `rejected` со стадией `precheck`; отказ эталона — стадия `reference`; отказ canary — `rejected` с `stage=canary` и `failed_target`. Отказ/недоступность проб для upload/sync пишутся со `scope=candidate`, для verify/scheduled — со `scope=active`; ошибка записи не ломает операцию. Структурный разбор, упавший до запуска yt-dlp, состояние пробы не меняет. Более старая по времени проба не перезаписывает более новую.

Проверка ограничена по времени (`YouTube:CookieProbeTimeoutSeconds`) и параллелизму (`YouTube:CookieProbeMaxConcurrency`). Определённый отказ авторизации/cookies (`rejected`) и инфраструктурная недоступность (`verification-unavailable`) различаются в ответе, но gate строгий: без успешной живой проверки cookies не сохраняются. В `CookieProviderStatusDto` поле `probeTargetCount` показывает текущее число canary-целей провайдера (загружается из БД при обновлении снимка runtime; ошибка БД не ломает refresh и даёт нули).

`POST .../verify` перепроверяет активные cookies (managed или env) и обновляет только метаданные проверки managed-строки. Он никогда не удаляет и не отключает cookies; провайдер остаётся активным с предупреждением.

## Плановая проверка и уведомления Telegram

Фоновый `CookieVerificationWorker` раз в `YouTube:CookieVerificationIntervalHours` (по умолчанию 6 часов) проверяет только провайдеров с сохранёнными managed-cookies (env-fallback не опрашивается), вызывает ту же строгую проверку, обновляет `verificationStatus`/`verifiedAt`/`verificationMessage` и никогда не удаляет и не отключает активные cookies. Ошибка отдельного провайдера/БД логируется и не роняет цикл и сервис.

Уведомления отправляются через `MARS.Telegram` типизированным gRPC (`ITelegramApi.Messages.SendAsync`) в чаты из `Telegram:LogChatIds`; в compose это `Telegram__LogChatIds__0: ${TELEGRAM_LOG_CHAT_ID:-}`. Пустой список чатов отключает уведомления (лог debug + событие `skipped`), без падения. Ошибка gRPC логируется как warning, пишется событие `failed`, и не ломает sync/verify/delete.

Правила in-memory singleton-нотификатора (состояние сбрасывается при рестарте, per-provider):

- Telegram уведомляется только при реальном получении трека через yt-dlp (resolve/download YouTube или Яндекс.Музыки), если ошибка указывает на bot-check/требование входа/истёкшую сессию или preview-поток Яндекс.Музыки;
- уведомление отправляется, только если у провайдера есть активные cookies: managed-строка расшифрована и активный файл готов, либо при отсутствии managed-строк настроен общий env-fallback;
- `rejected`, `verification-unavailable`, `invalid`, `storage-unavailable` при загрузке/sync/verify/плановой проверке Telegram не вызывают — эти результаты остаются в статусе и журнале событий;
- `verified`/`saved` сбрасывают cooldown;
- cooldown 12 часов по провайдеру: повторное уведомление в окне фиксируется как `skipped`;
- поиск/плейлисты и ошибки, не связанные с cookies (недоступный ролик, сеть, таймаут), уведомлений не вызывают;
- текст на русском: имя провайдера, сообщение о неполученном треке и инструкция заново войти и синхронизировать cookies через userscript MARS; значения cookies не попадают никогда.

## Журнал событий cookies

Таблица `youtube.cookie_events` хранит события `source`: `userscript` (`sync`), `manual` (`upload`/`delete`/`verify`), `scheduled` (`verify`), `telegram` (`notify`, исход `sent`/`skipped`/`failed`), `script` (`userscript-saved`, `userscript-reset`, `userscript-restored`, `userscript-pinned`, `userscript-unpinned`, `userscript-pruned`), `client` (клиентские записи userscript). `level` — `info|warning|error`; `duration_ms` заполняется для upload/sync/verify/delete; `revision` — для sync/upload и script-событий.

Запись best-effort: ошибка хранилища журнала логируется warning и не ломает sync/upload/verify/delete/script. Retention при записи: удаляются записи старше 30 дней и всё сверх последних 5000 по `id`; очистка тоже best-effort. Значений и plaintext cookies в журнале нет.

## Хранение и безопасность

БД `mars_youtube`, роль `mars_youtube`, строка подключения `ConnectionStrings:YouTubeCookiesDb`, пароль `MARS_YOUTUBE_PASSWORD` (см. `infrastructure/db-init/01-databases.sh`, compose и шаблоны env). Схема `youtube`:

- `cookie_jars`: одна строка на провайдера с `Provider` (PK), `ProtectedPayload` (шифротекст Data Protection), `Revision` (concurrency token), `CookieCount`, `DomainsSummary`, `UpdatedAtUtc`, `VerifiedAtUtc`, `VerificationStatus`, `VerificationMessage`;
- `userscript_revisions`: `revision` (identity PK), `content` (text), `size_bytes`, `created_at_utc` (timestamptz), `is_pinned` (bool default false);
- `cookie_events`: `id` (bigserial/identity PK), `occurred_at_utc` (timestamptz), `provider` (nullable), `source`, `action`, `outcome`, `level`, `message` (text), `duration_ms`, `revision`; индексы по `occurred_at_utc DESC` и `provider`;
- `cookie_probe_targets`: `provider` varchar(32) + `target` varchar(1024) (составной PK), `failure_count`, `first_failed_at_utc`, `last_failed_at_utc`, `last_checked_at_utc` (nullable), `last_checked_outcome` varchar(32) (nullable), `last_checked_message` text (nullable, только классифицированное санитизированное сообщение); индекс по (`provider`, `last_checked_at_utc`);
- `cookie_userscript_state`: `provider` (PK), `last_seen_at_utc`, `last_seen_kind`, `loader_version`, `script_revision`, `last_client_log_at_utc`, `last_client_log_level`, `last_client_log_action`, `last_client_log_message`, `last_sync_at_utc`, `last_sync_outcome`, `last_sync_message`, `last_sync_cookie_count`, `last_sync_domains`, `last_sync_revision`, `last_sync_compared_jar_revision`, `last_sync_matches_jar`, `capabilities` (text, отфильтрованные права через перевод строки), `capabilities_updated_at_utc`, `sync_requested_at_utc`, `ping_requested_at_utc`;
- `cookie_probe_state`: `provider` (PK), `probed_at_utc`, `source`, `scope` (`candidate`/`active`), `outcome`, `stage` (nullable), `failed_target` varchar(1024) (nullable, сырой URL хранится только на сервере и наружу не отдаётся), `message` (nullable).

Userscript state обновляется атомарными upsert-методами: heartbeat/client-log/command/sync/version заменяют только свои колонки и не затирают соседние. Upsert-ы монотонны по времени: более старые heartbeat/client-log/sync/version и результаты проверки canary-целей не перезаписывают более новые (равное время допускает обновление); sync-заголовки версии также обновляют `last_seen_at_utc` без потери `last_seen_kind`. Heartbeat сохраняет `capabilities` и обновляет `capabilities_updated_at_utc` при любом переданном списке, в том числе пустом `[]` (это значит «права переданы, ни одно не доступно»); только `capabilities=null` не затирает ранее сохранённые права. Запросы `sync-request`/`ping` не откатывают уже установленное более позднее время. Повторное падение canary-цели инкрементирует `failure_count` атомарно и сохраняет максимум `last_failed_at_utc`, лимит 100 целей на провайдера и вытеснение старейших. Открытого чтения cookies нет. Миграции `AddCookiesUserscriptAndEvents`, `AddCookieProbeTargets`, `AddCookieHealthState` и `AddUserscriptCommandChannel` применяются ленивым `YouTubeCookiesMigrationRunner` при первом успешном обращении к БД; старт сервиса не блокируется недоступной БД. Встроенное тело скрипта в БД не заводится — оно возвращается как ревизия 0 до первого сохранения.

Шифрование — ASP.NET Data Protection с application name `MARS.YouTube` и отдельным purpose для каждого провайдера. Ключи лежат в постоянном volume `youtube-dataprotection` (`DataProtection__KeysPath=/app/dataprotection-keys`). При потере/повреждении/ротации ключей расшифровка возвращает `null`: cookies помечаются `unavailable`, активный файл пересобирается без них, сервис не падает, UI предлагает загрузить cookies заново.

Расшифрованный текст существует только в tmpfs `/run/cookies` (mount `tmpfs` в `docker-compose.yml`). Сервис создаёт приватный каталог `/run/cookies/private` с правами `0700`, пишет файлы с правами `0600` (на Unix; yt-dlp пересохраняет `--cookies` файл при завершении), активный файл обновляется атомарно через временный файл + rename. Замены и удаление сериализуются по провайдеру, обновление общего файла — отдельной блокировкой; ревизия строки и оптимистичная блокировка защищают от перемешивания при параллельных изменениях.

## Runtime и fallback

Перед каждым вызовом yt-dlp сервис неблокирующе выбирает источник из снимка в памяти:

1. есть managed-строки и активный общий файл готов — используется он (managed всегда главнее env; env-файл в managed-jar не подмешивается);
2. есть managed-строки, но ни одну не удалось расшифровать — `unavailable`, cookies не передаются;
3. managed-строк нет и задан `YouTube__CookiesFile` — используется env-файл;
4. иначе cookies не передаются.

Новый активный файл применяется к следующему вызову yt-dlp без рестарта; уже запущенный процесс продолжает работать со своим дескриптором. Удаление провайдера удаляет только его managed-строку, пересобирает общий файл и при отсутствии оставшихся managed-строк возвращает env-fallback.

БД не является жёсткой зависимостью запуска: миграции и загрузка managed-строк выполняются фоновым воркером с ограниченным retry/cooldown, а не блокируют `app.Run()`. Пока БД недоступна, сервис работает без managed-cookies (или на env-fallback), `databaseAvailable=false` и безопасное `databaseMessage`; после восстановления БД строки загружаются и активный файл пересобирается без рестарта. Обычные вызовы yt-dlp при известной недоступной БД в БД не ходят.

## Миграция существующего стенда и откат

`infrastructure/db-init/01-databases.sh` идемпотентен и запускается сервисом `db-init` при каждом `up`, поэтому на существующем томе postgres роль и база `mars_youtube` создадутся без ручного вмешательства. В `.env.production` нужно задать `MARS_YOUTUBE_PASSWORD`; dev-шаблон содержит локальное значение для стенда. Миграции EF `AddCookiesUserscriptAndEvents`, `AddCookieProbeTargets`, `AddCookieHealthState` и `AddUserscriptCommandChannel` применяются лениво при первом успешном подключении к БД cookies; миграция `AddCookieHealthState` идёт отдельной ревизией после `AddCookieProbeTargets`, а `AddUserscriptCommandChannel` добавляет колонки прав и запросов в `cookie_userscript_state`, не меняя остальные таблицы.

Новые таблицы `userscript_revisions`, `cookie_events`, `cookie_probe_targets`, `cookie_userscript_state`, `cookie_probe_state` не хранят значений cookies/секретов. `GET /api/YouTube/cookies/health` защищён существующим catch-all маршрутом Gateway `/api/YouTube/cookies/{**remainder}`, отдельный маршрут не требовался; публичный heartbeat открыт отдельным маршрутом `youtube-cookies-heartbeat` без `ServiceApiKey`, а `sync-request`/`ping` идут через защищённый catch-all. Откат: можно удалить managed-cookies через `DELETE`, остановить/убрать новые открытые и защищённые маршруты Gateway и `Telegram__LogChatIds__0` в compose, а при необходимости откатить миграцию `AddUserscriptCommandChannel` (удалить четыре новые колонки `cookie_userscript_state`) или `AddCookieHealthState` (удалить `cookie_userscript_state`, `cookie_probe_state` и две новые колонки `cookie_probe_targets`) или предыдущие миграции — активный env-fallback `YouTube__CookiesFile` продолжает работать независимо. При откате только фронтенда защищённые endpoints и Gateway-маршруты управления остаются совместимыми.

## Проверка

```bash
dotnet test tests/MARS.YouTube.Tests/MARS.YouTube.Tests.csproj -c Release
dotnet test tests/MARS.YouTube.Integration.Tests/MARS.YouTube.Integration.Tests.csproj -c Release -- --filter-class "*ManagedCookiesIntegrationTests*" --filter-class "*MediaCookiesIntegrationTests*"
dotnet test tests/MARS.Gateway.Tests/MARS.Gateway.Tests.csproj -c Release
```

Unit-покрытие здоровья и состояния: `CookieHealthServiceTests` (все вердикты, приоритеты, пороги, capabilities, pending-флаги, failed sync vs новый upload/verify, env-fallback, DB unavailable, сортировка/лимит треков), `CookieProbeTargetFormatterTests`, сценарии состояния в `ManagedCookiesServiceTests` (probe/sync state, best-effort), `CookieLogsServiceTests` (heartbeat без события, heartbeat с правами/pending, admin-команды), `YtDlpCookieProbeTests` (стадии/запись целей), `PostgresCookieStateStoresTests` (миграция и атомарные upsert, права/запросы), `UserscriptTemplateTests` (заголовки, вшивание тела в статическую обёртку и fallback, heartbeat/троттлинг focus, команда heartbeat и capabilities), `YouTubeCookiesControllerTests`/`YouTubeCookiesPublicControllerTests` (health, заголовки sync, heartbeat/sync-request/ping, полный userscript и fallback на встроенную ревизию). Интеграционные сценарии — `MediaCookiesIntegrationTests.HealthEndpointReportsVerdictsSyncHeadersHeartbeatAndProbeState` и `UserscriptHeartbeatAndAdminCommandsDriveCapabilitiesAndPendingFlags`.
