# Сборка Docker-образов

Устройство и команды сборки образов MARS: общие слои `restore`/`shared`,
BuildKit cache mounts, пересборка одного сервиса, переиспользование неизменённых
образов релиза и проверка без изменения поведения dev/prod-стендов. Источник
истины — `src/**/Dockerfile`, `docker-compose*.yml`,
`.github/workflows/release-microservices.yml`, `scripts/docker_inputs.py`,
`scripts/release_images.py`, `scripts/unix/release.sh`,
`scripts/windows/release.ps1` и тесты
`tests/MARS.Gateway.Tests/DockerBuildCacheTests.cs`,
`DockerBuildInputsTests.cs`, `ReleaseImageReuseTests.cs`.

## Как устроен .NET Dockerfile

Каждый .NET-образ собирается из четырёх стадий:

1. `restore` — копирует `Directory.*.props`, `Directory.Build.targets`,
   `global.json`, `nuget.config`, `docker/shared.csproj` и только `.csproj`
   проектов из `src`, затем выполняет `dotnet restore shared.csproj` с cache
   mount для NuGet. `docker/shared.csproj` через wildcard-ссылки покрывает все
   общие проекты и не содержит кода: новые проекты в этих каталогах не требуют
   правок Dockerfile.
2. `shared` — копирует общие проекты (`MARS.Shared`, `MARS.Platform`,
   `*.Models*`, `MARS.WaifuGacha.Domain`) и собирает их один раз.
3. `publish` — восстанавливает зависимости конкретного сервиса, копирует его
   каталог и делает один `dotnet publish --no-restore` в `/app/publish`.
4. `final` — runtime-образ `aspnet:11.0` без SDK и исходников, запуск под
   `USER $APP_UID`.

Блоки `restore` и `shared` обязаны быть одинаковыми во всех .NET Dockerfile.
BuildKit считает ключ кэша по инструкциям и содержимому файлов, поэтому
одинаковый блок переиспользуется между образами разных сервисов: при
последовательной сборке стенда общие проекты компилируются один раз. Тест
`DockerBuildCacheTests.RestoreAndSharedStagesAreIdenticalAcrossAllDotNetImages`
не даёт блокам разойтись.

Что меняет кэш:

- код сервиса — только `COPY src/<Сервис>/` и `publish` этого сервиса;
- код `MARS.Shared`/`MARS.Platform`/`*.Models` — стадия `shared` один раз,
  затем все сервисы переиспользуют её;
- `Directory.Packages.props` или любой `.csproj` — только `restore`; пакеты
  при этом уже лежат в cache mount `mars-nuget-packages`, поэтому restore не
  скачивает их заново.

Cache mounts (`id=mars-nuget-packages` и `id=mars-nuget-http`) живут в
BuildKit и не попадают в слои образов. `MARS.ClientUi` использует cache mount
для Yarn. `MARS.MediaStorage` и `MARS.YouTube` ставят пакеты через cache mount
apt.

## Команды

Сборка одного сервиса в dev-конфигурации (без запуска стенда):

```bash
docker compose --env-file .env.development -f docker-compose.dev.yml build twitch-core
```

Подробный лог BuildKit и проверка попаданий в кэш:

```bash
docker compose --env-file .env.development -f docker-compose.dev.yml --progress=plain build twitch-core
```

Сборка всех образов dev-стенда и запуск (скрипты собирают сервисы
последовательно, чтобы не упираться в дедлайн BuildKit Docker Desktop):

```powershell
.\scripts\windows\stack.ps1 -Action Up -Dev
```

```bash
./scripts/unix/stack.sh up --dev
```

Повторная сборка после правки кода сервиса должна пересобирать только
`COPY`/`publish` этого сервиса; остальные шаги показывают `CACHED`.
Проверка dev-инварианта (готовый publish-артефакт, без `/src` и `dotnet`
внутри контейнера):

```bash
python scripts/check_dev_volumes.py --root .
docker compose --env-file .env.development.example -f docker-compose.dev.yml config --quiet
docker compose --env-file .env.production.example -f docker-compose.yml config --quiet
```

BuildKit проверяет синтаксис всех Dockerfile в CI командой
`docker buildx build --check --file <Dockerfile> .`. Инструкция `COPY --parents`
требует BuildKit и директивы `# syntax=docker/dockerfile:1` в первой строке.

## Пропуск неизменённых образов

`stack up` / `stack restart --recreate` не запускают `docker compose build` для
сервиса, если образ уже актуален. `scripts/docker_inputs.py` считает SHA-256
входов образа: сам Dockerfile, его `COPY`-источники из build-контекста (с
учётом `.dockerignore`, `--parents` и glob-ов), build-секцию compose и для
.NET-сервисов — только файлы проектов из транзитивного графа `ProjectReference`
(включая неявную ссылку на `MARS.Shared.Constants`). Хэш
передаётся как build-arg `MARS_BUILD_INPUTS_HASH` и сохраняется в метке образа
`mars.build.inputs`; при следующем запуске скрипт сверяет метку и пропускает
сборку неизменённых сервисов.

- Правка кода сервиса пересобирает только его образ.
- Из общих проектов (`MARS.Shared`, `MARS.Platform`, `*.Models*`) в хэш
  сервиса входят только проекты из его транзитивного графа `ProjectReference`.
  Правка общего проекта пересобирает только зависящие от него сервисы.
- `MARS.Shared.Constants` неявно подключён к каждому .NET-проекту через
  `Directory.Build.props`, поэтому его правка пересобирает все .NET-образы.
- Правка `MARS.ClientUi` пересобирает только `client-ui`.
- Явный `-Service`/`--service` тоже пропускает неизменённые сервисы.
- `-ForceBuild`/`--force-build` (и устаревший `-Build`/`--build`) пересобирает
  выбранные образы принудительно; `-NoBuild`/`--no-build` не собирает ничего.

Первый запуск после обновления один раз пересоберёт образы, чтобы проставить
метку. Образ, собранный вручную через `docker compose build` без этого
build-аргумента, имеет пустую метку и тоже один раз пересоберётся через `stack`.
Внешние изменения внутри `RUN` (например, скачивание по сети) не отслеживаются —
как и обычным layer cache; изменение Dockerfile меняет хэш.

## Переиспользование образов релиза

Релизный workflow `.github/workflows/release-microservices.yml` и локальные
`scripts/unix/release.sh` / `scripts/windows/release.ps1` (действие `Images`)
переиспользуют неизменённые образы через `scripts/release_images.py`. Хэш входов
считается той же логикой `scripts/docker_inputs.py`, что и для пропуска сборки
(`Dockerfile`, его `COPY`-источники и build-конфигурация compose), но без
релизных build-аргументов `VERSION`/`SHA`; он передаётся как
`MARS_BUILD_INPUTS_HASH` и сохраняется в метке `mars.build.inputs`. Поэтому смена
версии или коммита не делает образ изменённым.

Базовый образ для сравнения — предыдущий достижимый git-тег перед релизным:
`git describe --tags --abbrev=0 <тег>^`. Локальный скрипт ищет тег перед
`--tag`/`-Tag`, а если такого тега в репозитории нет — ближайший достижимый от
`HEAD`. Решение принимает `prepare`:

- если хэш текущих входов совпал с меткой `mars.build.inputs` образа под
  предыдущим тегом и сборка не форсирована, образ переиспользуется: новые теги
  (релизный, `sha-<короткий хеш>`, `latest` только для семантической версии)
  переводятся на существующий digest без пересборки и пуша слоёв. В CI это
  делает `docker buildx imagetools create --prefer-index=false`, затем digest
  каждого тега сверяется с исходным; локально — `docker tag` с проверкой ID
  образа;
- если предыдущего тега нет, образ предыдущего релиза недоступен (например,
  прошлый релиз упал частично) или метка/хэш не совпали, сервис собирается
  обычным путём с `MARS_BUILD_INPUTS_HASH` в метке. Каждый сервис решается
  независимо: реально опубликованные под прошлым тегом образы переиспользуются,
  отсутствующие — собираются;
- если перетегирование не удалось и ни один тег не успел измениться, helper
  возвращает сборку; если теги уже изменились, но проверка digest не прошла,
  запуск завершается ошибкой.

Сборка форсируется входом `force_build` у `workflow_dispatch` и флагами
`--force-build` / `-ForceBuild` у локальных release-скриптов. Это нужно, например,
когда обновился базовый образ под тем же тегом: хэш входов отслеживает
`Dockerfile` и файлы контекста, но не содержимое внешнего образа в `FROM`.

Локальный `release.sh`/`release.ps1` без `--push`/`-Push` переиспользует только
уже имеющийся локальный образ предыдущего тега с совпавшей меткой; скачивать
образ из registry ради переиспользования скрипт не пытается.

Особенности, которые стоит помнить:

- Первый релиз после включения механизма один раз пересобирает все сервисы:
  у ранее опубликованных тегов метка `mars.build.inputs` пустая, она не совпадает
  с хэшем.
- Переиспользованный образ сохраняет встроенные `VERSION`/`SHA` от последней
  настоящей сборки, поэтому `/health` и статистика сервера у неизменившегося
  сервиса могут показывать старую версию сборки. Новые теги при этом есть в
  registry и указывают на тот же digest.
- Digest-артефакт релиза (`release-digest-<service>.json`) содержит флаг
  `reused`, а таблица образов в release notes помечает переиспользованные
  образы как «переиспользован».

Проверка правила выбора и работы helper — `ReleaseImageReuseTests` в
`tests/MARS.Gateway.Tests`: совпадение хэша и метки, откат на сборку при
отсутствии тега/образа/хэша, `force_build`, независимость хэша от `VERSION`/`SHA`,
наличие переиспользования в workflow и обоих release-скриптах.

### Развёртывание релиза

Развёртывание (`deploy.sh` / `deploy.ps1`) механизм не меняет и остаётся
прежним. Действие `Up` выполняет `docker compose pull --policy missing`, затем
волновой `up` по `docker-compose.release.yml`. Поскольку в ссылке на образ
меняется релизный тег (`vX.Y.Z`), все 20 релизных приложений MARS пересоздаются
и показывают новый тег; для переиспользованного digest Docker заново использует
уже имеющиеся слои, поэтому слои не скачиваются, но контейнеры всё равно
кратко перезапускаются. Инфраструктура, мониторинг и `lavalink` работают как
раньше: их теги закреплены в `docker-compose.yml`, движение тега в upstream
не отслеживается. `db-init` по-прежнему запускается при каждом `up`.
Отдельного `deploy --force` нет: явное действие `Pull` / `-Action Pull`
остаётся принудительным обновлением из реестра (`--policy always`). Прямой
`docker compose -f docker-compose.release.yml up` этой оптимизацией не
пользуется.

## Кэш и CI

- Локально BuildKit хранит и слои, и cache mounts. Не запускайте
  `docker builder prune` без предупреждения: это удалит общий кэш restore и
  shared-сборок для всех сервисов.
- В релизном workflow каждый сервис — отдельная задача со своим GHA-кэшем
  `scope=${{ matrix.service }}`; cache mounts в GHA не экспортируются, но слои
  `restore`/`shared` попадают в обычный layer cache этого сервиса. Неизменённые
  образы переиспользуются до сборки и не запускают ни сборку, ни пуш.
- `VERSION` и `SHA` передаются build-аргументами и попадают в `shared` и
  `publish`; без них версия остаётся `0.0.0-dev` из `Directory.Build.props`.
  В хэш входов релиза эти аргументы не входят.

## Безопасность

- В финальные образы копируется только `/app/publish`; SDK и исходники
  остаются в промежуточных стадиях.
- `.dockerignore` исключает `.env*` (кроме шаблонов `*.example`), `.git`,
  `obj`/`bin`, `node_modules`, тестовые и e2e-артефакты.
- Финальные .NET-образы запускаются под `USER $APP_UID`; `MediaStorage`
  сохраняет root только для доступа к host bind-mount медиа-каталога.

