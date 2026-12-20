# Управляемые cookies YouTube и Яндекс.Музыки

Как `MARS.YouTube` принимает, проверяет, шифрует и активирует Netscape-файлы cookies для yt-dlp. Источник истины — код `src/MARS.YouTube`, `docker-compose.yml`, `.env.*.example` и тесты `tests/MARS.YouTube.Tests`, `tests/MARS.YouTube.Integration.Tests`.

## Назначение и границы

В Control Room cookies загружаются отдельно для двух провайдеров: `youtube` (YouTube) и `yandex-music` (Яндекс.Музыка). Файл каждого провайдера хранится отдельно в зашифрованном виде в собственной БД `mars_youtube` сервиса `MARS.YouTube`. yt-dlp принимает один `--cookies`, поэтому сервис собирает один общий активный Netscape-файл из сохранённых провайдерских jar-ов в tmpfs.

Содержимое cookies не возвращается API, не пишется в логи, бизнес-активности, БД, образ или постоянный диск. Наружу доступны только метаданные: количество cookies, домены, ревизия, время и результат проверки.

## REST API

Все методы требуют заголовок `X-Api-Key` (или `Api-Key`) с `ServiceAuth:ApiKey`. Через Gateway доступны только узкие маршруты `/api/YouTube/cookies` и `/api/YouTube/cookies/{**remainder}` с политикой `ServiceApiKey`; общего маршрута `/api/YouTube` нет. Gateway проверяет ключ и проксирует заголовок в `MARS.YouTube`, где контроллер повторно проверяет ту же политику.

| Метод | Путь | Назначение |
|---|---|---|
| `GET` | `/api/YouTube/cookies` | Статус обоих провайдеров, доступность БД и резервного файла |
| `PUT` | `/api/YouTube/cookies/{provider}` | Загрузка/замена multipart-файла; поле файла — `file` |
| `DELETE` | `/api/YouTube/cookies/{provider}` | Удаление managed-cookies провайдера и возврат к env-fallback |
| `POST` | `/api/YouTube/cookies/{provider}/verify` | Живая перепроверка активных cookies без удаления/отключения |

`provider`: `youtube` или `yandex-music`. Неизвестный провайдер — `400 application/problem+json`. Максимальный размер файла — 256 КБ, запроса — 512 КБ.

Все ответы обёрнуты в `OperationResult<T>` (`success`, `result`, `errorMessage`, `statusCode`). При бизнес-отказе HTTP остаётся `200`, `success=false`, а `result` всё равно содержит актуальный статус.

`GET /api/YouTube/cookies` -> `CookieManagementStatusDto`:

```json
{
  "success": true,
  "result": {
    "providers": [
      {
        "provider": "youtube",
        "configured": true,
        "active": true,
        "source": "managed",
        "updatedAt": "2026-02-01T12:00:00+00:00",
        "verifiedAt": "2026-02-01T12:00:00+00:00",
        "verificationStatus": "verified",
        "verificationMessage": "Cookies проверены через yt-dlp.",
        "cookieCount": 12,
        "domains": ["google.com", "youtube.com"],
        "revision": 1,
        "environmentFallbackConfigured": true
      },
      {
        "provider": "yandex-music",
        "configured": false,
        "active": false,
        "source": "none",
        "updatedAt": null,
        "verifiedAt": null,
        "verificationStatus": "never",
        "verificationMessage": null,
        "cookieCount": 0,
        "domains": [],
        "revision": 0,
        "environmentFallbackConfigured": true
      }
    ],
    "databaseAvailable": true,
    "databaseMessage": null
  },
  "errorMessage": null,
  "statusCode": "OK"
}
```

Семантика полей провайдера:

- `configured` — для провайдера есть сохранённая managed-строка в БД (включая случай, когда её не удалось расшифровать).
- `active` — cookies реально попадут в следующий вызов yt-dlp: активный managed-jar или действующий env-fallback.
- `source`:
  - `managed` — используется общий managed-файл, включающий этот провайдер;
  - `environment` — managed-строк нет, действует `YouTube__CookiesFile`;
  - `none` — активных cookies для провайдера нет (например, managed есть у другого провайдера, а этот в общий файл не входит);
  - `unavailable` — managed-строка есть, но не расшифровывается текущими ключами Data Protection.
- `verificationStatus`: `never`, `verified`, `rejected`, `unavailable`. `verifiedAt` — время последней успешной проверки; ошибка перепроверки его не перезаписывает.
- `revision` — монотонная версия строки (увеличивается при замене и обновлении метаданных проверки).
- `domains` — до 50 уникальных доменов без ведущей точки; имён и значений cookies нет.
- `environmentFallbackConfigured` — задан ли `YouTube__CookiesFile`.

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

- загрузка: `saved`, `invalid`, `rejected`, `verification-unavailable`, `storage-unavailable`;
- удаление: `deleted`, `conflict`, `storage-unavailable`;
- перепроверка: `verified`, `rejected`, `verification-unavailable`, `not-configured`, `unavailable`, `conflict`, `storage-unavailable`.

`invalid` означает структурную ошибку/нет подходящих cookies; `rejected` — yt-dlp определённо отклонил cookies; `verification-unavailable` — проверку не удалось выполнить (таймаут, нет бинарника, сеть/прокси), поэтому cookies не сохранены. `succeeded=true` только для `saved`, `deleted`, `verified`.

## Формат и фильтрация Netscape cookies.txt

Принимается только Netscape cookies.txt в UTF-8. Поддерживаются CRLF/LF, BOM, пустые строки, комментарии `#`, строки `#HttpOnly_` (префикс сохраняется). Каждая cookie-строка обязана содержать ровно 7 tab-полей: домен, флаг домена (`TRUE`/`FALSE`), путь, secure (`TRUE`/`FALSE`), неотрицательный Unix-срок, непустое имя, значение. Матчинг только по полному tab-разделителю; malformed-строка отклоняет весь файл с номером строки без эха содержимого.

Ограничения: файл до 256 КБ, до 5000 строк, до 2000 подходящих cookies, до 50 доменов в сводке.

Фильтр allowlist (домен равен или поддомен):

- `youtube`: `youtube.com`, `google.com`, `googlevideo.com`;
- `yandex-music`: `yandex.ru`, `yandex.com`, `yandex.net`, `yandex.kz`, `yandex.by`, `yandex.ua`.

Чужие браузерные cookies отбрасываются. Если после фильтра не осталось ни одной cookie, загрузка отклоняется. Дубликаты по нормализованному `domain/path/name` схлопываются, побеждает последняя строка. Нормализованный jar провайдера шифруется и хранится отдельно; общий активный файл объединяет строки провайдеров.

## Строгая живая проверка

Перед сохранением выполняется структурный разбор, затем реальный запуск yt-dlp с кандидатом cookies через те же прокси, PO token и плагины, что в production. Медиа не скачивается: используется только метаданные/симуляция (`--dump-single-json --no-playlist --skip-download`). Кандидат пишется только в приватный временный каталог внутри tmpfs (`/run/cookies/private/probe-*`, права владельца) и удаляется в `finally`.

Эталонные URL задаются в `YouTube:CookieProbeYouTubeUrl` и `YouTube:CookieProbeYandexMusicUrl` (`appsettings.json`). Для YouTube требуется успешное извлечение метаданных публичного видео без bot-check/auth-ошибки. Для Яндекс.Музыки трек должен быть доступен полностью: `smart_preview` в stderr или preview-формат в JSON считаются отказом.

Проверка ограничена по времени (`YouTube:CookieProbeTimeoutSeconds`) и параллелизму (`YouTube:CookieProbeMaxConcurrency`). Определённый отказ авторизации/cookies (`rejected`) и инфраструктурная недоступность (`verification-unavailable`) различаются в ответе, но gate строгий: без успешной живой проверки cookies не сохраняются.

`POST .../verify` перепроверяет активные cookies (managed или env) и обновляет только метаданные проверки managed-строки. Он никогда не удаляет и не отключает cookies; провайдер остаётся активным с предупреждением.

## Хранение и безопасность

БД `mars_youtube`, роль `mars_youtube`, строка подключения `ConnectionStrings:YouTubeCookiesDb`, пароль `MARS_YOUTUBE_PASSWORD` (см. `infrastructure/db-init/01-databases.sh`, compose и шаблоны env). Схема `youtube`, таблица `youtube.cookie_jars`: одна строка на провайдера с `Provider` (PK), `ProtectedPayload` (шифротекст Data Protection), `Revision` (concurrency token), `CookieCount`, `DomainsSummary`, `UpdatedAtUtc`, `VerifiedAtUtc`, `VerificationStatus`, `VerificationMessage`. Открытого содержимого cookies и endpoint'а чтения нет.

Шифрование — ASP.NET Data Protection с application name `MARS.YouTube` и отдельным purpose для каждого провайдера. Ключи лежат в постоянном volume `youtube-dataprotection` (`DataProtection__KeysPath=/app/dataprotection-keys`). При потере/повреждении/ротации ключей расшифровка возвращает `null`: cookies помечаются `unavailable`, активный файл пересобирается без них, сервис не падает, UI предлагает загрузить cookies заново.

Расшифрованный текст существует только в tmpfs `/run/cookies` (mount `tmpfs` в `docker-compose.yml`). Сервис создаёт приватный каталог `/run/cookies/private` с правами `0700`, пишет файлы с правами `0400`/`0600` (на Unix), активный файл обновляется атомарно через временный файл + rename. Замены и удаление сериализуются по провайдеру, обновление общего файла — отдельной блокировкой; ревизия строки и оптимистичная блокировка защищают от перемешивания при параллельных изменениях.

## Runtime и fallback

Перед каждым вызовом yt-dlp сервис неблокирующе выбирает источник из снимка в памяти:

1. есть managed-строки и активный общий файл готов — используется он (managed всегда главнее env; env-файл в managed-jar не подмешивается);
2. есть managed-строки, но ни одну не удалось расшифровать — `unavailable`, cookies не передаются;
3. managed-строк нет и задан `YouTube__CookiesFile` — используется env-файл;
4. иначе cookies не передаются.

Новый активный файл применяется к следующему вызову yt-dlp без рестарта; уже запущенный процесс продолжает работать со своим дескриптором. Удаление провайдера удаляет только его managed-строку, пересобирает общий файл и при отсутствии оставшихся managed-строк возвращает env-fallback.

БД не является жёсткой зависимостью запуска: миграции и загрузка managed-строк выполняются фоновым воркером с ограниченным retry/cooldown, а не блокируют `app.Run()`. Пока БД недоступна, сервис работает без managed-cookies (или на env-fallback), `databaseAvailable=false` и безопасное `databaseMessage`; после восстановления БД строки загружаются и активный файл пересобирается без рестарта. Обычные вызовы yt-dlp при известной недоступной БД в БД не ходят.

## Миграция существующего стенда и откат

`infrastructure/db-init/01-databases.sh` идемпотентен и запускается сервисом `db-init` при каждом `up`, поэтому на существующем томе postgres роль и база `mars_youtube` создадутся без ручного вмешательства. В `.env.production` нужно задать `MARS_YOUTUBE_PASSWORD`; dev-шаблон содержит локальное значение для стенда. Миграция EF применяется лениво при первом успешном подключении к БД cookies.

Откат: можно удалить managed-cookies через `DELETE` (сервис вернётся к `YouTube__CookiesFile` или к работе без cookies), остановить/убрать новые маршруты и volume. Таблица `youtube.cookie_jars` содержит только шифротекст; после удаления volume ключей старые строки не расшифровать, их можно удалить. Ручной env-fallback `YouTube__CookiesFile` продолжает работать независимо.

## Проверка

```bash
dotnet test tests/MARS.YouTube.Tests/MARS.YouTube.Tests.csproj -c Release
dotnet test tests/MARS.YouTube.Integration.Tests/MARS.YouTube.Integration.Tests.csproj -c Release -- --filter-class "*ManagedCookiesIntegrationTests*"
dotnet test tests/MARS.Gateway.Tests/MARS.Gateway.Tests.csproj -c Release
```
