# Скрипты Unix (`scripts/unix`)

bash 3.2+. Запускаются из любого каталога — корень репозитория
определяется от расположения самого скрипта. Имена и набор совпадают с
`scripts/windows/*.ps1`; паритет проверяется `ScriptsParityTests`.

## Список

| Скрипт | Назначение |
|---|---|
| `build.sh` | restore / build / publish одного сервиса |
| `check-contracts.sh` | проверка актуальности контрактов всех сервисов и сгенерированного API в MARS.ClientUi |
| `check-dev-volumes.sh` | проверка dev-volume mounts в docker-compose.dev.yml |
| `clean.sh` | очистка артефактов сборки |
| `common.sh` | общие функции (подключается, не запускается) |
| `coverage.sh` | локальный замер покрытия .NET; `--frontend` — покрытие фронтенда, `--all` — то и другое |
| `deploy.sh` | развёртывание стенда из опубликованных образов GHCR (pull/up) |
| `e2e.sh` | стенд целиком и навигационные тесты клиента |
| `env-sync.sh` | сверка и пересборка `.env.development`/`.env.production` по шаблону с сохранением значений |
| `format.sh` | CSharpier format / check |
| `frontend.sh` | сборка фронтендов (gateway client, MediaStorage) |
| `generate-contracts.sh` | офлайн-экспорт OpenAPI всех сервисов, merged-схемы, снимки Alerts и перегенерация `src/shared/api` |
| `local.sh` | локальный запуск сервисов |
| `migrate.sh` | миграции БД (поиск проекта по design-time factory) |
| `ports.sh` | пересборка хостовых портов из MARS_PORT_BASE |
| `pr.sh` | вспомогательные операции с PR |
| `release.sh` | образы релиза: список, сборка, публикация, тег версии; переиспользование неизменённых образов по хэшу входов, `--force-build` — принудительная сборка |
| `stack.sh` | стенд на docker compose: up/down/logs/restart |
| `sweep.sh` | очистка устаревших артефактов/веток |
| `test.sh` | тесты с фильтрами Microsoft.Testing.Platform |
| `verify.sh` | fail-fast гейт: формат → правило типов → сборка → тесты |

## Интерактивный ввод

Без аргументов на терминале скрипт открывает общее меню из
`scripts/mars_prompt.py`. Не-TTY stdin, явный аргумент и `MARS_NONINTERACTIVE` с
выключающим значением оставляют прежнее неинтерактивное поведение; переменная
выключает диалог, если её значение не пусто и не равно `0`, `false` или `no`
(регистр не важен). Если Python недоступен, работает запасное нумерованное
меню: варианты печатаются в stderr, а выбранное значение — в stdout.
`Esc`/`Ctrl-C` в выборе или текстовом вводе, а также `Ctrl-D`/конец ввода в
нумерованном меню завершают скрипт ненулевым кодом; «нет» в подтверждении —
обычный ответ, после которого скрипт идёт по отрицательной ветке.

У пункта меню есть короткое описание; заголовок и описание разделены `|`
(`Title|Description`), ни заголовок, ни описание не содержат `|`, а фильтр ищет
совпадение и по заголовку, и по описанию.

## Примеры

```bash
./scripts/unix/verify.sh
./scripts/unix/test.sh --project MARS.Gateway.Tests --filter-class '*HealthCheck*'
./scripts/unix/coverage.sh --frontend
./scripts/unix/release.sh --action tag --version v0.1.0 --push
./scripts/unix/deploy.sh --tag v0.1.0
```

## Документация

Общая карта и описание — в [`scripts/README.md`](../README.md). Соглашения запуска
и фильтров тестов — в корневом `AGENTS.md`.