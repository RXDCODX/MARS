# Ускорение e2e и PR-критического пути CI

Документ фиксирует измерения, архитектурные решения и известные ограничения
оптимизации e2e-прогона. Источник истины по workflow и скриптам — сам репозиторий;
цифры ниже сняты с конкретных запусков GitHub Actions.

## Цель и обязательные проверки

Цель — укладывать PR-проверки в **12 минут**. В ruleset `main-2` обязательны:

- `build`;
- `tests / e2e`;
- `tests / backend coverage`;
- `tests / frontend coverage`.

`mutation-testing`, `tests / MARS.ClientUI`, `tests / Storybook`, `ci-summary` и
`comment-pr` не входят в обязательные checks.

## Исходные измерения

| Прогон | Что измерено | Результат |
|---|---|---|
| `49647389245`, старый `main` | `tests / e2e` | **28m32s** |
| | `Собрать сервисы стенда` | **20m34s** |
| | `Поднять стенд` | 1m25s |
| | `Собрать образ тестов` | 2m29s |
| | `Навигационные тесты` | 2m52s |
| | `tests / MARS.ClientUI` (frontend) | 7m55s (vitest ≈6m30s) |
| | `mutation-testing (Telegram)` / `(Shared)` | 15.8m / 15.4m |
| `49657886481`, PR до перестройки | `tests / e2e` | завис на `Собрать сервисы стенда` **>46m**, отменён |
| `49680924169` | `Собрать сервисы стенда` | 4m33s, затем падение `Поднять стенд` |

Причина зависания `49657886481`: к старой сборке 19 Docker-образов добавили
`COMPOSE_PARALLEL_LIMIT=4`, который сериализовал холодные сборки, а GHCR-кеш на
PR не был прогрет. В логе `49680924169` падение было не в e2e-образах:
`grafana` на холодном SQLite завершилась с `migration failed: executing migration:
database is locked`, из-за чего `dependency failed to start: container
mars-e2e-grafana-1 is unhealthy`.

## Успешные прогоны после изменений

| Прогон | Workflow | `tests / e2e` | Критический путь / примечание |
|---|---|---|---|
| `49676854975` | 11m15s | 9m18s | 2 шарда, observability ещё поднималась |
| `49726994668` | 12m27s | 10m48s | observability уже исключена; сборка стенда 5m44s |
| `49729797138` | 12m39s | 10m35s | 3 шарда уже в коде, но сборка стенда ещё занимала ~6m |
| `49732273103` | **11m54s** | **7m37s** | сборка стенда **4m08s**, подъём **33s**, тесты **1m09s**; запас до 12m всего 6s |
| `49735598832` | **9m48s** | **7m34s** | на коммите с удалённым GHCR-кешем (`f90a91f3`); сборка стенда **4m24s**, подъём **47s**, тесты **1m14s** |

В `49732273103` шарды тестов: A — 46.98s, B — 67.95s, C — 67.28s (A: 66 тестов,
1 skipped; B и C — по одному тесту-половине `ClientRenderTests`). Всего 68
тестов. В этом прогоне критическим путём стал не e2e, а
`tests / frontend coverage` — **11m25s**. В `49735598832` (с удалёнными
setup-buildx/login GHCR-кеша) критическим путём снова стало e2e: от старта
workflow до завершения e2e — 9m23s, а весь workflow — 9m48s; `frontend
coverage` занял 7m27s. Разброс времени `frontend coverage` (7m27s–11m25s)
означает, что критический путь между e2e и coverage может меняться от прогона
к прогону.

## Текущая архитектура e2e

### Сборка стенда (`e2e-build.sh stand`)

- Один `dotnet restore MARS.slnx`; дополнительно восстанавливаются три проекта
  вне решения, нужные публикациям: `MARS.Shikimori.Models`, `MARS.Twitch.Models`,
  `MARS.TTS.Infrastructure.Onnx`.
- `dotnet publish` запускается по каждому host-проекту без `--no-build` и без
  `--no-restore` (собирается только граф конкретного хоста; тестовые проекты
  решения не собираются).
- Публикации лежат в `.e2e-publish/<service>`; TTS-модели копируются в
  `.e2e-publish/tts/assets`.
- Генерируются тонкие Dockerfile: `mcr.microsoft.com/dotnet/aspnet:11.0` +
  `COPY . .`, `WORKDIR /app`, `USER $APP_UID`, `ENTRYPOINT ["dotnet", "<Dll>"]`.
  Для `media-storage` и `youtube` база — общий `mars-e2e-ffmpeg-base` (ffmpeg +
  ca-certificates); для них создаются `/app/dataprotection-keys` и `/app/yt-dlp`.
  Пути в образе совпадают с production (`/app`, `/app/assets`, `/app/wwwroot`).
- Тонкие образы `mars-e2e-<service>` собираются через
  `xargs -P 4 docker build` — compose `up --no-build` берёт готовые образы.
- В фоне одновременно собираются: `client-ui` из `.ci/client-ui`, образ тестов
  `tests/MARS.ClientUi.Tests/Dockerfile` (обычный `docker build`, без buildx-кеша),
  `mars-e2e-ffmpeg-base`, а также `docker compose pull` инфраструктурных образов.
- Наблюдаемость в e2e не поднимается: `tempo`, `prometheus`, `alertmanager`,
  `grafana`, `grafana-acl`, `loki`, `alloy` отключены профилем `e2e-disabled` в
  `docker-compose.e2e.yml`. Это убирает флейк Grafana (`database is locked`) и
  лишние контейнеры; e2e-тесты наблюдаемость не проверяют.
- Шаги обёрнуты в `e2e-timed.sh`; длительности пишутся в `e2e-artifacts/timings.tsv`,
  `e2e-timings.sh` выводит таблицу в job summary. Внутри сборки пишутся фазы
  `build-dotnet` и `build-images`.

### Тесты

- `e2e-tests.sh` без ручных фильтров запускает три контейнера параллельно по
  trait `Shard` (A/B/C) на одном стенде.
  - A: `ClientRouteTests`, `WelcomePageThemeColorTests`, `ClientHubTests`,
    `RewardAlertFlowTests` и проверка полноты обхода маршрутов.
  - B/C: две половины `ClientRenderTests` (чётные/нечётные маршруты).
- Каждый контейнер пишет TRX и лог в `e2e-artifacts`; при падении шага
  сохраняются `docker compose ps`, полные логи стенда и остальные артефакты
  (`e2e-diagnostics`, 7 дней).
- Ручные фильтры `e2e-only.yml` (`filter_class`, `filter_method`) запускают один
  контейнер с флагами xUnit `-class`/`-method`. Раньше туда передавались
  MTP-флаги `--filter-class`/`--filter-method`, которые in-process xUnit-раннер
  контейнера не понимает.

### Граф CI

- `frontend-build` — лёгкая джоба (~1–1.5m): install, `yarn build`, артефакт
  `mars-client-ui-dist`. `e2e` зависит от неё, а не от `tests / MARS.ClientUI`
  с 7-минутным vitest.
- В `ci.yml` и `e2e-only.yml` e2e-джобы синхронизированы; `COMPOSE_PARALLEL_LIMIT`
  удалён (именно он давал >46m на холодной сборке).
- `release-microservices.yml` использует тот же быстрый путь: `e2e-build.sh
  stand`, `e2e-tests.sh` (три шарда) и `e2e-collect-diagnostics.sh`; отдельные
  `docker compose build` и `docker build` из релизной e2e-джобы удалены.
  Запущенный на старом ref `v1.2.0` прогон `49804334505` ещё выполнял старую
  сборку 19 образов из workflow-файла до этого изменения и поэтому занимал
  20+ минут.
- `mutation-matrix` и `mutation-targets` пропускаются на `pull_request` и
  запускаются на push в `main` и `workflow_dispatch`. `mutation-frontend` состоит
  из plan/run/wrapper: на PR mutation score информационный, shards запускаются
  для изменённых logic-файлов, а агрегированный порог 40 (`--threshold 40` в
  wrapper) действует на push в `main` и `workflow_dispatch`. `ci-summary.py`
  знает про пропуск backend-mutation на PR (`--event pull_request`) и учитывает
  `frontend-build`.
- Таймауты e2e-джобы — 25 минут, шага сборки стенда — 15 минут, подъёма — 10.
- `e2e-diagnostics` сохраняется 7 дней только при падении.

## GHCR/BuildKit-кеш: почему удалён

Первоначальная идея — BuildKit registry cache в GHCR для сервисов стенда и
образа тестов, запись только из `main` — на практике не помогла:

- на PR кеш не пишется, а `main` ещё не запускал новый скрипт; в логе
  `49680924169` было `importing cache manifest ...: not found`;
- после перехода на тонкие образы кеш сервисов стал не нужен (сборка .NET одна
  на раннере), а кеш образа тестов перекрыт сборкой стенда и не лежит на
  критическом пути;
- обвязка требовала `packages: write` у PR-джоб, GHCR-логина и отдельного
  cleanup-workflow, что давало лишние права и риск для fork-PR. Cleanup-workflow
  к тому же падал без `actions/checkout`.

Коммит `020480fb` удалил `e2e-cache-cleanup.yml`, `cleanup-e2e-cache.sh`,
`setup-buildx`/`login-action`, `packages: write` и `E2E_BUILD_CACHE_*` из
e2e-пути; образ тестов собирается обычным `docker build`. Обычные кеши
(`actions/cache` для Yarn и `setup-dotnet cache: true` для NuGet) сохранены.

## Статус рекомендаций аудита

11 ревью-скиллов (Docker, Playwright, MSBuild, инкрементальность, кеширование,
CI/CD, GitHub Actions) подтвердили следующее.

**Применено:**

- P0 cleanup-workflow без checkout — контур удалён вместе с GHCR-кешем.
- `packages: write` на PR и GHCR-логин — удалены.
- `.dockerignore` исключает `.e2e-publish/`, `e2e-artifacts/`, `.e2e-media/`,
  `.ci/`.
- Убран лишний `# syntax=docker/dockerfile:1` из генерируемых Dockerfile.
- Наблюдаемость исключена из e2e-стенда.
- Шарды перебалансированы: три контейнера, тяжёлый `ClientRenderTests` разделён
  на B/C.
- Один restore + publish только графов хостов, параллельная сборка образов,
  фоновая предзагрузка инфраструктуры, фазовые тайминги.
- Таймауты e2e снижены, тесты разметки шардов и покрытия сервисов обновлены.

**Не применено / остаётся риском:**

- `mutation-targets` на `main` всё ещё в `ci.yml` с `cancel-in-progress`;
  отдельный workflow/concurrency без отмены не сделан — сигнал mutation на
  `main` может теряться при новом push.
- `frontend-build` не входит в обязательные checks: при её падении `tests / e2e`
  пропускается, а skipped required-check может не заблокировать merge.
- `tests / frontend coverage` не шардируется: в `49732273103` он занял 11m25s и
  стал критическим путём (запас до 12m — около 6 секунд), хотя в `49735598832`
  занял 7m27s. Из-за такого разброса следующий кандидат на оптимизацию —
  именно он.
- Reusable workflow/composite для дублирования `ci.yml` и `e2e-only.yml` —
  отложено, чтобы не менять семантику триггеров и прав.
- Per-service тайминги и binlog `CoreCompile` в `build-dotnet` не снимаются —
  есть только фазы `build-dotnet` и `build-images`.
- Кеш ffmpeg-базы не используется (она собирается в фоне и перекрыта publish);
  паттерн кеша браузеров Playwright на хосте неприменим — браузеры уже в образе
  `mcr.microsoft.com/playwright:v1.63.0-noble`.

## Проверка и эксплуатация

```bash
# локальные проверки
dotnet test tests/MARS.Gateway.Tests/MARS.Gateway.Tests.csproj -c Release -- \
  --filter-class "*E2eWorkflowTests*" --filter-class "*ClientUiImageWorkflowTests*"
bash -n .github/scripts/*.sh
python -m py_compile .github/scripts/ci-summary.py

# ручной e2e-прогон с фильтром одного класса/метода
gh workflow run e2e-only.yml --ref <branch> -f filter_class='*WelcomePageThemeColorTests*'

# разбор последнего e2e
gh run view <run-id> --json jobs --jq '.jobs[] | select(.name=="tests / e2e")'
```

После изменений в сборке стенда смотреть `timings.tsv` в job summary
(`build-stand`, `build-dotnet`, `build-images`, `stand-up`, `tests`) и при
падении скачивать артефакт `e2e-diagnostics`. При добавлении сервиса в
`docker-compose.yml` нужно добавить строку в `service_specs` в `e2e-build.sh` —
это проверяет `E2eWorkflowTests.Сборка_e2e_знает_все_сервисы_compose`. При
добавлении тест-класса в `ClientUiCollection` нужен `[Trait("Shard", "A"|"B"|"C")]` —
это проверяет `E2eWorkflowTests`.
