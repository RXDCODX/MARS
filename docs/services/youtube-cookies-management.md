# Управляемые cookies YouTube и Яндекс.Музыки

Как `MARS.YouTube` принимает, проверяет, шифрует и активирует Netscape-файлы cookies для yt-dlp, а также как работает редактируемый userscript синхронизации cookies из браузера. Источник истины — код `src/MARS.YouTube`, `src/MARS.Gateway/appsettings.json`, `docker-compose.yml`, `.env.*.example` и тесты `tests/MARS.YouTube.Tests`, `tests/MARS.YouTube.Integration.Tests`, `tests/MARS.Gateway.Tests`.

## Назначение и границы

В Control Room cookies загружаются отдельно для двух провайдеров: `youtube` (YouTube) и `yandex-music` (Яндекс.Музыка). Файл каждого провайдера хранится отдельно в зашифрованном виде в собственной БД `mars_youtube` сервиса `MARS.YouTube`. yt-dlp принимает один `--cookies`, поэтому сервис собирает один общий активный Netscape-файл из сохранённых провайдерских jar-ов в tmpfs.

Содержимое cookies не возвращается API управления, не пишется в логи, бизнес-активности, БД, образ или постоянный диск. Наружу доступны только метаданные: количество cookies, домены, ревизия, время и результат проверки. Исключение — открытый runtime редактируемого userscript (`userscript-runtime`), который отдаёт JS-код скрипта, но не cookies.

## REST API: защищённые методы

Все методы ниже требуют заголовок `X-Api-Key` (или `Api-Key`) с `ServiceAuth:ApiKey`. Через Gateway они идут через узкие маршруты `/api/YouTube/cookies` и `/api/YouTube/cookies/{**remainder}` с политикой `ServiceApiKey`; общего маршрута `/api/YouTube` нет. Gateway проверяет ключ и проксирует заголовок в `MARS.YouTube`, где контроллер повторно проверяет ту же политику.

| Метод | Путь | Назначение |
|---|---|---|
| `GET` | `/api/YouTube/cookies` | Статус обоих провайдеров, доступность БД и резервного файла |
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

`provider`: `youtube` или `yandex-music`. Неизвестный провайдер в пути — `400 application/problem+json`. Максимальный размер файла cookies — 256 КБ, запроса — 512 КБ.

Все ответы обёрнуты в `OperationResult<T>` (`success`, `result`, `errorMessage`, `statusCode`). Бизнес-отказы, включая ошибки валидации и недоступность БД для методов управления скриптом/журналом, возвращаются с HTTP `200`, `success=false` и текстом в `errorMessage`; `UploadAsync`/verify дополнительно заполняют `result` актуальным `CookieOperationResultDto`.

### DTO управления

- `CookieUserscriptDocumentDto(revision, content, isBuiltin, isPinned, updatedAtUtc, sizeBytes)` — при пустой таблице возвращается встроенный скрипт с `revision=0`, `isBuiltin=true`, `updatedAtUtc=null`. Для сохранённой ревизии `isBuiltin=false`, `updatedAtUtc` — время создания.
- `CookieUserscriptRevisionDto(revision, isPinned, isActive, sizeBytes, createdAtUtc)` — `isActive` истинно для максимальной ревизии.
- `CookieUserscriptRuntimeDto(revision, content, updatedAtUtc)` — активный runtime для загрузчика.
- `CookieEventDto(id, occurredAtUtc, provider, source, action, outcome, level, message, durationMs, revision)`.
- `CookieUserscriptSaveRequest(content)`, `CookieUserscriptPinRequest(pinned)`, `CookieClientLogRequest(provider, level, action, message)`.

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
| `GET` | `/api/YouTube/cookies/userscript.user.js` | Загрузчик Tampermonkey |
| `GET` | `/api/YouTube/cookies/userscript-runtime` | Активный runtime скрипта (`OperationResult<CookieUserscriptRuntimeDto>`) |
| `POST` | `/api/YouTube/cookies/userscript/client-log` | Клиентский журнал userscript (`CookieClientLogRequest`) |

### Sync

`POST /api/YouTube/cookies/{provider}/sync` принимает только `Content-Type: text/plain` (параметр charset допустим), тело — сырой Netscape cookies.txt, лимит запроса 512 КБ, чтение в сервисе ограничено 256 КБ. Неверный Content-Type — `415 application/problem+json`, неизвестный провайдер — `400 application/problem+json`. Семантика строгой живой проверки та же, что у ручной загрузки: cookies сохраняются только после успешной проверки yt-dlp. Ответ — `OperationResult<CookieOperationResultDto>` с HTTP `200` даже при `success=false`; `result` заполнен исходом (`saved`, `invalid`, `rejected`, `verification-unavailable`, `storage-unavailable` и т. д.). Обрыв или усечение тела запроса (`IOException`/`BadHttpRequestException`) не считается необработанной ошибкой сервера: возвращается fail-envelope с `outcome=invalid` и сообщением «Не удалось прочитать тело запроса.». Тело не логируется и не возвращается.

### Загрузчик `userscript.user.js`

Отдаётся как `application/javascript; charset=utf-8` с `Cache-Control: no-store`. Публичный origin (`baseUrl`) вычисляется из `X-Forwarded-Proto`/`X-Forwarded-Host` (если заданы и валидны) иначе из `Request.Scheme`/`Request.Host`; host санитизируется, некорректные значения игнорируются.

Заголовок Tampermonkey/Violentmonkey содержит:

- `@match`: `https://*.youtube.com/*` (покрывает YouTube и YouTube Music); для доступа `GM_cookie` к cookie-доменам YouTube — `https://*.google.com/*` и `https://*.googlevideo.com/*`; для доступа `GM_cookie` к cookie-доменам Яндекс.Музыки — `https://*.yandex.ru/*`, `https://*.yandex.com/*`, `https://*.yandex.net/*`, `https://*.yandex.kz/*`, `https://*.yandex.by/*`, `https://*.yandex.ua/*` (загрузчик выполняется только при `provider`, то есть на `youtube.com`, `music.yandex.ru` и остальных зеркалах `music.yandex.*`);
- `@grant GM_cookie, GM_xmlhttpRequest, GM_getValue, GM_setValue, GM_notification, GM_registerMenuCommand, unsafeWindow`;
- `@connect <host публичного MARS>`, `@run-at document-idle`, `@updateURL` и `@downloadURL` на `<baseUrl>/api/YouTube/cookies/userscript.user.js`;
- стабильную константу `@version` загрузчика (`1.1.3`).

В Violentmonkey доступ `GM_cookie` к HttpOnly-cookies по умолчанию отключён и требует двух галочек «Allow GM_cookie to access HTTP-only cookies» (рус. «Разрешить GM_cookie доступ к куки только для HTTP»): глобальной в настройках расширения и персональной у скрипта в «Настройках скрипта» формы правки (после включения сохранить скрипт). Иначе `GM_cookie.list` вернёт только обычные cookies, и авторизованные сессии YouTube/Яндекс.Музыки не попадут в sync. В Tampermonkey доступ к HttpOnly-cookies открывается вместе с `@grant GM_cookie`.

Загрузчик определяет провайдера по hostname (`youtube` для YouTube-доменов, `yandex-music` для зеркал Яндекса) и игнорирует неизвестные хосты. Проверяет доступность `GM_cookie`; при отсутствии/запрете отправляет client-log (если возможно), показывает `GM_notification` и не запускает редактируемый скрипт. Затем запрашивает `GET <baseUrl>/api/YouTube/cookies/userscript-runtime` через `GM_xmlhttpRequest`, кэширует последний успешный `{revision, content}` в `GM_setValue`, при сетевой/5xx/не-success ошибке использует кэш, а без кэша пишет лог и останавливается.

Редактируемый скрипт исполняется через `new Function` с параметрами ровно в порядке: `GM_cookie`, `GM_xmlhttpRequest`, `GM_getValue`, `GM_setValue`, `GM_notification`, `GM_registerMenuCommand`, `baseUrl`, `loaderVersion`, `scriptRevision`, `provider`, `hostname`, `providerRoots`, `reportClientLog`, и исходником тела последним аргументом. Для страниц с Trusted Types CSP (YouTube) исходник оборачивается в TrustedScript через `trustedTypes.createPolicy`/`createScript` (с fallback на `unsafeWindow.trustedTypes`, `eval`-обёртку и page-world `unsafeWindow.eval`, если `new Function` недоступен); в сообщение `runtime-exec-failed` добавляется стадия сбоя и краткая диагностика Trusted Types без значений cookies. `providerRoots` — объект `{ "youtube": ["youtube.com","google.com","googlevideo.com"], "yandex-music": ["yandex.ru","yandex.com","yandex.net","yandex.kz","yandex.by","yandex.ua"] }`. Ошибки компиляции/исполнения перехватываются, отправляются как `runtime-exec-failed` с санитизированным/обрезанным сообщением (без значений cookies) и показываются через `GM_notification`. Изменения скрипта применяются со следующей загрузки страницы, так как runtime запрашивается на каждой загрузке.

### Встроенный редактируемый скрипт и автосинхронизация

Встроенное тело (константа `UserscriptTemplate.DefaultBody`) читает cookies текущего провайдера через `GM_cookie.list` по allowlist-доменам из `providerRoots[provider]`, собирает валидный Netscape cookies.txt (7 tab-полей, `#HttpOnly_` для `httpOnly`, `TRUE`/`FALSE` для `hostOnly`, путь, `secure`, `floor(expirationDate)` или `0`, фильтр некорректных имён/значений/control-символов, дедупликация, заголовок `# Netscape HTTP Cookie File`) и отправляет его `POST <baseUrl>/api/YouTube/cookies/{provider}/sync` с `Content-Type: text/plain;charset=utf-8`.

Проверка выполняется при загрузке страницы, по событию `focus` и каждые 60 секунд; одновременно допускается только один цикл. Таймаут `postSync` — 120 000 мс (проверка cookies теперь включает canary-прогоны). Перед отправкой считается простой hash Netscape-текста и сравнивается с последним отправленным hash в `GM_getValue/GM_setValue`; неизменившийся снимок после `rejected`/`verification-unavailable` не отправляется повторно до ручной команды меню `Синхронизировать cookies MARS`, которая форсирует sync и показывает результат через `GM_notification`. Сетевые ошибки/лимит 429/отсутствие cookies не бросают исключение, а пишутся через `reportClientLog(level, action, message)` в `<baseUrl>/api/YouTube/cookies/userscript/client-log`; значения cookies не логируются и не показываются.

### Runtime и client-log

`GET /api/YouTube/cookies/userscript-runtime` возвращает `OperationResult<CookieUserscriptRuntimeDto>`; при пустой таблице — встроенный скрипт ревизии 0, при ошибке БД — fail-envelope (загрузчик переходит на кэш).

`POST /api/YouTube/cookies/userscript/client-log` — JSON `CookieClientLogRequest`, лимит запроса 8 КБ. `provider` — `null` или известный slug; `level` — `info|warning|error`; `action` соответствует `^[a-z][a-z0-9-]{0,63}$`; `message` непустое, обрезается и очищается от control-символов до ~1000 символов. Исход: `error -> failed`, `warning -> warning`, `info -> recorded`; запись пишется в `cookie_events` с `source=client`. Невалидный запрос возвращает fail-envelope `OperationResult`. Успешный ответ — `OperationResult.Ok()` (`{ "success": true }`).

### Rate limiting

Открытые `sync` и `client-log` защищены встроенным ASP.NET Core rate limiter: фиксированное окно, партиция по первому IP из `X-Forwarded-For` (если есть) иначе по remote IP. Значения по умолчанию: 30/мин для sync и 60/мин для client-log (окно 60 с); настраиваются секцией `CookieRateLimiting` (`SyncPermitLimit`, `ClientLogPermitLimit`, `WindowSeconds`). При превышении — `429 application/problem+json`. В интеграционных тестах лимиты поднимаются явно; отдельный тест проверяет 429. Это базовая защита от случайного/простого флуда, а не строгая аутентификация: при прямом доступе к сервису в обход Gateway заголовок `X-Forwarded-For` можно подделать, поэтому наружу должен быть открыт только Gateway.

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

После успешного эталона проба прогоняет до 3 canary-целей провайдера ротацией по `last_checked_at` (сначала никогда не проверенные, затем самые давние). Canary-цель — запомненный реальный трек, на котором вызов yt-dlp упал с ошибкой cookies; их ведёт `YtDlpRunner` через `CookieProbeTargetRecorder` (оба провайдера, только при активных cookies: расшифрованная managed-строка с готовым активным файлом или env-fallback). Повторное падение того же URL обновляет `failure_count`/`last_failed_at_utc` без дубля; хранится до 100 целей на провайдера, при переполнении вытесняется запись с самым старым `last_failed_at_utc`. Успешная canary и cookie-отказ помечаются `last_checked_at_utc` (отклонённая цель уходит в конец ротации); отказ cookies/preview отклоняет кандидат; недоступное видео/трек удаляется из canary и проверка продолжается; таймаут или инфраструктурная ошибка даёт `verification-unavailable`. `verified` выставляется только если прошли эталон и все выбранные canary. Длинные ошибки пробы обрезаются до начала и конца сообщения через `…`.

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
- `cookie_probe_targets`: `provider` varchar(32) + `target` varchar(1024) (составной PK), `failure_count`, `first_failed_at_utc`, `last_failed_at_utc`, `last_checked_at_utc` (nullable); индекс по (`provider`, `last_checked_at_utc`).

Открытого чтения cookies нет. Миграции `AddCookiesUserscriptAndEvents` и `AddCookieProbeTargets` применяются ленивым `YouTubeCookiesMigrationRunner` при первом успешном обращении к БД; старт сервиса не блокируется недоступной БД. Встроенное тело скрипта в БД не заводится — оно возвращается как ревизия 0 до первого сохранения.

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

`infrastructure/db-init/01-databases.sh` идемпотентен и запускается сервисом `db-init` при каждом `up`, поэтому на существующем томе postgres роль и база `mars_youtube` создадутся без ручного вмешательства. В `.env.production` нужно задать `MARS_YOUTUBE_PASSWORD`; dev-шаблон содержит локальное значение для стенда. Миграции EF `AddCookiesUserscriptAndEvents` и `AddCookieProbeTargets` применяются лениво при первом успешном подключении к БД cookies.

Новые таблицы `userscript_revisions`, `cookie_events` и `cookie_probe_targets` не хранят cookies/секретов. Откат: можно удалить managed-cookies через `DELETE`, остановить/убрать новые открытые и защищённые маршруты Gateway и `Telegram__LogChatIds__0` в compose, а при необходимости откатить миграции (удалив `userscript_revisions`, `cookie_events` и `cookie_probe_targets`) — активный env-fallback `YouTube__CookiesFile` продолжает работать независимо. При откате только фронтенда защищённые endpoints и Gateway-маршруты управления остаются совместимыми.

## Проверка

```bash
dotnet test tests/MARS.YouTube.Tests/MARS.YouTube.Tests.csproj -c Release
dotnet test tests/MARS.YouTube.Integration.Tests/MARS.YouTube.Integration.Tests.csproj -c Release -- --filter-class "*ManagedCookiesIntegrationTests*" --filter-class "*MediaCookiesIntegrationTests*"
dotnet test tests/MARS.Gateway.Tests/MARS.Gateway.Tests.csproj -c Release
```
