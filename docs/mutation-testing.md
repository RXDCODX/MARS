# Mutation testing (Stryker.NET и StrykerJS)

В репозитории используется [Stryker.NET](https://stryker-mutator.io/docs/stryker-net/)
для мутационного тестирования backend-проектов и
[StrykerJS](https://stryker-mutator.io/docs/stryker-js/) для unit-тестов
`MARS.ClientUi`.

## Конфигурация

Единый конфиг расположен в `.config/stryker-config.json`. Все target-сборки
используют один и тот же набор правил:

| Параметр | Значение | Назначение |
|---|---|---|
| `test-runner` | `mtp` | Microsoft.Testing.Platform runner |
| `coverage-analysis` | `perTest` | Перезапуск только тестов, покрывающих мутанта |
| `concurrency` | `1` | Один worker внутри каждого процесса Stryker; общий runner запускает до 4 target-процессов одновременно |
| `mutation-level` | `Advanced` | Расширенный набор операторов мутации |
| `additional-timeout` | `30000` | Дополнительный timeout для мутантов |
| `mutate` | `**/*.cs` + исключения | Мутировать только production C# |
| `ignore-methods` | logging/Debug/Trace/ConfigureAwait/ctor Exception | Не шуметь на логировании и инфраструктуре |
| `reporters` | `html`, `json`, `cleartext`, `progress` | Локальный и CI-отчёт |
| `thresholds` | `high: 80`, `low: 60`, `break: 0` | Пороги качества (пока без fail по score) |
| `verbosity` | `info` | Подробность логов Stryker |

Stryker MTP runner в upstream-документации всё ещё обозначен как preview.
Для этого репозитория он включён осознанно: MARS уже использует MTP для
обычных тестов.

## Версия Stryker

В `.config/dotnet-tools.json` версия `dotnet-stryker` закреплена для локальной
воспроизводимости. В CI mutation-скрипт **перед прогоном** выполняет
`dotnet tool update dotnet-stryker`, чтобы использовать последнюю стабильную
версию, и логирует фактическую версию из обновлённого `.config/dotnet-tools.json`.
Обновлённый манифест копируется в каждый изолированный git worktree, после чего
в worktree выполняется `dotnet tool restore`, поэтому все воркеры используют
одну и ту же версию. При ошибке обновления/восстановления/чтения манифеста job
падает громко (без тихого отката на пин).

## Как запускается в CI

Мутационное тестирование запускается двумя наборами джоб с одинаковым
runner-скриптом (`.github/scripts/run-mutation-tests.sh` /
`.github/scripts/run-mutation-tests.py`):

1. **Push в `main` и ручной `workflow_dispatch`** — `.github/workflows/ci.yml`.
   На pull request мутационный прогон пропускается: он занимает 15+ минут на
   сервис и не входит в обязательные проверки, поэтому PR-критический путь
   держится в пределах 12 минут. Подробности и остаточный риск с
   `cancel-in-progress` — в [`e2e-ci-optimization.md`](e2e-ci-optimization.md).
   - `mutation-matrix` формирует матрицу сервисов из `--list-services` (один
     источник истины — `TARGETS` в runner-скрипте).
   - `mutation-targets` — matrix-job: отдельная джоба на каждый сервис
     (`mutation-testing (Admin)`, `mutation-testing (Alerts)` и т.д.), поэтому
     сервисы тестируются параллельно на разных раннерах. Запускается после
     успешных `build` и `tests`. Инкрементальный режим (`--since`):
     - push в `main`: `github.event.before` (пропускается для all-zero SHA);
     - `workflow_dispatch`: без `--since`.
   - `mutation` — агрегирующая джоба с именем `mutation-testing`: сохраняет
     стабильный статус для branch protection и падает, если хотя бы один
     сервис завершился ошибкой.
   Coverage/frontend/e2e не блокируют старт mutation-джоб.
2. **Релиз по тегу** — `.github/workflows/release-microservices.yml`.
   - `mutation-matrix` формирует ту же матрицу сервисов после `guard`.
   - `mutation-testing-release` — matrix-job: отдельная джоба на каждый сервис.
     База для инкремента:
     - тег релиза: предыдущий тег (`git describe --tags --abbrev=0 "<tag>^"`);
     - если предыдущего тега нет — полный прогон без `--since`;
     - `workflow_dispatch` требует тег: без `inputs.tag` `guard` отказывает
       на первом шаге, до мутационного прогона.
   - `publish` зависит от всей matrix-джобы `mutation-testing-release`, поэтому
     образы не публикуются, если мутационная проверка любого сервиса провалилась.

В каждой matrix-джобе `STRYKER_MAX_PARALLEL=1`: параллелизм обеспечивается
количеством сервисных джоб, а не воркерами внутри одной джобы.
`timeout-minutes: 360`. Worker получает изолированный git worktree, внутри
процесса Stryker используется `concurrency=1`. Один упавший target не
останавливает остальные.

Всего runner обрабатывает 43 target-сборки (см. `TARGETS` в
`.github/scripts/run-mutation-tests.py`), сгруппированные по 17 сервисам.

## Артефакты и отчёты

Каждая сервисная джоба сохраняет свой artifact `stryker-results-<service>` на
14 дней. Внутри артефакта есть `status.tsv` и отдельные каталоги по каждому
target.

- Для `main`/`workflow_dispatch` `ci-summary` скачивает все `stryker-results-*`,
  объединяет `status.tsv` в одну таблицу, агрегирует TRX обычных тестов и
  JSON-отчёты Stryker, пишет Markdown в job summary и сохраняет `ci-summary.md`.
  Для PR мутационные артефакты не загружаются, а сводка явно отмечает
  ожидаемый пропуск mutation. Для PR из того же репозитория bot-комментарий
  создаётся/обновляется.
- Для release каждая сервисная джоба пишет свою сводку (сервис, режим, baseline,
  счётчики по `status.tsv`) в `GITHUB_STEP_SUMMARY`; подробные HTML/JSON отчёты —
  в артефакте.

## Как читать отчёт

Для Stryker сводка показывает:

- test cases и killed/covering-only/no-coverage счётчики, собранные из самих
  mutant-результатов в JSON;
- сколько target-сборок прошло/упало;
- killed / survived / timeout / compile error / no coverage / ignored;
- агрегированный mutation score, рассчитанный по сумме мутантов, а не среднему
  по проектам.

Примечание: `test cases` здесь не равно числу `[Test]`-методов в репозитории.
Обычно это число выше, потому что один test method может давать несколько test
cases (параметризованные/повторяющиеся тесты), а Stryker считает test-case
instances по отчёту. Соответственно сумма test cases в mutation-таблице — это
количество test-case instances по отчётам target-сборок, а не количество
уникальных test methods в solution.

## Локальный запуск

Пример для одного проекта:

```bash
dotnet tool restore
dotnet stryker \
  --config-file ../../.config/stryker-config.json \
  --project MARS.Admin.Api.csproj \
  --test-project ../MARS.Admin.Tests/MARS.Admin.Tests.csproj \
  --concurrency 1
```

Инкрементальный запуск относительно `main`:

```bash
dotnet stryker \
  --config-file ../../.config/stryker-config.json \
  --project MARS.Admin.Api.csproj \
  --test-project ../MARS.Admin.Tests/MARS.Admin.Tests.csproj \
  --since:main \
  --concurrency 1
```

Просмотр HTML-отчёта:

```bash
dotnet stryker \
  --config-file ../../.config/stryker-config.json \
  --project MARS.Admin.Api.csproj \
  --test-project ../MARS.Admin.Tests/MARS.Admin.Tests.csproj \
  --open-report:html
```

## Frontend (StrykerJS)

Frontend-мутации проверяют только unit-проект `MARS.ClientUi` (Vitest, jsdom).
Браузерный проект Storybook/Playwright в прогон не входит: Vitest-runner
StrykerJS не поддерживает browser mode. Для него заведён отдельный
`src/MARS.ClientUi/vitest.stryker.config.ts`.

Конфиг расположен в `src/MARS.ClientUi/stryker.config.json`:

| Параметр | Значение | Назначение |
|---|---|---|
| `testRunner` | `vitest` | Unit-тесты через `@stryker-mutator/vitest-runner` |
| `vitest.configFile` | `vitest.stryker.config.ts` | Только jsdom unit-проект |
| `mutate` | `src/**/*.{ts,tsx}` + исключения | Тесты, spec, stories, `.d.ts`, `src/tests/**`, сгенерированные `src/shared/api/types/**` и `src/shared/api/http-clients/**` не мутируются |
| `coverageAnalysis` | `perTest` | Runner всегда использует per-test покрытие |
| `ignoreStatic` | `true` | Статические мутанты без per-test покрытия игнорируются: иначе каждый прогонял бы весь набор unit-тестов |
| `reporters` | `html`, `json`, `clear-text`, `progress` | Отчёты в `reports/mutation/`, JSON — `mutation-report.json` |
| `thresholds` | `high: 80`, `low: 60`, `break: 40` | Блокирующий порог mutation score |
| `concurrency` | `1` | Один worker: при `concurrency > 1` dry-run Vitest-runner в текущем наборе тестов зависает |

Порог `break` выставлен по локальному baseline-замеру представительного файла
`src/shared/utils/MIME_types.ts` на `main` (2026-12-16: 43.75%, 28 killed из 64
мутантов) с небольшим запасом вниз. Полный прогон по всему `MARS.ClientUi` —
это 622 файла и 41 783 мутанта; один файл занимает около 7 минут, поэтому
полный baseline выполняется отдельно и долго. Порог можно поднимать только
после подтверждённого роста score; опускать нельзя.

В CI работает отдельная job `tests / frontend mutation` после успешных
`frontend`-тестов. В StrykerJS нет `--since`, поэтому для PR (`origin/<base_ref>`)
и push в `main` (`github.event.before`) из `git diff` собираются изменённые
production `.ts`/`.tsx` файлы (с теми же исключениями, что в `mutate`) и
передаются в `--mutate`. Если база diff недоступна, выполняется полный прогон.
Если изменены только тестовые файлы, StrykerJS не запускается и job завершается
успешно с пометкой в summary; такие изменения проверяются обычными unit-тестами.

Отчёты сохраняются артефактом `frontend-mutation-results` на 14 дней, выводятся
в job summary и в общую сводку `ci-summary` / комментарий PR.

Локальный запуск:

```bash
cd src/MARS.ClientUi
corepack enable
yarn install --immutable
yarn mutation

# только конкретные файлы
yarn stryker run --mutate src/shared/utils/MIME_types.ts
```

## Порог mutation score

Backend на первом этапе CI **не блокирует слияние по mutation score**:

- пороги в конфиге сохранены как ориентир (`high/low`);
- `break` установлен в `0`, чтобы не валить пайплайн только из-за процента.

Frontend, наоборот, использует блокирующий `break`: при изменённых production
файлах mutation score ниже порога валит job. Ошибки сборки, первоначального
запуска тестов и самого Stryker/StrykerJS в обоих случаях завершают
соответствующий mutation job с ошибкой. Для релизного workflow это также
блокирует публикацию образов.
