# Тестирование и покрытие кода

Как устроены .NET- и клиентские тесты MARS, как их запускать и фильтровать, как измеряется покрытие и как навигационные тесты клиента связаны с `routes.generated.json`. Источник истины: `tests/`, `scripts/windows/`, `scripts/unix/`, `.github/workflows/ci.yml`, `.github/scripts/coverage-local.ps1`, `src/MARS.ClientUi/package.json`, `src/MARS.ClientUi/vitest.config.ts`, `global.json` и `Directory.Packages.props`; порядок работы и TDD — в [`AGENTS.md`](../../AGENTS.md).

## Устройство .NET-тестов

Тестовые проекты лежат в `tests/` и повторяют границы сервисов: `tests/MARS.<Service>.Tests` проверяют модули сервиса, соседние `tests/MARS.<Service>.Integration.Tests` — реальный хост и внешние границы. Общие случаи покрывают `tests/MARS.Shared.Tests` и `tests/MARS.Platform.Tests`. `tests/MARS.TestKit` — библиотека общих фикстур и проверок, а не тестовый проект. В большинстве тестовых проектов сервисов есть smoke-тест, который падает при потере ссылки на проверяемую сборку.

Тест-проекты работают на `xunit.v3` и Microsoft.Testing.Platform: `OutputType=Exe` задан в `.csproj`, а раннер включён в `global.json` (`test.runner`). Новый тестовый проект добавляется в `MARS.slnx` и в матрицу `tests` в `.github/workflows/ci.yml` — иначе он не запускается в CI и расходится с проверкой в `.github/scripts/coverage-local.ps1`. Правила написания тестов и выбора границ заглушек — в skill `backend-test-helpers` и в [Интеграционные тесты сервисов](integration-tests.md).

## Запуск и фильтрация MTP

Полная сборка и тесты проекта:

```bash
dotnet build MARS.slnx -c Release
dotnet test tests/MARS.MediaStorage.Tests/MARS.MediaStorage.Tests.csproj -c Release
```

Опции тест-приложения передаются после разделителя `--`. VSTest-вид `--filter` с MTP молча находит ноль тестов и завершается кодом 8:

```bash
# правильно
dotnet test tests/MARS.Shared.Tests/MARS.Shared.Tests.csproj -c Release -- --filter-class "*HealthCheck*"
dotnet test tests/MARS.Shared.Tests/MARS.Shared.Tests.csproj -c Release -- --filter-method "*Namespace.Class.Method"
dotnet test tests/MARS.Shared.Tests/MARS.Shared.Tests.csproj -c Release -- --filter-namespace "*Media*"
dotnet test tests/MARS.Shared.Tests/MARS.Shared.Tests.csproj -c Release -- --filter-trait "key=value"

# неправильно: ноль тестов, код 8
dotnet test tests/MARS.Shared.Tests/MARS.Shared.Tests.csproj -c Release --filter "*HealthCheck*"
```

Те же фильтры принимают обёртки `scripts/windows/test.ps1` и `scripts/unix/test.sh`; их параметры и остальные команды описаны в [`scripts/README.md`](../../scripts/README.md). Локально проекты запускаются последовательно по умолчанию: параллельный прогон решения с Testcontainers и фоновыми потоками может падать на завершении тестового хоста даже без красных тестов. Синтаксис фильтров и разбор локализованного вывода — в skill [`dotnet-test-run`](../../.opencode/skills/dotnet-test-run/SKILL.md).

## Тесты с PostgreSQL и RabbitMQ

Тесты с базой работают только против настоящего PostgreSQL в Testcontainers: контейнер поднимает сама фикстура, база создаётся на тест, схема берётся из настоящих миграций сервиса. Провайдеры EF `UseInMemoryDatabase` и `UseSqlite` в `tests/` не используются и пакетами не подключаются. То же для брокера: RabbitMQ поднимается в контейнере (`RabbitMqContainerScope`), а не заменяется заглушкой в тестах инфраструктуры.

Основные фикстуры лежат в `tests/MARS.TestKit`:

| Фикстура | Назначение |
|---|---|
| `PostgresTestDbContextFactory<T>` | Своя база на тест и применение реальных миграций сервиса |
| `MarsPostgres` | Общая фабрика контейнеров PostgreSQL для тестов |
| `PostgresContainerScope` | Контейнер PostgreSQL с данными в tmpfs и явным удалением через `Dispose`/`DisposeAsync` |
| `RabbitMqContainerScope` | Контейнер RabbitMQ с явным удалением |
| `HostProcess`, `ServiceHostScenario` | Настоящий host сервиса на loopback-порту для интеграционных тестов |

`PostgresContainerScope` удаляет контейнер сам, не полагаясь на Ryuk: тот остаётся страховкой на случай убитого процесса. Данные postgres смонтированы в tmpfs, поэтому прогон не оставляет висящих томов. Для проверки после прогона:

```bash
docker ps -a --filter "label=org.testcontainers" --format "{{.Names}}\t{{.Status}}"
docker volume ls -f dangling=true -q
```

Docker обязателен локально (Docker Desktop) и доступен на раннере CI. Для всех асинхронных вызовов передавайте `TestContext.Current.CancellationToken`. Готовые фикстуры, фабрики и правила границ заглушек — в skill [`backend-test-helpers`](../../.opencode/skills/backend-test-helpers/SKILL.md); матрица интеграционных тестов и `.env`-блокеры — в [Интеграционные тесты сервисов](integration-tests.md).

## Покрытие .NET

Покрытие собирает `coverlet.MTP`: обычный `coverlet.collector` с Microsoft.Testing.Platform не работает. Пакет `coverlet.MTP` подключён в тестовых проектах, которые измеряются; его отсутствие или несовместимый коллектор дают пустой отчёт. Пример прямого замера одного проекта:

```bash
dotnet test tests/MARS.Shared.Tests/MARS.Shared.Tests.csproj -c Release -- \
  --coverlet --coverlet-output-format cobertura \
  --coverlet-include "[MARS.*]*" --coverlet-exclude "[*.Test*]*" \
  --coverlet-exclude-by-file "**/Migrations/**"
```

Параметр `--coverlet-include "[MARS.*]*"` обязателен: без него инструментируются сторонние сборки, отчёт раздувается, а доля кода репозитория становится нечитаемой. Полный набор фильтров CI (`COVERLET_INCLUDE`, `COVERLET_EXCLUDE`, `COVERLET_EXCLUDE_BY_FILE`, исключение `**/obj/**` и `ExcludeFromCodeCoverage`) задан в `.github/workflows/ci.yml` и повторён в каноническом скрипте покрытия.

Отчёты по проектам нельзя складывать: общие сборки инструментируются в нескольких тестовых проектах и были бы посчитаны многократно. Отчёты сливает ReportGenerator (объединение по покрытым строкам), а порог считает `.github/scripts/coverage-gate.py` по узлам `<methods>` Cobertura, а не по `line-rate`/`branch-rate`. Пустой набор отчётов — ошибка, а не 0%. Порог CI задаётся переменной `COVERAGE_MIN_METHODS` в `.github/workflows/ci.yml` и в задаче `coverage-backend` запускается только после успешных сборки и полной матрицы тестов. Правила и известные ловушки покрытия — в skill [`mars-coverage`](../../.opencode/skills/mars-coverage/SKILL.md).

## Локальное покрытие

Канонический путь — `.github/scripts/coverage-local.ps1`: он повторяет задачу `coverage-backend` (сборка, прогоны проектов с `--coverlet`, слияние ReportGenerator, гейт). `scripts/windows/coverage.ps1` вызывает его напрямую, `scripts/unix/coverage.sh` повторяет шаги. Скрипт сверяет список `tests/*.Tests` с матрицей `tests` в `ci.yml` и падает при расхождении; `MARS.ClientUi.Tests` исключён намеренно, потому что это браузерный проект для задачи `e2e`, а не измеряемый код.

```powershell
# полный замер, как в CI
.\.github\scripts\coverage-local.ps1

# ответ по одному сервису без проверки порога
.\.github\scripts\coverage-local.ps1 -Project MARS.OBS.Tests -NoGate

# пересобрать слияние и порог по уже прогнанным тестам
.\.github\scripts\coverage-local.ps1 -SkipTests

# разобрать непокрытые методы по слитому отчёту
python .\.github\scripts\coverage-gaps.py --merged coverage-local\coverage-report\Cobertura.xml --top 40
```

Отчёты лежат в `coverage-local/` (каталог в `.gitignore`): покрытие по проектам — в `coverage-local/reports`, слитый отчёт — в `coverage-local/coverage-report`. Перед слиянием скрипт сам выполняет `dotnet tool restore` для `reportgenerator` из `.config/dotnet-tools.json`. Порог локального запуска задаётся параметром `-ThresholdMethods`; для сравнения с CI передавайте значение `COVERAGE_MIN_METHODS` из `.github/workflows/ci.yml`, потому что значение по умолчанию скрипта может отличаться. Остальные параметры и обёртки — в [`scripts/README.md`](../../scripts/README.md).

## Клиент MARS.ClientUi

Клиент — отдельное дерево на Node 24 и Yarn 4 (`packageManager` в `package.json`, `yarn.lock` в репозитории). Используйте Corepack и не заменяйте Yarn на npm:

```bash
cd src/MARS.ClientUi
corepack enable
yarn install --immutable
npx tsc -b --noEmit      # проверка типов
SKIP_STORYBOOK_VITEST=1 npx vitest run   # unit-тесты, как в задаче frontend
yarn build               # production-сборка
```

`yarn test` без `SKIP_STORYBOOK_VITEST=1` дополнительно поднимает браузерный проект Storybook через Playwright и может скачать Chromium; отдельная задача `storybook` проверяет сюжеты. Покрытие фронтенда измеряется отдельно от .NET другим инструментом (vitest + v8) и в общий гейт не попадает:

```bash
cd src/MARS.ClientUi
npx tsc -b --noEmit
SKIP_STORYBOOK_VITEST=1 npx vitest run --coverage --testTimeout=60000
```

Пороги покрытия лежат в `src/MARS.ClientUi/vitest.config.ts`, отчёт — в `src/MARS.ClientUi/coverage/`. Это цель, которая выше текущего покрытия, поэтому локальный прогон с `--coverage` может завершиться красным по порогу; обёртки `coverage.ps1 -Frontend` и `coverage.sh --frontend` делают это же самое и не смягчают гейт. Подробности — в разделах [`scripts/README.md`](../../scripts/README.md) про покрытие фронтенда и в [`src/MARS.ClientUi/README.md`](../../src/MARS.ClientUi/README.md); правила работы с клиентом — в skill [`mars-clientui-frontend`](../../.opencode/skills/mars-clientui-frontend/SKILL.md).

## Навигационные тесты и routes.generated.json

Маршруты для навигационных тестов не пишутся руками. `src/MARS.ClientUi/routes.generated.json` порождается из того же `allRoutes`, которым собирается роутер, тестом `src/MARS.ClientUi/src/tests/routesManifest.test.ts`. Обычный прогон vitest файл не меняет, а сравнивает его с кодом и падает при расхождении; обновление выполняется осознанно:

```bash
UPDATE_ROUTES_MANIFEST=1 npx vitest run src/tests/routesManifest.test.ts
```

```powershell
$env:UPDATE_ROUTES_MANIFEST = "1"
npx vitest run src/tests/routesManifest.test.ts
```

`tests/MARS.ClientUi.Tests` копирует `routes.generated.json` в выходной каталог и открывает каждый маршрут в настоящем браузере через Playwright: проверяет, что страница не пустая, в консоли нет ошибок подъёма состояния и хабы отвечают на рукопожатие. Это не unit-проект `tests/`-матрицы и не покрытие: тест ходит на развёрнутый стенд, поэтому выполняется задачей `e2e` через `scripts/windows/e2e.ps1` / `scripts/unix/e2e.sh` (в CI — `.github/scripts/e2e-tests.sh`, три шарда по trait `Shard`). Устройство e2e-прогона и его тайминги — в [Ускорение e2e и PR-критического пути CI](e2e-ci-optimization.md).

## Где читать дальше

- [`AGENTS.md`](../../AGENTS.md) — обязательные правила разработки, TDD, ветки и PR.
- [`scripts/README.md`](../../scripts/README.md) — карта скриптов `build`, `test`, `verify`, `frontend`, `coverage`, `e2e` и отличия платформ.
- [Интеграционные тесты сервисов](integration-tests.md) — матрица host-интеграций, Testcontainers и `.env`-блокеры.
- [Mutation testing (Stryker.NET и StrykerJS)](mutation-testing.md) — запуск и разбор мутационных тестов.
- [CI-конвейер MARS](ci-pipeline.md) — задачи `build`, `tests`, `coverage-backend`, `coverage-frontend`, `e2e` и автоформатирование.
- [Локальный стенд MARS](local-stack.md) — compose, порты и окружение для e2e-стенда.
