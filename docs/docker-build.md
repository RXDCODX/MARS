# Сборка Docker-образов

Устройство и команды сборки образов MARS: общие слои `restore`/`shared`,
BuildKit cache mounts, пересборка одного сервиса и проверка без изменения
поведения dev/prod-стендов. Источник истины — `src/**/Dockerfile`,
`docker-compose*.yml`, `.github/workflows/release-microservices.yml` и тесты
`tests/MARS.Gateway.Tests/DockerBuildCacheTests.cs`.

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

## Кэш и CI

- Локально BuildKit хранит и слои, и cache mounts. Не запускайте
  `docker builder prune` без предупреждения: это удалит общий кэш restore и
  shared-сборок для всех сервисов.
- В релизном workflow каждый сервис собирается отдельной задачей со своим
  GHA-кэшем `scope=${{ matrix.service }}`; cache mounts в GHA не экспортируются,
  но слои `restore`/`shared` попадают в обычный layer cache этого сервиса.
- `VERSION` и `SHA` передаются build-аргументами и попадают в `shared` и
  `publish`; без них версия остаётся `0.0.0-dev` из `Directory.Build.props`.

## Безопасность

- В финальные образы копируется только `/app/publish`; SDK и исходники
  остаются в промежуточных стадиях.
- `.dockerignore` исключает `.env*` (кроме шаблонов `*.example`), `.git`,
  `obj`/`bin`, `node_modules`, тестовые и e2e-артефакты.
- Финальные .NET-образы запускаются под `USER $APP_UID`; `MediaStorage`
  сохраняет root только для доступа к host bind-mount медиа-каталога.

