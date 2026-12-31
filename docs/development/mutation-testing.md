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
2. **Релиз по тегу** — `.github/workflows/release-microservices.yml`
   мутационное тестирование не запускает. Гейт релиза — обычные .NET-тесты
   (джоба `tests`) и e2e (джоба `e2e`); `publish` зависит от обеих, поэтому
   образы не публикуются, если тесты или e2e провалились.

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
  Для PR backend-артефакты не загружаются, а сводка явно отмечает
  ожидаемый пропуск mutation. Для PR из того же репозитория bot-комментарий
  создаётся/обновляется.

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
| `mutate` | logic-файлы: `src/**/hooks/**`, `store`, `stores`, `utils`, `Utils`, `lib`, `src/shared/api/**` | Мутируются только logic-файлы; тесты, spec, stories, `.d.ts`, `.types.ts`, `src/tests/**`, сгенерированные `src/shared/api/types/**` и `src/shared/api/http-clients/**` исключены |
| `coverageAnalysis` | `perTest` | Runner всегда использует per-test покрытие |
| `ignoreStatic` | `true` | Статические мутанты без per-test покрытия игнорируются: иначе каждый прогонял бы весь набор unit-тестов |
| `reporters` | `html`, `json`, `clear-text`, `progress` | Отчёты в `reports/mutation/`, JSON — `mutation-report.json` |
| `thresholds` | `high: 80`, `low: 60`, `break: 40` | Ориентир и `break` в конфиге; shards получают временную копию `stryker.shard.config.json` с `break: 0`, а агрегированный порог 40 проверяет wrapper-джоба (`--threshold 40`) |
| `concurrency` | `4` | Параллельные workers; проверено на Stryker 10.1.1 / Vitest 5.1.0 — dry-run deadlock отсутствует. Dry run в Vitest `related`-режиме всё ещё выполняется одним worker, поэтому тяжёлые общие импорты по-прежнему влияют на время dry run |

Порог `break` выставлен по локальному baseline-замеру представительного файла
`src/shared/utils/MIME_types.ts` на `main` (2026-12-16: 43.75%, 28 killed из 64
мутантов) с небольшим запасом вниз. Полный логический baseline — 129 файлов и
около 8,5 тысяч мутантов (logic-scope вместо прежних 622 файлов и 41 783
мутантов по всему `src`); один файл занимает около 7 минут, поэтому полный
baseline выполняется отдельно и долго. Порог можно поднимать только
после подтверждённого роста score; опускать нельзя.

В CI frontend mutation запускается после успешных `frontend`-тестов и состоит из
трёх джоб:

1. **`mutation-frontend-plan`** определяет базу diff: для PR —
   `origin/<base_ref>`, для push в `main` — `github.event.before` (если это не
   all-zero SHA), иначе база недоступна. Затем выбирает изменённые logic-файлы по
   тем же правилам, что и `mutate`, оценивает объём работ (примерно один мутант
   на строку, консервативное время на мутанта и фиксированный overhead dry-run) и
   режет их на шарды с целевым временем около 12 минут на шард. Матрица ограничена
   платформой GitHub в 256 шардов; один очень большой файл может выполняться
   дольше цели — в этом случае выводится предупреждение. Режимы:
   - `changed` — есть изменённые logic-файлы (PR с базой или push/`workflow_dispatch`
     с базой);
   - `full` — база недоступна для push/`workflow_dispatch`: запускаются все
     logic-файлы;
   - `none` — изменённых logic-файлов нет, StrykerJS не запускается;
   - `skip` — PR без базы diff: StrykerJS не запускается и PR не блокируется, в
     summary выводится предупреждение.
2. **`mutation-frontend-run`** — динамическая матрица шардов, `timeout-minutes: 30`
   на шард; каждый шард создаёт из `stryker.config.json` временную копию
   `stryker.shard.config.json` с `thresholds.break = 0` и запускает
   `npx stryker run stryker.shard.config.json --mutate "$MUTATION_FILES"`, затем
   загружает артефакт `frontend-mutation-shard-N`.
3. **`mutation-frontend`** (стабильное имя статуса `tests / frontend mutation`) —
   скачивает шард-артефакты, объединяет отчёты в один `mutation-report.json` и
   загружает артефакт `frontend-mutation-results` на 14 дней: всегда `status.txt`
   (`mode`, `shards`, `message`), а `mutation-report.json` — только для режимов
   `changed`/`full` при наличии отчёта. Wrapper проверяет агрегированный порог 40
   через `frontend-mutation-report.py --threshold 40` (значение задано в workflow,
   в `stryker.config.json` остаётся `break: 40`) на push в `main` и
   `workflow_dispatch`. На PR mutation score и отчёт информационные и job не
   валят, но технические ошибки (упавший/отменённый шард, отсутствие отчёта)
   завершают job ошибкой. Сводка выводится в job summary и в общую сводку
   `ci-summary` / комментарий PR.

`ci-summary` читает `status.txt` и объединённый отчёт: для режимов `skip`/`none`
он показывает, что StrykerJS не запускался (для `skip` — с предупреждением, что
база diff на PR недоступна), для `error` — сообщение об ошибке, а частичный
объединённый отчёт (если успел собраться) помечается как partial; при наличии
отчёта без ошибки — файлы, число шардов, режим, mutation score и мутантов.

Локальный запуск:

```bash
cd src/MARS.ClientUi
corepack enable
yarn install --immutable
yarn mutation

# только конкретные файлы
yarn stryker run --mutate src/shared/utils/MIME_types.ts
```

`yarn mutation` использует тот же logic-scope, что и CI: мутируются только
logic-файлы (129 файлов, ~8,5 тысяч мутантов), а не весь `src`.

## Порог mutation score

Backend на первом этапе CI **не блокирует слияние по mutation score**:

- пороги в конфиге сохранены как ориентир (`high/low`);
- `break` установлен в `0`, чтобы не валить пайплайн только из-за процента.

Frontend использует блокирующий агрегированный порог 40, но только на push в
`main` и `workflow_dispatch`: wrapper запускает
`frontend-mutation-report.py --threshold 40` (порог задан в workflow; в
`stryker.config.json` остаётся `break: 40`) и проверяет score объединённого
отчёта. На pull request mutation score и отчёт информационные и job не валят;
технические ошибки (упавший/отменённый шард, отсутствие отчёта) завершают job
ошибкой на любом событии. Shards запускаются с временной копией
`stryker.shard.config.json`, где `thresholds.break = 0`, чтобы порог применялся
к агрегату, а не к каждому шарду. Ошибки сборки, первоначального запуска тестов и
самого Stryker/StrykerJS в обоих случаях завершают соответствующий mutation job
с ошибкой.
