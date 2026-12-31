# CI-конвейер MARS

Обзор задач GitHub Actions для проверки изменений и автоформатирования. Источник истины: `.github/workflows/ci.yml`, `.github/workflows/auto-format.yml`, `.github/scripts/ci-summary.py`, `tests/MARS.Gateway.Tests/ScriptsParityTests.cs` и документация профильных проверок.

## Триггеры и статусы

`ci.yml` запускается на pull request, push в `main` и вручную через `workflow_dispatch`. Одновременные прогоны одной ветки отменяют предыдущий (`cancel-in-progress`). Каждый тестовый проект идёт отдельной задачей матрицы, поэтому в GitHub появляется собственный статус вида `tests / MARS.Gateway.Tests`.

Обязательные проверки ветки и ограничения по времени описаны в [Ускорение e2e и PR-критического пути CI](e2e-ci-optimization.md). Новый backend-тестовый проект нужно добавить в матрицу `tests` в `ci.yml`; браузерный `tests/MARS.ClientUi.Tests` остаётся в задаче `e2e` и в матрицу покрытия не входит.

## Задачи

| Задача | Что проверяет |
|---|---|
| `repository-validation` | Синтаксис и качество всех Dockerfile через BuildKit, конфигурации всех compose-файлов, конфиг Prometheus через `promtool`, синтаксис JSON и JSONC |
| `build` | Один верхнеуровневый класс на C#-файл, соответствие namespace расположению файла, дубликаты имён моделей и контрактов, сборка `MARS.slnx` в Release |
| `api-contracts` | Офлайн-экспорт OpenAPI, merged-схемы, снимки Alerts и актуальность сгенерированного `src/shared/api`; подробности в [Дрейф OpenAPI-контрактов и API MARS.ClientUi](contracts-drift.md) |
| `tests` | Матрица всех проектов из `tests/` (модульные и интеграционные) с `fail-fast: false`. Каждый проект публикует TRX и Cobertura; устройство интеграционных тестов описано в [Интеграционные тесты сервисов](integration-tests.md) |
| `mutation-matrix`, `mutation-targets`, `mutation` | Stryker по backend-сервисам; запускается на push в `main` и вручную, в PR не идёт. Настройка и разбор описаны в [Mutation testing (Stryker.NET и StrykerJS)](mutation-testing.md) |
| `frontend-build` | Установка зависимостей `MARS.ClientUi` через Yarn, production-сборка и артефакт `mars-client-ui-dist` для `e2e` |
| `frontend` (`tests / MARS.ClientUI`) | Проверка типов, unit-тесты Vitest без Storybook (`SKIP_STORYBOOK_VITEST`), production-сборка Vite |
| `coverage-frontend` (`tests / frontend coverage`) | Проверка типов и покрытие Vitest с блокирующими порогами из `vitest.config.ts`; отчёт `frontend-coverage-report` |
| `mutation-frontend-plan`, `mutation-frontend-run`, `mutation-frontend` (`tests / frontend mutation`) | StrykerJS по изменённым logic-файлам `.ts`/`.tsx` клиента: plan определяет scope и шарды, run — динамическая матрица шардов, wrapper `tests / frontend mutation` объединяет отчёты. На PR score информационный (технические ошибки валят job), на push в `main` и `workflow_dispatch` агрегированный score блокирует порог 40. Подробности — в [Mutation testing](mutation-testing.md) |
| `storybook` (`tests / Storybook`) | Сборка Storybook, тесты браузерного проекта Vitest, smoke собранного Storybook |
| `e2e` (`tests / e2e`) | Быстрая сборка стенда, подъём `docker-compose.e2e.yml`, Playwright-навигация по Gateway; логи и TRX при падении сохраняются артефактом `e2e-diagnostics` |
| `coverage-backend` (`tests / backend coverage`) | Слияние Cobertura-отчётов через ReportGenerator и проверка порога методов `COVERAGE_MIN_METHODS` скриптом `.github/scripts/coverage-gate.py`. Пустой набор отчётов считается ошибкой |
| `ci-summary`, `comment-pr` | Сводка результатов в GitHub Actions и один обновляемый комментарий к PR |

Локальный прогон покрытия тем же путём, что CI, и карта скриптов описаны в [`scripts/README.md`](../../scripts/README.md) и [`AGENTS.md`](../../AGENTS.md).

## Автоформатирование

`.github/workflows/auto-format.yml` запускается на push в `main`, на PR в `main` и вручную.

На PR задача `format` работает только на чтение: разделяет файлы с несколькими типами, выравнивает namespace и запускает `dotnet csharpier format .`, после чего предупреждает о расхождениях в сводке, но не меняет ветку PR.

На push в `main` задача `format` с правами на запись делает то же самое. Если после разделения типов, выравнивания namespace и CSharpier остались изменения, workflow пушит ветку `chore/auto-format` и открывает или обновляет отдельный PR в `main` через PAT (нужен секрет `AUTO_FORMAT_TOKEN`, чтобы обязательные проверки запустились у PR). Ветка `main` не переписывается, amend и force-push не используются, поэтому локальная копия `main` не разъезжается с `origin` после автоформата.

Локально форматирование обязательно перед пушем:

```bash
dotnet csharpier format .
dotnet csharpier check .
```

Те же действия доступны обёртками `scripts/windows/format.ps1` и `scripts/unix/format.sh` (`-Action`/`--action format|check`). Полный гейт перед пушем описан в [`AGENTS.md`](../../AGENTS.md).
