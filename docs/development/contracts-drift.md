# Дрейф OpenAPI-контрактов и API MARS.ClientUi

Офлайн-экспорт OpenAPI всех сервисов MARS, сборка merged-схем и генерация TypeScript-слоя `src/shared/api` с проверкой, что закоммиченные контракты не разошлись с кодом. Источник истины — `SwaggerSchemaExporter` и `UseMarsDefaults` в `src/MARS.Platform/MARS.Platform.Infrastructure.Hosting`, `src/MARS.ClientUi/scripts/contracts.js`, `src/MARS.ClientUi/scripts/build-api.js`, скрипты `scripts/*/generate-contracts.*` и `scripts/*/check-contracts.*`, а также job `api-contracts` в `.github/workflows/ci.yml`.

## Зачем

Закоммиченные в `src/MARS.ClientUi/api/` merged-схемы (`swagger_api.json`, `swagger_hubs.json`, снимки Alerts) и сгенерированный `src/MARS.ClientUi/src/shared/api` раньше обновлялись только вручную через живой Gateway. Изменение контроллера, хаба или DTO в сервисе не ломало CI: устаревшие схемы и типы оставались в репозитории, а расхождение всплывало позже у фронтенда или на стенде.

Теперь те же артефакты собираются офлайн из исходников и сверяются с репозиторием. Дрейф ловится до мержа, без запуска сервисов, БД, RabbitMQ и Docker.

## Офлайн-экспорт `--generate-api`

`UseMarsDefaults` в `WebApplicationExtensions` до запуска инфраструктуры и миграций вызывает `SwaggerSchemaExporter.TryRunAsync` с аргументами процесса. Если передан флаг `--generate-api <каталог>`, сервис:

- не запускает Kestrel, не требует PostgreSQL, RabbitMQ и не применяет миграции;
- пишет в каталог `swagger_v1.json` (документ `v1`);
- дополнительно пишет `swagger_hubs.json`, если в сервисе зарегистрирован документ `hubs`;
- завершается кодом `0` при успехе и `1` при ошибке (например, каталог не указан после флага или путь невалиден).

Общий вызов экспорта с завершением процесса вынесен в `SwaggerSchemaExporter.ExitIfRequested`. Его вызывают `UseMarsDefaults` и `MediaStorage.Host/Program.cs` до проверки `MediaGitInitializer`: поэтому `--generate-api` для MediaStorage не требует смонтированной Git-рабочей копии медиа, переменных `ASPNETCORE_WEBROOT`/`MediaGit__*` и не трогает БД.

Файлы — JSON OpenAPI 3 в UTF-8 без BOM. Без флага поведение запуска сервиса не меняется.

## Как работает харнесс

`src/MARS.ClientUi/scripts/contracts.js` содержит список `SERVICES` из 14 host-проектов: TwitchCore, WaifuGacha, Shikimori, Settings, Telegram, Discord, Commands, SoundRequest, TTS, OBS, Alerts, Scoreboard, MediaStorage, Admin. Для каждого сервиса харнесс:

1. собирает проект в `Release` (`dotnet build`), затем запускает `dotnet run --no-build --no-launch-profile -- --generate-api <временный каталог>`;
2. проверяет, что создан `swagger_v1.json`, и читает `swagger_hubs.json`, если он есть.

Перед слиянием имена схем нормализуются. Swashbuckle называет первый дженерик `OperationResult<T>` в каждом сервисе коротким именем (`OperationResult`, `DiscordOperationResult` и т.п.), и при слиянии разные типы полезной нагрузки столкнулись бы. `normalizeServiceSchemaNames` даёт таким конвертам уникальные имена вида `<Сервис>_<Тип>OperationResult` и обновляет ссылки `$ref`.

Слияние (`mergeSpecs`) идёт в порядке `SERVICES`: при совпадении пути или имени схемы побеждает первый сервис. Результат — `swagger_api.json` и `swagger_hubs.json` с `servers[0].url = http://localhost:9155`. Снимки `swagger_alerts_v1.json` и `swagger_alerts_hubs.json` копируются из сырого экспорта сервиса Alerts без изменений.

Затем `build-api.js` перегенерирует `src/shared/api`: каталоги `types/`, `http-clients/`, `signalr-clients/` и файлы `api-config.ts`, `index.ts`. Генератор очищает только сгенерированные файлы и сохраняет поддерживаемые вручную `types/README.md`, `http-clients/README.md`, `http-clients/httpClients.test.ts`. Каталоги `manual/`, `realtime/`, `tests/` и ручные файлы рядом с генерируемыми не удаляются и не сравниваются. Для форматирования вызывается локальный `yarn prettier`, поэтому нужны установленные зависимости `MARS.ClientUi` (в частности `swagger-typescript-api`); ошибка Prettier завершает генерацию с ненулевым кодом.

Чистые функции харнесса (`mergeSpecs`, `normalizeServiceSchemaNames`, нормализация CRLF/LF, сбор списка дрейфа и сохранение ручных файлов) покрыты встроенными тестами `node --test` в `src/MARS.ClientUi/scripts/contracts.test.mjs`; они запускаются командой `yarn test:contracts` и не требуют Docker и сервисов.

`check` выполняет всё это во временном каталоге и сравнивает с репозиторием:

- четыре файла `src/MARS.ClientUi/api/swagger_*.json`;
- полный набор сгенерированных файлов и каталогов `src/shared/api` — содержимое и наличие/отсутствие файлов.

CRLF и LF перед сравнением нормализуются, поэтому переносы строк дрейфом не считаются. При расхождении печатается список файлов и подсказка запустить `generate-contracts`, код выхода — `1`. При отсутствии расхождений код выхода — `0`.

`generate` пишет api-снимки в целевой каталог (по умолчанию `src/MARS.ClientUi/api`, переопределяется `-Output`/`--output`) и перегенерирует `src/shared/api` на месте.

## Команды

Windows (PowerShell 5.1):

```powershell
# перегенерировать снимки контрактов и src/shared/api
.\scripts\windows\generate-contracts.ps1

# записать api-снимки в другой каталог
.\scripts\windows\generate-contracts.ps1 -Output C:\tmp\contracts

# проверить актуальность (то же делает verify)
.\scripts\windows\check-contracts.ps1
```

Unix (bash):

```bash
# перегенерировать снимки контрактов и src/shared/api
./scripts/unix/generate-contracts.sh

# записать api-снимки в другой каталог
./scripts/unix/generate-contracts.sh --output /tmp/contracts

# проверить актуальность (то же делает verify)
./scripts/unix/check-contracts.sh
```

Обе обёртки — тонкие: они проверяют наличие `node` и `dotnet` и вызывают `node src/MARS.ClientUi/scripts/contracts.js` с действием `generate` или `check`. Локально перед запуском должны быть установлены `.NET SDK` из `global.json` и зависимости `MARS.ClientUi` (`yarn install --immutable`).

## CI и verify

В `.github/workflows/ci.yml` добавлен отдельный job `api-contracts` на `ubuntu-latest` с `timeout-minutes: 30`. Он ставит .NET по `global.json` с кэшем NuGet, Node 24, включает corepack, ставит зависимости `src/MARS.ClientUi` через `yarn install --immutable`, запускает `yarn test:contracts` и затем `bash scripts/unix/check-contracts.sh`. Docker, PostgreSQL, RabbitMQ и живые сервисы не нужны: экспорт идёт через `--generate-api`, сравнение — по файлам репозитория.

Job включён в `needs` задачи `ci-summary`; её результат передаётся в `.github/scripts/ci-summary.py` аргументом `--api-contracts-result` и отображается строкой `API contracts`. Падение `api-contracts` делает общий итог сводки `FAILED`.

Локальный гейт `scripts/windows/verify.ps1` и `scripts/unix/verify.sh` вызывает `check-contracts` после сборки `Release` и до тестов; при расхождении гейт останавливается и предлагает запустить `generate-contracts`.

## Диагностика при расхождении

1. Посмотреть список файлов в выводе `check-contracts`: это либо `src/MARS.ClientUi/api/swagger_*.json`, либо файлы `src/shared/api`.
2. Запустить `generate-contracts` на своей платформе.
3. Проверить `git diff`: ожидаемы только изменения контрактов и сгенерированного API, соответствующие правке сервиса.
4. Закоммитить изменения `src/MARS.ClientUi/api/` и `src/MARS.ClientUi/src/shared/api` вместе с исходным изменением.

Сгенерированные файлы (`swagger_*.json`, `types/`, `http-clients/`, `signalr-clients/`, `api-config.ts`, `index.ts`) руками не правятся: при следующем `check` или `generate` правка будет перезаписана. Ручные файлы (`manual/`, `realtime/`, README и `httpClients.test.ts` в генерируемых каталогах) генератор не трогает.

Живой `src/MARS.ClientUi/scripts/fetch-swagger-specs.js` (`yarn fetch:specs`) остаётся ручным инструментом для получения merged-схем через запущенный Gateway. Он не нормализует коллизии `OperationResult`, не обновляет снимки Alerts и не участвует в `check-contracts`, поэтому основным путём обновления контрактов не является.

## Ограничения

- Проверяются только сервисы из списка `SERVICES` в `contracts.js`. Новый сервис или host-проект с API/хабами нужно добавить туда же (и в маршруты Gateway), иначе его контракт не попадёт в merged-схемы и проверку.
- `--generate-api` работает только у сервисов, подключающих `SwaggerSchemaExporter`: обычно это `UseMarsDefaults`, а MediaStorage вызывает общий helper до `MediaGitInitializer`. Сервис без экспорта нужно подключать отдельно.
- Правило слияния «первый победил» сохраняется для всех совпадающих путей и схем, кроме нормализованных конвертов `OperationResult`; семантический конфликт одинаковых имён между сервисами харнесс не диагностирует.
- `check-contracts` проверяет только контрактный слой. Совместимость сгенерированных типов с кодом приложения проверяют `tsc` и тесты `MARS.ClientUi` в задаче `frontend`.
- Ручные файлы `src/shared/api` (`manual/`, `realtime/`, тесты, README) в сравнение не входят.
- Для запуска нужны .NET SDK из `global.json`, Node.js, `yarn`/corepack и установленные зависимости `MARS.ClientUi` (включая `swagger-typescript-api` и `prettier`).
