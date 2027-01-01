# AGENTS.md

MARS — набор .NET 11 микросервисов с RabbitMQ и YARP Gateway. Монолит находится в отдельном репозитории `MARS_old`; его пути и старые инструкции здесь неприменимы.

## graphify

This project has a knowledge graph at graphify-out/ with god nodes, community structure, and cross-file relationships.

When the user types `/graphify`, use the installed graphify skill or instructions before doing anything else.

Rules:
- When graphify-out/graph.json exists, run `graphify query "<question>"` before your first grep, search or source-file read for a codebase question, and put this rule in every subagent prompt that explores code. Read raw files only for lines the graph or an earlier read already located. Use `graphify path "<A>" "<B>"` for relationships and `graphify explain "<concept>"` for focused concepts. These return a scoped subgraph, usually much smaller than GRAPH_REPORT.md or raw grep output.
- Dirty graphify-out/ files are expected after hooks or incremental updates; dirty graph files are not a reason to skip graphify. Only skip graphify if the task is about stale or incorrect graph output, or the user explicitly says not to use it.
- If graphify-out/wiki/index.md exists, use it for broad navigation instead of raw source browsing.
- Read graphify-out/GRAPH_REPORT.md only for broad architecture review or when query/path/explain do not surface enough context.
- After modifying code, run `graphify update .` to keep the graph current (AST-only, no API cost).
- A committed graphify-out/graph.json is rewritten whole on every build, so a large diff to it in a pull request is expected. Do not flag it as churn or suggest skipping the graph rebuild or its hooks.

## Быстрый старт

Основные команды собраны в `scripts/windows` (PowerShell 5.1) и `scripts/unix` (bash 3.2+). Имена скриптов совпадают; карта — `scripts/README.md`.

```powershell
.\scripts\windows\verify.ps1
.\scripts\windows\test.ps1 -Project MARS.Shared.Tests -FilterClass "*HealthCheck*"
```

```bash
./scripts/unix/verify.sh
./scripts/unix/test.sh --project MARS.Shared.Tests --filter-class '*HealthCheck*'
```

Полезные прямые команды для точечной проверки:

```bash
dotnet build src/MARS.X/MARS.X.csproj -c Release
dotnet test tests/MARS.X.Tests/MARS.X.Tests.csproj -c Release
dotnet csharpier format . && dotnet csharpier check .
```

Для миграций найди фактический `.csproj`, который содержит `DbContext` и его `*DbContextFactory`. Фабрика может находиться в отдельном проекте `Infrastructure` сервиса, например под `Data/DesignTime/`; не предполагай фиксированный суффикс или расположение по имени проекта. Скрипты `scripts/windows/migrate.ps1` и `scripts/unix/migrate.sh` принимают имя сервиса и находят проект по наличию design-time factory.

- Для Gateway UI: `cd src/MARS.ClientUi && corepack enable && yarn install --immutable && npx tsc -b --noEmit && yarn test && yarn build`.
- UI хранилища: Razor Pages + vanilla JavaScript в `src/MARS.MediaStorage/MARS.MediaStorage.Host/Pages/Storage` и `StorageUiAssets`; отдельная Node/npm-сборка не нужна. Проверяй `MARS.MediaStorage.Host` и `MARS.MediaStorage.Tests`.
- Для локального покрытия и анализа пробелов используй skill `mars-coverage`; каноническая реализация — `.github/scripts/coverage-local.ps1`.
- Тестовые проекты используют Microsoft.Testing.Platform. Не передавай VSTest `--filter`: фильтры MTP идут после `--` (`--filter-class`, `--filter-method`, `--filter-namespace`, `--filter-trait`). Подробности — в `dotnet-test-run`.
- Параллельный прогон решения локально по умолчанию выключен: Testcontainers и фоновые потоки могут ломать завершение тестового хоста. Используй скрипты репозитория и их штатные настройки.

## Рабочий процесс

1. Перед первой правкой создай отдельную ветку: `feat/*`, `fix/*`, `chore/*` или `docs/*`.
2. Работай небольшими логическими шагами через TDD (Red → Green → Refactor) — см. раздел «TDD (Test-Driven Development) — ОБЯЗАТЕЛЬНО».
3. Перед отправкой запусти `scripts/windows/verify.ps1` или `scripts/unix/verify.sh` (они согласуют порядок форматирования, сборки и тестов). Для точечной проверки используй `dotnet-test-run`; для затронутого frontend запусти его typecheck/tests/build.
4. Запушь только свою ветку и открой PR в `main`. Не пушь напрямую в `main`, не мержи PR и не удаляй ветку.
5. PR должен объяснять: **Что**, **Зачем**, **Как**, **Проверка**, **Скриншоты** (если затронут UI), **Миграция и откат** (если применимо), **Сквозные правки**. Не заполняй разделы формально: укажи реальные команды и тесты.
6. Перед завершением проверь полный diff и остаточные ссылки на переименованные/удалённые символы, ключи, порты и файлы.
7. **Обязательное правило завершения работы:** задача считается выполненной только после того, как ветка запушена и открыт PR в `main`. Не оставляй изменения только в локальной ветке и не завершай работу без PR. Даже для небольших правок (документация, конфигурация, точечные фиксы) создавай ветку `feat/*`/`fix/*`/`chore/*`/`docs/*`, коммить, пушь и открывай PR — прямые изменения в `main` запрещены.

### Скриншоты UI-изменений

- Любое изменение, видимое пользователю (страница, компонент, стиль, состояние, текст интерфейса), сопровождается в PR скриншотами: изменённые и добавленные компоненты и их реальный рендер на странице.
- Прикладывай пары «до/после» и общий вид страницы, где компонент появляется, а не только вырезанный фрагмент.
- Для состояний, которые не видны на одном кадре (загрузка, ошибка, пустое состояние, узкая ширина/мобильный вид, тёмная тема), прикладывай отдельные скриншоты или короткую запись.
- Правило распространяется на `src/MARS.ClientUi` и на Razor UI хранилища (`src/MARS.MediaStorage/MARS.MediaStorage.Host/Pages/Storage` и `StorageUiAssets`).
- Исключение: правки, не меняющие визуальный результат (только типы, рефакторинг без изменения разметки, стилей и текстов интерфейса). Исключение нужно явно указать в PR, а не молча пропускать раздел.
- Скриншоты снимаются с реально запущенного приложения (например, через skill `webapp-testing` и Playwright или браузер), а не рисуются как макет.
- Скриншоты обязаны быть видны в самом PR: вставляй markdown-картинки `![...](...)` с URL вложения `github.com/user-attachments/assets/...` или с raw-URL файла из `docs/screenshots/<тема>/`. Локальный путь в тексте PR скриншотом не считается.
- Файлы конкретного PR не коммитятся в репозиторий: храни их вне репозитория (например, во временном каталоге) и прикладывай вложением к PR через веб-интерфейс GitHub — у `gh` загрузки вложений нет. Исключение — существующий каталог `docs/screenshots/`, где PNG уже отслеживаются git: если приложить вложение через веб-интерфейс нельзя (агент без браузера), положи PNG в `docs/screenshots/<тема>/` и вставь их в PR по raw-URL. Если недоступны оба способа, явно опиши блокер в PR и в ответе и не обозначай раздел «Скриншоты» как выполненный.

### Worktree

- Новую работу (правки, эксперименты, параллельные задачи, субагенты) веди в отдельном worktree, а не в основном checkout: `git worktree add ../worktrees/<тип>/<slug> -b <тип>/<slug> origin/main`, где `<тип>` — `feat`/`fix`/`chore`/`docs`.
- Одновременно для этого проекта допускается **не более пяти worktree**, считая основной checkout (`git worktree list` — не больше пяти строк). Перед созданием нового проверь текущий список.
- Лимит исчерпан — переиспользуй существующий worktree вместо создания шестого: если его ветка уже смержена и PR закрыт, переключи её на свежую ветку от `origin/main`; если ветка ещё в работе, продолжай в ней.
- Удаляй только свои worktree и только после мержа PR: `git worktree remove <путь>` (для брошенных — с `--force` после проверки, что незакоммиченных изменений нет). Чужие worktree и их незакоммиченные изменения не трогай.
- В основном checkout не веди параллельную работу и не переноси туда изменения из worktree.

## TDD (Test-Driven Development) — ОБЯЗАТЕЛЬНО

Разработка ведётся через поведенческий TDD: тест описывает наблюдаемое поведение через публичную границу (результат, состояние, HTTP/gRPC-ответ, событие), а не внутренние вызовы и приватные методы. Моки — только на внешних границах.

1. **Red**: сначала пишется падающий тест, описывающий требуемое поведение. Допустимы минимальные сигнатуры/заглушки, чтобы проект собрался и тест падал на проверке поведения, а не на компиляции.
2. **Green**: затем реализуется минимальный код, чтобы тест прошёл.
3. **Refactor**: рефакторинг, не меняющий поведение, только на зелёных тестах.

Правила:
- Любая новая функциональность или исправление бага начинается с теста (багфикс — с падающего регрессионного теста); коммит без тестов не допускается.
- Исключения: документация, конфигурация без логики, чистый рефакторинг без изменения поведения, сгенерированный код. Исключение явно указывается в PR.
- Правило распространяется на весь код репозитория: C#/.NET-сервисы, frontend (`src/MARS.ClientUi`, Razor UI хранилища) и скрипты.
- В цикле Red → Green → Refactor запускай только быстрые точечные тесты затронутого участка (фильтр MTP по классу/методу, один файл Vitest); перед PR — полный `verify.ps1`/`verify.sh` по пункту 3 «Рабочего процесса». Примеры запуска — в `dotnet-test-run` и `mars-clientui-frontend`.
- Тесты размещаются в `tests/MARS.<Service>.Tests` (интеграционные — `tests/MARS.<Service>.Integration.Tests`), frontend-тесты ClientUi — рядом с компонентами в `src/MARS.ClientUi`, тесты UI хранилища — в `tests/MARS.MediaStorage.Tests`.
- Для backend-тестов используй skill `backend-test-helpers`; для запуска и фильтрации — `dotnet-test-run`, для frontend — `mars-clientui-frontend`.

## Архитектурные инварианты

- **Обязательное правило для всех новых и затрагиваемых рефакторингом проектов:** перед созданием, разделением, объединением, перемещением или переименованием `.csproj` загрузи и соблюдай skill `mars-project-structure`. Он задаёт обязательную схему имён, критерии границ проектов и направление зависимостей; правило применяется и при рефакторинге существующих проектов, а не только при создании новых.
- Идентичность проектов, их границы и направление зависимостей определяет `mars-project-structure`; соглашения реализации C#/.NET и frontend — `mars-code-conventions`.
- Общие константы: все `public`/`internal` `const` из `src` живут в `MARS.Shared.Constants`. Приватные/локальные `const` остаются в типе. `static readonly` переносится туда только если это общее неизменяемое значение (например, `TimeSpan`, массивы, строки), по ревью. Любая сборка может ссылаться на `MARS.Shared.Constants`; сама она не ссылается на другие проекты. Правило контролируется архитектурным тестом и `Directory.Build.props` (автоматическая ссылка).
- Общие версии NuGet задаются в корневом `Directory.Packages.props`; в `.csproj` у `PackageReference` не должно быть `Version` (CPM / NU1008).
- Общие свойства сборки и анализаторы задаются в `Directory.Build.props`. Не копируй их в отдельные проекты без необходимости.
- Тестовый проект `tests/MARS.<Service>.Tests` ссылается на необходимые production-проекты сервиса (Domain, Application, Api, Infrastructure и другие — там, где они существуют); не создавай отсутствующие логические разделения только ради тестовых ссылок. Тяжёлые интеграционные тесты живут в соседнем `tests/MARS.<Service>.Integration.Tests`; оба проекта добавляются в `MARS.slnx` и матрицу `tests` в `.github/workflows/ci.yml`. `MARS.TestKit` — библиотека, не тестовый проект.
- Любая работа с БД в тестах выполняется против PostgreSQL из Testcontainers и настоящих миграций. Не используй EF InMemory или SQLite. Для RabbitMQ/Wolverine и других сервисных зависимостей поднимай реальный контейнер (Testcontainers) или реальный host на loopback-порту; не требуй запущенного compose-стенда и не читай `.env` в тестах.
- **Интеграционные тесты обязательны до границы секретов или действия пользователя.** При добавлении или изменении интеграции с другим сервисом (MARS или внешним) пиши интеграционный тест, проходящий максимально глубоко без секретов: реальный host, реальный клиент, PostgreSQL/RabbitMQ в Testcontainers, явная тестовая конфигурация. Отсутствие `.env` не причина отказаться от теста. Заглушка допустима только за границей, где продолжение требует реального секрета из `.env`, входа/OAuth пользователя, физического устройства или иного действия пользователя; в этом случае в тесте и `docs/development/integration-tests.md` фиксируется конкретный блокер, а тесты до границы всё равно остаются. Если внешний сервис доступен без `.env` и действия пользователя (например, YouTube через `yt-dlp`), живой тест обязателен в обычном прогоне, а `Assert.Skip` допустим только при недоступности сети/сервиса/бинарника с конкретной причиной. Матрица охвата — `docs/development/integration-tests.md`, она проверяется мета-тестом. Подробности — `backend-test-helpers`.
- В тестах передавай `TestContext.Current.CancellationToken` во все async API, где есть соответствующая перегрузка.
- Протоколы `.proto` и межсервисные контракты находятся в `src/MARS.Shared/MARS.Shared.Contracts` и в подпроектах `MARS.Shared.Contracts.<Получатель>` (например, `MARS.Shared.Contracts.Alerts`, `MARS.Shared.Contracts.Scoreboard`). Направление «ИЗ сервиса => В сервис» фиксируется в XML-doc DTO и в имени подпроекта-получателя. REST-контракты (DTO + клиентский интерфейс) живут в `MARS.Shared.Contracts.<Сервис>.Rest`. Исключение из общего правила gRPC: MARS.AudioController работает только на Windows-хосте вне Docker и общается по REST через `IAudioControllerClient` из `MARS.Platform.Infrastructure.Http`. Shared-контрактам разрешено ссылаться на Domain-проекты-«листья» без собственных зависимостей (как `MARS.WaifuGacha.Domain`), чьи сущности используются как Database Entities; усечённые копии-«пустышки» запрещены — контракт несёт все поля домена, обогащение денормализованных связей (например, `TwitchUser`) выполняется на границе отправителя. Производные display-поля (`Avatar`, `Color`, `DisplayName`, `HostColor`, `HostDisplayName`) не хранятся в DTO, если они выводятся из связанной сущности — они читаются из `TwitchUser`/`Husband.TwitchUser` на стороне клиента или хендлера. Дублирование доменных сущностей (Husband/Waifu/Fumo/Frog/MikuModule/TwitchUser) в других сервисах запрещено — доступ только через REST-контракт сервиса-владельца. gRPC, RabbitMQ и YARP имеют централизованные точки регистрации — см. skill `mars-infrastructure`.
- Не добавляй секреты в репозиторий, launch-профили, примеры конфигурации или логи. Настоящие `.env.*` файлы не коммитятся.
- Скрипты в `scripts/windows` и `scripts/unix` должны иметь одинаковые имена и эквивалентное поведение. Паритет проверяется тестами.

## Логирование бизнес-активностей

- Бизнес-активности логируются через `IBusinessActivityLogger` из
  `MARS.Shared.Kernel.Observability`, а не напрямую через `ILogger`.
  Используй стабильные `Category` и `Action` в kebab-case, `Outcome`, короткий
  русский `Summary`; `ServiceName` и trace ID добавляет Serilog. Формат записи:
  `[MARS.<Service>][DisplayName] ...`.
- Одна запись на авторитетный переход состояния. Не дублируй её на каждом
  REST/gRPC/SignalR входе.
- Не логируй секреты, токены, verification/OAuth codes, значения environment
  variables, произвольные DTO, URL и идентификаторы как Loki labels. Actor IDs и
  тексты остаются полями записи, а не labels. Тексты сообщений логируются только
  при явной необходимости и только для внутренней панели.
- Нормальный бизнес-отказ — `Information + Rejected`; системная ошибка —
  `Error + Failed`.
- Подробности и примеры — в `docs/architecture/business-activity-logging.md`.

## Документация

- Вся проектная документация живёт в `docs/`. Жёсткие правила создания, описания и хранения документов задаёт `docs/README.md` — это обязательный стандарт: создание, существенное обновление, переименование, перенос и удаление документа выполняются только по нему; при расхождении с другими файлами действует `docs/README.md`.
- Кратко из стандарта: документ кладётся только в подпапку `docs/` по области (`architecture/`, `development/`, `services/`, `research/`), имя — `kebab-case.md`, один `#`-заголовок, вводный абзац с назначением и источником истины, блок `> **Статус:**` — у исследований, незавершённых планов и исторических записей; документ вносится в индекс `docs/README.md` и `README.md` своей подпапки **той же правкой**. Секреты, токены и значения переменных окружения в документации запрещены; в примерах `.env` только имена ключей.
- Хранение: изменение поведения, конфигурации или эксплуатационной процедуры — обновить соответствующий документ в той же ветке и PR; при расхождении истина — код, конфигурация, workflow и тесты. Завершённые планы, разовые ревью и материалы миграции из `docs/` удаляются (история — git). При переименовании/переносе/удалении обнови все ссылки, включая индекс, `README.md` подпапки и упоминания за пределами `docs/`.
- `docs/research/` и `docs/screenshots/` — материалы (исследования и история UI), не текущая спецификация; `docs/commands/` — данные для тестов, не документация.

## Стиль и качество

- Следуй существующему стилю C# и TypeScript в ближайшем проекте; не вводи локальные конвенции без причины.
- Методы должны иметь ясные имена, небольшую ответственность и явные зависимости. Не применяй механически правило «один return» там, где оно ухудшает читаемость или поток управления.
- Ошибки не проглатывай: сохраняй контекст, логируй на правильной границе и возвращай согласованный результат/статус.
- Не создавай скрытые сетевые, файловые или контейнерные побочные эффекты в конструкторах. Внешние клиенты должны быть заменяемыми интерфейсами/фабриками.
- Не добавляй временные обходы для тестов, которые не отражают production-поведение.

## CI и форматирование

- Источники истины: `.github/workflows/ci.yml`, `.github/workflows/auto-format.yml`, `.github/workflows/release-microservices.yml`. Не копируй сюда матрицы, даты замеров покрытия или подробное описание шагов CI.
- CI проверяет PR в `main`; новый тестовый проект без записи в матрице не будет проверяться.
- `auto-format.yml` запускается на push в `main` и на PR в `main`. На PR он работает read-only и предупреждает о расхождениях. На push в `main` он делит файлы с несколькими типами и запускает CSharpier; при наличии изменений открывает PR `chore/auto-format` (требуется секрет `AUTO_FORMAT_TOKEN`, иначе падает громко). Прямой amend/force-push в `main` невозможен из-за защиты ветки. Форматируй локально до пуша: `dotnet csharpier format .`.
- Порог покрытия и условия запуска определяются актуальными workflow и `.github/scripts/coverage-gate.py`; не делай выводов по старым цифрам из заметок.

## Skills

Подробные процедуры загружай по необходимости, не дублируй их в этом файле:

| Skill | Когда использовать |
|---|---|
| `mars-project-structure` | Обязательные имена проектов, границы, создание/разделение/объединение/перемещение/переименование csproj |
| `dotnet-test-run` | Запуск/фильтрация тестов и разбор вывода MTP |
| `backend-test-helpers` | Написание .NET-тестов, фикстуры, PostgreSQL, CancellationToken |
| `mars-coverage` | Локальное покрытие, CI gate, анализ непокрытых методов и известные ловушки |
| `mars-code-conventions` | Соглашения реализации C#/.NET, тестирования и frontend внутри существующих проектов |
| `mars-infrastructure` | PostgreSQL, миграции, RabbitMQ, gRPC, YARP, Docker, порты и локальный запуск |
| `rabbitmq-pubsub-events` | Типизированные pub/sub события Wolverine: контракты, публикация, листенеры, имена exchange/очередей, DLQ |
| `mars-repo-maintenance` | Сквозные изменения, скрипты, env-файлы, CI-матрицы и безопасный sweep |
| `gateway-route-add` | Добавление внешнего маршрута YARP |
| `mars-grpc-service-clients` | Межсервисные typed gRPC-контракты, провайдеры, `IMarsGrpcClient`, статусы и порты |
| `frontend-type-check` | Проверка и сборка UI хранилища (npm) |
| `mars-clientui-frontend` | Правила работы с `src/MARS.ClientUi` (React/Vite/TS) и обязательное использование frontend-скиллов |
| `build-for-good-ux` | UX-состояния, обратная связь и доступность |
| `obs-widget-design` | Компоненты для OBS-виджетов: весь кадр источника, адаптивность к растяжению, крупный шрифт |
| `make-no-mistake` | Финальная самопроверка по отдельному запросу |
| `graphify` | Запросы к графу знаний репозитория |
| `webapp-testing` | Скриншоты UI-изменений и проверка интерфейса в реальном браузере (Playwright); skill устанавливается глобально, в репозитории его нет |

Skills для opencode и mimocode хранятся зеркально в `.opencode/skills/` и `.mimocode/skills/`. При изменении существующего skill обновляй обе копии.

## Источники истины и устаревшие материалы

При расхождении доверяй коду и конфигурации: `README.md`, `MARS.slnx`, `Directory.Build.props`, `Directory.Packages.props`, `global.json`, `docker-compose*.yml`, актуальным workflow и `src/MARS.Shared`.

- `.mimocode/plans/` — перенесённые из монолита исторические планы; их пути и команды не считать актуальной спецификацией.
- `src/MIGRATION_CHECKLIST.md` — исторический статус переноса, не архитектурный контракт.
- Для задач по графу сначала используй skill `graphify`; обновляй граф после изменений кода, если он присутствует в рабочем checkout.
