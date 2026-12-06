# Структура развёртывания MARS: ревью и консолидация compose

> Это запись анализа и **причины** консолидации deployment-слоя. Исходное ревью
> выполнялось по рабочему дереву `D:\VS\MARS` (2026-12-06); значения `.env.*` не
> читались — только имена и количество ключей. Большая часть рекомендаций уже
> реализована в PR #239, остаток — ниже.

## Статус

**Реализовано в PR #239** (`chore/deployment-compose-consolidation`), **ожидает
мержа в `main`** на момент написания этого документа:

- исправлен Unix dev-режим (`stack.sh --dev` больше не поднимает production-стенд);
- Unix `deploy.sh` определяет GHCR-владельца через `git_owner` (с приведением к нижнему регистру);
- `MARS_IMAGE_TAG` обязателен: зашитый `v0.0.1` удалён, `deploy` без тега падает с понятной ошибкой;
- сеть проекта своя у каждого стенда (`<project>_mars-network`), добавлен
  `scripts/{windows,unix}/network-attach.*` для внешнего `mihomo`;
- compose сведён к четырём ролям: `docker-compose.yml` (база) +
  `docker-compose.dev.yml` / `docker-compose.release.yml` / `docker-compose.e2e.yml`
  (`release` перенесён в корень; `docker-compose.ci.yml` и
  `docker-compose.test-ports.yml` удалены; `deploy/release.env.template` заменён
  на `deploy/release.env.example`);
- `deploy` никогда не собирает образы, `stack up` собирает по умолчанию (`-NoBuild` — явный отказ);
- локальный e2e использует тот же entrypoint, что и CI, и публикует RabbitMQ `5672`.

**Отложено / вне области PR #239:**

- **Phase 2** — сократить `docker-compose.dev.yml` (~114 КБ, 578 `obj`/`bin`-монтирований
  и 578 объявлений томов) через `ArtifactsPath` или генератор;
- широкая чистка устаревших ключей в локальных `.env.*`;
- выравнивание локальных тегов в `release.ps1 -Action Images` с именами Compose.

Ниже исходный анализ сохранён как историческая запись: пути «до консолидации»
помечены явно, текущие имена файлов — это имена после PR #239.

---

## 0. Резюме

Deployment-слой работал, но имел три класса проблем:

1. **P0-ошибки, невидимые в CI.** Unix-флаг dev-стенда был подключён к production,
   Unix `deploy` выводил неверного GHCR-владельца, а `deploy` молча брал устаревший
   тег `v0.0.1`. Поэтому Windows и Unix вели себя по-разному, хотя `ScriptsParityTests`
   утверждал паритет.
2. **Пересечение ответственностей.** Пять compose-файлов, два из которых (`ci`,
   `test-ports`) — крошечные одноцелевые оверрайды; release-оверрайд лежал под
   `deploy/` и был неочевиден; файл с именем `mars-prod` собирал из исходников, а не
   запускал релиз.
3. **Стоимость поддержки в одном файле, собранном руками.** `docker-compose.dev.yml`
   — 113 520 Б / 1 507 строк, из которых 578 строк — монтирования `obj`/`bin` и ещё
   578 — объявления томов (~77 % файла). Корректность держалась отдельным чекером,
   то есть файл уже считался «сгенерированным», но генератора не было.

Предложение сохраняло проверенную базу и тесты, превращало `dev`/`release`/`e2e`
в три явных **entrypoint**-файла, подключающих базу через `include`, и сначала
чинило P0 без перемещения файлов. Результат — четыре compose-файла с одной ролью
каждый, одна очевидная release-команда (`deploy`), одна dev-команда (`stack --dev`),
без fallback на устаревший тег и с путём к сокращению dev-файла примерно на 95 %.

---

## 1. Исходное состояние (до PR #239)

### 1.1 Compose-файлы

| Файл (до #239) | Размер / строк | Project name | Роль фактически | Кто использовал | Env-файл | Проблемы |
|---|---|---|---|---|---|---|
| `docker-compose.yml` | 37 968 Б / 720 строк, 25 сервисов | `mars-prod` | База **и** единственный «production»-стенд | `stack` (не dev), `e2e`, `local -Run`, `deploy`, CI, docs | `.env.production` | Собирает все 16 app-образов из исходников (`build:` без `image:`); публикует только Gateway; фиксированное имя сети `mars-network` (строки 698–701) протекало между проектами; `redis` без `depends_on` (fail-open намеренно) |
| `docker-compose.dev.yml` | 113 520 Б / 1 507 строк, 23 блока | `mars-dev` | Dev-оверрайд | `stack -Dev`, `local -Run`, CI | `.env.development` | 14 сервисам `target: dev` + `dotnet watch`; публикует все `MARS_PORT_*`, кроме Gateway; 578 `obj`/`bin`-томов; `client-ui` наследуется как есть; `shikimori` — только порты |
| `docker-compose.ci.yml` | 449 Б / 9 строк | наследует | E2E-оверрайд | CI e2e | `.env.production` | Заменял только `client-ui.build.context` на `./.ci/client-ui` |
| `docker-compose.test-ports.yml` | 435 Б / 8 строк | наследует | E2E-оверрайд | CI e2e | `.env.production` | Публиковал только `rabbitmq:5672`; локальный e2e его не использовал |
| `deploy/docker-compose.release.yml` | 2 984 Б / 61 строка | наследует (`mars-prod`) | GHCR-оверрайд | Только `deploy.*`, CI | `.env.production` + `deploy/release.env.template` | Спрятан под `deploy/`; требует `!reset` (Compose ≥2.24); не использовался `stack`; без `--remove-orphans` |

Счёт сервисов: база 25 = 16 приложений + 9 инфраструктурных (`postgres`,
`rabbitmq`, `redis`, `tempo`, `prometheus`, `alertmanager`, `grafana`, `loki`,
`alloy`). Dev — 23 блока = 14 hot-reload приложений + `shikimori` (только порты) +
8 инфраструктурных оверрайдов. `README.md` тогда ещё говорил «22 сервиса».

### 1.2 Env-файлы

| Файл | Ключи | В git | Читался | Проблемы |
|---|---|---|---|---|
| `.env.production.example` | 96 | да | шаблоны, CI, тесты | Источник истины |
| `.env.development.example` | 96 | да | шаблоны, тесты, `local` | Тот же набор ключей |
| `.env.production` | 96 | нет | `stack`, `e2e`, `deploy`, CI | Реальный файл, значения не читались |
| `.env.development` | 115 (113 уникальных) | нет | `stack -Dev`, `local -Run` | 17 устаревших ключей + 2 дубля; дрейф невидим, т.к. `stack` сообщал только о **недостающих** ключах |
| `deploy/.env.production` | 106 | нет | **ничего** | Посторонняя копия 23,5 КБ с 10 ключами вне шаблонов — ловушка/возможные секреты |
| `deploy/release.env.template` | 2 | да | `deploy.*`, CI | Назывался «template», но содержал конкретный `MARS_IMAGE_TAG=v0.0.1` (строка 5) — источник устаревшего тега |
| `deploy/.env.release` | нет | — | **ничего** | `README.md` предлагал его создать, но его никто не читал |

### 1.3 Скрипты (deployment-релевантные)

Обе платформы имели одинаковые 20 имён (`ScriptsParityTests`). Размеры — Windows / Unix.

| Скрипт | Назначение | Проблемы (до #239) |
|---|---|---|
| `common.ps1` / `common.sh` | root discovery, compose-аргументы, env, release matrix | `compose_args` принимал строку режима; `stack.sh` передавал `yes/no`, поэтому Unix dev тихо резолвился в production |
| `stack.ps1` / `stack.sh` | up/down/…/config | Unix `--dev` сломан; `Up` без `-Build` мог запускать старые локальные образы |
| `deploy.ps1` / `deploy.sh` | pull/up GHCR-образов | Устаревший тег; `.env.release` не читался; Unix-владелец неверный (имя репозитория, верхний регистр) |
| `e2e.ps1` / `e2e.sh` | полный стенд + Playwright | Утверждал «один-в-один с ci.yml», но использовал только базу: без `ci`/`test-ports`, без RabbitMQ `localhost:5672` |
| `local.ps1` / `local.sh` | регенерация `MARS.Local`, опционально запуск | Был связан с именами compose-файлов через `DevInfrastructureCompose` |
| `check-dev-volumes.*` | валидация dev `obj`/`bin`-монтирований | Существовал, потому что файл поддерживался руками |
| `release.ps1` / `release.sh` | list/build/push/tag | Локальные образы тегировались `mars-<svc>`, а Compose строит `<project>-<svc>` — помощь вводила в заблуждение |

### 1.4 Тесты и CI, фиксировавшие форму

- `ScriptsParityTests.cs` — имена скриптов, compose-аргументы, env-паритет и
  совпадение C# `DevInfrastructureCompose` со скриптами. Текстовые проверки не
  ловили `yes/dev`-баг, поэтому понадобился поведенческий тест.
- `ReleaseWorkflowImageListTests(.Parity)` — матрица ↔ compose-сервисы с явным
  `build:`; `build:` нельзя прятать в anchor без правки парсера.
- `PortAllocationTests` — база + dev, публикация портов; фиксировал, что prod
  публикует только Gateway.
- `DevComposeTests` — блоки dev-сервисов, изоляция `obj`/`bin`, объявленные тома.
- `ComposeDependencyTests`, `ComposeHealthcheckTests`, `ComposeReadinessTests` — база.
- `EnvironmentFilesTests` — список compose, entrypoints стенда, имена `.env`.
- `MARS.Shared.Tests` (`DevInfrastructureComposeTests`, `ComposeEnvironmentKeysTests`,
  `ComposeServicesTests`, `MarsEnvironmentFileTests`) — C#-читатели compose.
- `.github/workflows/ci.yml` — `compose config` для base/base+ci/base+dev/base+release
  и e2e через `COMPOSE_FILE=base:ci:test-ports`.

---

## 2. Подтверждённые дефекты (историческая запись)

### 2.1 P0 — `scripts/unix/stack.sh --dev` поднимал production

`stack.sh:56` `dev="no"`, `:67` `--dev) dev="yes"`; `:93` и `:164/168` передавали
`"$dev"` в `ensure_env_file`/`compose_args`, которые считали dev только литерал
`"dev"`. Итог: `--dev` выбирал `.env.production` и `docker-compose.yml`; только
пересборка `client-ui` создавала видимость dev-режима. Windows был корректен.
Тесты проверяли текст, а не резолв режима.

### 2.2 P0 — `scripts/unix/deploy.sh` выводил неверного GHCR-владельца

`deploy.sh:41` использовал жадный `sed -E 's#.*/([^/]+)(\.git)?$#\1#'`, поэтому для
`https://github.com/RXDCODX/MARS.git` получал `MARS` (репозиторий), а не `RXDCODX`
(владельца); приведения к нижнему регистру не было. Верный helper `git_owner()`
уже был в `common.sh`, но `deploy.sh` его не подключал. Windows использовал
`Get-MarsGitRemote` и работал корректно.

### 2.3 P0 — `deploy` по умолчанию брал устаревший тег

`deploy/release.env.template:5` содержал `MARS_IMAGE_TAG=v0.0.1`; `deploy.ps1:59-74`
и `deploy.sh:27-33` парсили его как fallback и передавали файл вторым `--env-file`.
Простой `deploy` поднимал старый релиз, печатая тег так, будто он выбран осознанно.
Дополнительно `README.md` предлагал создать `deploy/.env.release`, который никто не читал.

### 2.4 P0 — одна фиксированная сеть на все compose-проекты

`docker-compose.yml:698-701` задавал `networks.mars-network.name: mars-network`;
dev-файл сеть не переопределял, поэтому `mars-prod` и `mars-dev` оказывались в одной
физической сети с одинаковыми псевдонимами (`gateway`, `postgres`, …). Docker DNS
мог вернуть адрес чужого стенда: возможен dev↔prod cross-talk. Фиксированное имя
держалось из-за внешнего `mihomo`, который подключали вручную.

### 2.5 P1 — `stack up` мог запускать старые образы, release-пути в `stack` не было

`--build` добавлялся только при `-Build`/`--build`; `docker compose up` собирает
образ только если его нет, поэтому после правок `stack up` мог поднять предыдущую
сборку. Отдельного пути запуска GHCR-образов в `stack` не было — только `deploy`.

### 2.6 P1 — `release.ps1 -Action Images` создавал образы, которые никто не потреблял

Локальные образы тегировались `mars-<service>`, а Compose — `<project>-<service>`
(например, `mars-prod-gateway`); `image:` в базе не было. Помощь обещала интеграцию,
которой не существовало.

### 2.7 P1 — локальный e2e не эквивалентен CI

Локальные `e2e.*` использовали только базу; CI — `base:ci:test-ports`.
`RewardAlertFlowTests` ждёт RabbitMQ на `localhost:5672`, который CI публиковал, а
локальный стенд — нет. Плюс расхождение: `client-ui` из исходников vs из артефакта.

### 2.8 P2 — мелкие подтверждённые проблемы

- `README.md` говорил «22 сервиса», фактически 25.
- Справка `check-dev-volumes.*` была испорчена в `?`.
- `.e2e-media/` не был в `.gitignore` и не удалялся `clean`.
- `deploy/.env.production` — нечитаемая устаревшая копия.
- `.env.development` — 17 устаревших ключей + 2 дубля.
- `shikimori` — единственное приложение без dev hot-reload.
- Разные таймауты ожидания: `stack` 900 с, `e2e` 420 с, CI 600 с.
- `deploy` и локальный `e2e` не передавали `--remove-orphans`.

---

## 3. Целевая архитектура (реализована в PR #239)

### 3.1 Раскладка файлов

База сохранила имя, чтобы не ломать ~15 тестовых/runtime-читателей; добавлены
явные entrypoint-файлы. Четыре файла — одна роль у каждого:

```text
docker-compose.yml          # БАЗА: 25 сервисов, anchors, healthchecks,
                            # depends_on, env, build, volumes, networks.
                            # Без image: у app-сервисов; запускается и отдельно.
docker-compose.dev.yml      # ENTRYPOINT "dev": include базы + hot reload + порты
                            # + артефактные тома.
docker-compose.release.yml  # ENTRYPOINT "release": include базы + GHCR-образы,
                            # build: !reset null, обязательный MARS_IMAGE_TAG.
docker-compose.e2e.yml      # ENTRYPOINT "e2e": include базы + client-ui .ci context
                            # + rabbitmq 5672.
deploy/
  release.env.example       # только registry; без тега по умолчанию
```

Почему так:

- `include:` (Compose ≥2.20) делает entrypoint самодостаточным:
  `docker compose -f docker-compose.release.yml up -d` не требует помнить цепочку
  оверрайдов. `!reset` (≥2.24) работает через `include`.
- YAML-anchors локальны файлу: база держит `x-service-defaults` /
  `x-service-healthcheck`, dev — свой `x-dev-defaults`.
- База сохраняет явный `build:` на каждый app-сервис — этого требует
  `ReleaseWorkflowImageListTests.Parity`.
- `docker-compose.yml` остаётся именем, которое читают `ComposeFile`,
  `ComposeEnvironmentKeys`, `ComposeServices`, `DevInfrastructureCompose`.

### 3.2 Роли и модель include

```yaml
# docker-compose.dev.yml (верх)
name: mars-dev
include:
  - path: docker-compose.yml
services:
  gateway:
    <<: *dev-defaults
```

```yaml
# docker-compose.release.yml (верх)
name: mars-prod
include:
  - path: docker-compose.yml
services:
  gateway:
    image: ${MARS_IMAGE_REGISTRY:-ghcr.io/rxdcodx}/mars-gateway:${MARS_IMAGE_TAG:?MARS_IMAGE_TAG is required}
    build: !reset null
```

```yaml
# docker-compose.e2e.yml (верх)
name: mars-e2e
include:
  - path: docker-compose.yml
services:
  client-ui:
    build:
      context: ./.ci/client-ui
      dockerfile: Dockerfile
  rabbitmq:
    ports:
      - "5672:5672"
```

Следствия: скрипты передают ровно один `-f`; CI валидирует каждый entrypoint через
`docker compose -f <entrypoint> config`; `e2e` использует тот же файл, что CI.

### 3.3 Project names, сеть и изоляция стендов

| Entrypoint | Project name | Сеть |
|---|---|---|
| база (отдельно) | `mars-prod` | `<project>_mars-network` |
| `docker-compose.dev.yml` | `mars-dev` | `<project>_mars-network` |
| `docker-compose.release.yml` | `mars-prod` | `<project>_mars-network` |
| `docker-compose.e2e.yml` | `mars-e2e` | `<project>_mars-network` |

Фиксированное `name: mars-network` удалено: Compose создаёт `<project>_mars-network`,
что убирает коллизии псевдонимов и предупреждение «exists but was not created for
project». Внешний `mihomo` подключается явно:

```text
scripts/windows/network-attach.ps1 -Mode Dev     # или Local / Release
scripts/unix/network-attach.sh --mode dev        # local | dev | release
```

`deploy` и локальный `stack up` оба используют `mars-prod`, поэтому переход от
исходников к релизу намеренно заменяет контейнеры (не два prod-контейнера на одном
порту Gateway). Имена `mars-prod`/`mars-dev` сохранены, чтобы не переименовывать
data-тома (`postgres_data` → `<project>_postgres_data`); переименование сети на
данные не влияет.

### 3.4 Поток image / tag / registry

- База: app-сервисы держат `build: { context: ., dockerfile: … }`, без `image:`;
  Compose тегирует локальные сборки `<project>-<service>`. Инфраструктура — с
  закреплёнными `image:`.
- Release-entrypoint: `image: ${MARS_IMAGE_REGISTRY:-ghcr.io/rxdcodx}/mars-<service>:${MARS_IMAGE_TAG:?…}`,
  `build: !reset null`, без тега по умолчанию.
- Разрешение тега в скриптах: явный `-Tag`/`--tag` → env `MARS_IMAGE_TAG` →
  **ошибка**. Никогда не читать файл и не подставлять `latest`/`v0.0.1`.
- Владелец: `Get-MarsGitRemote` (PS) / `git_owner` (bash), нижний регистр.
- `deploy` делает `pull` + `up -d --wait --remove-orphans` с общим таймаутом.

### 3.5 Env-файлы

Двухсредовая модель сохранена и хорошо покрыта тестами:

- `dev` → `--env-file .env.development`
- `release` → `--env-file .env.production`
- база/local → `--env-file .env.production`
- `e2e` → `--env-file .env.production`

`deploy/release.env.template` удалён; `deploy/release.env.example` теперь только
документация (`MARS_IMAGE_REGISTRY`, без тега) и **не** передаётся в `--env-file`.
Реальные `.env.production` / `.env.development` не трогаются.

### 3.6 Размер dev-файла: 113 КБ → ~5–15 КБ (Phase 2, отложено)

Состав `docker-compose.dev.yml` на момент ревью:

| Часть | Строк |
|---|---|
| записи монтирований `obj`/`bin` | 578 |
| объявления top-level томов | 578 |
| прочие volume-строки | 79 |
| build/command/env/ports/заголовки 14 dev-сервисов | ~232 |
| порты инфраструктуры | ~40 |
| **итого** | **1 507** |

Файл фактически сгенерирован, но поддерживается руками. Два варианта:

**Вариант B (предпочтительный, компактнее): один artifacts-том на сервис через
`ArtifactsPath`.** .NET 8+ раскладывает в `/artifacts/obj/<project>/` и
`/artifacts/bin/<project>/<config>/`; в каждом dev-сервисе задать
`ArtifactsPath: /artifacts` и монтировать `dev-<service>-artifacts:/artifacts`.
578 монтирований + 578 объявлений заменяются на ~14 + ~14. Нужно обновить команду
Gateway, которая завязана на `src/MARS.Gateway/bin/Debug/...`, и проверить
`dotnet watch`, static web assets и `dotnet run` в реальном контейнере.

**Вариант A (fallback): генерировать существующий блок томов.** Расширить
`scripts/check_dev_volumes.py` флагом `--write` или добавить
`scripts/generate_dev_compose.py`; чекер становится gate в `verify`. Это убирает
дрейф, но не размер файла.

### 3.7 Profiles и anchors

Profiles не умеют условно добавлять `ports:` существующему сервису, поэтому не
заменяют e2e-оверрайд; их можно использовать для опциональных **сервисов**
(`mihomo` под `profiles: ["egress"]`, опциональная наблюдаемость). Anchors
`x-service-defaults`, `x-service-healthcheck`, `x-dev-defaults` сохранены; `build:`
нельзя прятать в anchor без правки `ReleaseWorkflowImageListTests.Parity`.

### 3.8 Соответствие команд (до → после)

| Было | Стало | Примечание |
|---|---|---|
| `stack.ps1 -Action Up` | `stack.ps1 -Action Up` | Сборка по умолчанию; `-NoBuild` — отказ |
| `stack.ps1 -Action Up -Dev` | `stack.ps1 -Action Up -Dev` | `-f docker-compose.dev.yml`, `.env.development` |
| `stack.sh --action up --dev` | `stack.sh --action up --dev` | Исправлено: передаётся литерал `dev` |
| `deploy.ps1 -Tag vX` / `deploy.sh --tag vX` | без изменений | Только release; тег обязателен; `pull` + `up --wait --remove-orphans` |
| `deploy` без тега | **ошибка** | Без fallback на шаблон |
| `e2e.ps1` / `e2e.sh` | без изменений | `-f docker-compose.e2e.yml`; RabbitMQ публикуется |
| `docker compose -f base -f dev up` | `docker compose -f docker-compose.dev.yml up` | Один файл, база внутри |
| `COMPOSE_FILE=base:ci:test-ports` | `docker compose -f docker-compose.e2e.yml …` | Один файл в CI |
| `local.ps1 -Run X` | без изменений | Внутри `-f docker-compose.dev.yml` |

Правило однозначности: **`deploy` никогда не собирает, `stack` никогда не тянет
app-образы.** У `stack` ровно два режима (`local`, `dev`); `deploy` — единственный
release-путь; `stack -Mode Release` не существует.

---

## 4. Поэтапный план миграции (историческая запись)

### Phase 0 — P0-хотфиксы без смены раскладки (0,5–1 день) — **сделано в #239**

1. Починить Unix dev-режим и добавить **поведенческий** тест.
2. Починить Unix deploy-владельца (`git_owner`, нижний регистр) + тест.
3. Удалить устаревший тег, требовать явный; не передавать шаблон как `--env-file`;
   переименовать в `deploy/release.env.example`; обновить `README`.
4. Добавить `--remove-orphans` и согласованный таймаут в `deploy`; то же для e2e.
5. Изолировать сеть по проекту и обработать `mihomo`.
6. Сделать локальный e2e эквивалентным CI (RabbitMQ `5672`).
7. Сделать сборку в `stack up` поведением по умолчанию (`-NoBuild` — отказ).
8. Добавить `.e2e-media/` в `.gitignore` и `clean`.

### Phase 1 — Консолидация ролей compose (1–2 дня) — **сделано в #239**

1. `dev` подключает базу через `include`; скрипты передают один `-f`.
2. `release` перенесён в корень (`docker-compose.release.yml`) с `include` и
   `name: mars-prod`; старый файл под `deploy/` удалён.
3. `docker-compose.e2e.yml` объединил `ci` + `test-ports`; оба удалены.
4. `common.ps1` / `common.sh` — один режимный резолвер (`Local`, `Dev`, `Release`, `E2e`).
5. `stack` — `Local|Dev`, `deploy` — release-only, `e2e` — `E2e`.
6. `DevInfrastructureCompose` и тест переведены на один dev-файл.
7. CI: по одному `compose config` на entrypoint; `-f docker-compose.e2e.yml` вместо `COMPOSE_FILE`.
8. Обновлены `PortAllocationTests`, `EnvironmentFilesTests`, `DevComposeTests`,
   списки файлов `MARS.Shared.Tests`.
9. Валидация: `docker compose -f docker-compose.{dev,release,e2e}.yml config --quiet`.

### Phase 2 — Сокращение dev-файла (2–3 дня) — **отложено**

1. Прототип `ArtifactsPath=/artifacts` на одном сервисе, прогон `dotnet watch`.
2. Если зелено — перевести все 14 dev-сервисов на один artifacts-том, обновить
   команду Gateway; цель ~15–20 КБ.
3. Если нет — реализовать генератор (`check_dev_volumes.py --write` или
   `generate_dev_compose.py`) и включить `--check` в `verify`.
4. Обновить `DevComposeTests` под новый инвариант.
5. Явно решить судьбу `shikimori` (hot-reload или документированное исключение).

### Phase 3 — Полировка и документация (0,5 дня) — **частично**

1. README: актуальные команды, обязательный release-тег, заметка о сети/`mihomo`,
   убрать `deploy/.env.release` — **сделано**.
2. Устаревшие ключи в локальном `.env.development` (не в git), warning о stale-ключах —
   **отложено**.
3. Удалить нечитаемый `deploy/.env.production` после подтверждения, что это не
   единственная копия, — **не в git, на усмотрение владельца**.
4. `mihomo` profile или network-attach helper — **сделано (helper)**.
5. Выровнять локальные теги `release.ps1` с именами Compose — **отложено**.

---

## 5. Приоритеты (историческая таблица)

| Приоритет | Рекомендация | Статус |
|---|---|---|
| P0 | Unix dev-режим + поведенческий тест | сделано #239 |
| P0 | Unix deploy owner через `git_owner` + тест | сделано #239 |
| P0 | Убрать устаревший `MARS_IMAGE_TAG`, требовать явный | сделано #239 |
| P0 | Изолировать сеть по проекту, обработать `mihomo` | сделано #239 |
| P0 | `deploy` — единственный release-путь, `stack` — только сборка | сделано #239 |
| P1 | 5 compose-файлов → 4 entrypoint-роли через `include` | сделано #239 |
| P1 | Локальный e2e как CI (RabbitMQ 5672) | сделано #239 |
| P1 | `stack up` собирает по умолчанию (`-NoBuild`) | сделано #239 |
| P1 | Выровнять локальные теги `release.ps1` | отложено |
| P1 | Убрать `deploy/.env.production`/`.env.release`, добавить `release.env.example` | `.example` сделано; чистка локальных файлов — на владельце |
| P2 | Сократить `docker-compose.dev.yml` (ArtifactsPath/генератор) | отложено |
| P2 | Справка `check-dev-volumes`, `.e2e-media`, README-счётчики, stale-key warning | `.e2e-media` и README — сделано; stale-key warning — отложено |

---

## 6. Риски, открытые вопросы и непроверенное

### Риски

- **Версия Compose.** `include:` требует ≥2.20, `!reset` — ≥2.24. Если нужна
  поддержка старее — остаются явные `-f`-цепочки; P0-фиксы от этого не зависят.
- **Переименование сети и тома.** Меняются только имена сетей; data-тома не
  затрагиваются, т.к. project names сохранены. Запущенные стенды нужно пересоздать,
  `mihomo` — переподключить.
- **Обязательный тег** ломает привычку `deploy` без аргументов — это намеренно;
  сообщение об ошибке и README обновлены.
- **Сборка по умолчанию** увеличивает время `stack up`; `-NoBuild` даёт явный отказ.
- **`ArtifactsPath` не проверен** в этом репозитории: меняет `bin`/`obj`, команду
  Gateway и, возможно, static web assets. Нужен прототип; fallback-генератор
  всё равно убирает дрейф.
- **RabbitMQ `5672`** может конфликтовать с хостовым брокером — документировать
  конфликт или использовать scheme-порт с `MARS_E2E_RABBITMQ_PORT`.
- **Секреты.** Не печатать `docker compose config` в CI/логах; не удалять
  `deploy/.env.production` без подтверждения владельца.
- **PowerShell 5.1 / bash 3.2.** Новые helper'ы должны оставаться совместимыми.

### Открытые вопросы

1. Должны ли локальные prod и dev работать одновременно? Схема портов говорит «да»,
   поэтому per-project сети обязательны.
2. `mihomo` — обязательный компонент развёртывания или host-specific workaround?
3. Что такое `deploy/.env.production` — живая копия или устаревшая?
4. Допустим ли `--tag latest` только при явном указании (с предупреждением)?
5. `shikimori` намеренно без hot-reload?
6. Нужен ли digest-pinning (`MARS_IMAGE_DIGEST`/`@sha256:`) для иммутабельных релизов?
7. Нужна ли поддержка Compose <2.24 (иначе `include`/`!reset` неприменимы)?

### Не подтверждено / ограничения исходного ревью

- Cross-stack маршрутизация Docker DNS выведена из общей сети и псевдонимов, но не
  воспроизведена двумя живыми стендами.
- Поведение `docker compose up` с уже существующим образом не выполнялось
  (стандартное поведение Compose).
- Совместимость `ArtifactsPath` с `dotnet watch`/static web assets не тестировалась.
- Содержимое `deploy/.env.production` не читалось, его secret-статус неизвестен.

---

## Приложение A — измерения (на момент ревью)

| Метрика | Значение |
|---|---|
| `docker-compose.yml` | 37 968 Б, 720 строк, 25 сервисов (16 app + 9 infra), 16 `build:` |
| `docker-compose.dev.yml` | 113 520 Б, 1 507 строк, 23 блока, 14 `<<: *dev-defaults`, 578 `obj`/`bin`-монтирований, 578 объявлений томов |
| `docker-compose.ci.yml` | 449 Б, 9 строк, 1 оверрайд |
| `docker-compose.test-ports.yml` | 435 Б, 8 строк, 1 оверрайд |
| `deploy/docker-compose.release.yml` | 2 984 Б, 61 строка, 16 образов |
| `deploy/release.env.template` | 353 Б, 2 ключа, `MARS_IMAGE_TAG=v0.0.1` |
| `deploy/.env.production` | 23 566 Б, 106 ключей, 10 вне шаблонов, не читался |
| `.env.development` | 24 508 Б, 115 ключей (113 уникальных), 17 устаревших + 2 дубля |
| `.env.production` | 20 659 Б, 96 ключей, совпадает с шаблоном |
| Port bases | prod 7001, dev 6001 (`MARS_PORT_BASE`) |
| Release matrix | 16 сервисов |
| Скрипты | 20 имён на платформу + `common` |

После PR #239: `docker-compose.dev.yml` ≈114 КБ / 1 516 строк (Phase 2 ещё не
выполнена), compose-файлов четыре, `deploy/release.env.example` — 13 строк.

## Приложение B — индекс ключевых мест (до консолидации)

- `docker-compose.yml:1` имя проекта; `:16` anchor сервиса; `:85` healthcheck;
  `:196-209` порт Gateway; `:698-701` фиксированная сеть.
- `docker-compose.dev.yml:18` имя проекта; `:20` dev-anchor; `:33` сервисы;
  `:875-878` `shikimori` только порты; `:928` тома.
- `deploy/docker-compose.release.yml:12-58` image-оверрайды.
- `deploy/release.env.template:3,5` registry/tag.
- `scripts/unix/stack.sh:56,67,93,164,168` — dev-баг.
- `scripts/unix/common.sh:324-330` compose args; `:357-375` env; `:477` `git_owner`.
- `scripts/unix/deploy.sh:27-33` тег; `:41-48` owner/registry.
- `scripts/windows/deploy.ps1:59-74` тег; `:95-98` env-файлы.
- `scripts/windows/stack.ps1:92,101-111,113-166` compose/env/build.
- `tests/MARS.Gateway.Tests/PortAllocationTests.cs:26-28,52-105,230-261`.
- `tests/MARS.Gateway.Tests/ScriptsParityTests.cs:57-80,155-163,578-629`.
- `tests/MARS.Gateway.Tests/ReleaseWorkflowImageListTests.Parity.cs:120-190`.
- `.github/workflows/ci.yml:92-115` compose config; `:598` `COMPOSE_FILE`; `:658-700` build/up/down.
- `.github/workflows/release-microservices.yml:203-235` матрица; `:369` summary.
- `README.md:78-104,649-685` quick start, publish, deploy.
- `tests/MARS.ClientUi.Tests/RewardAlertFlowTests.cs:118-127` `localhost:5672`.
