# Скрипты Windows (`scripts/windows`)

PowerShell 5.1. Запускаются из любого каталога — корень репозитория
определяется от расположения самого скрипта. Имена и набор совпадают с
`scripts/unix/*.sh`; паритет проверяется `ScriptsParityTests`.

## Список

| Скрипт | Назначение |
|---|---|
| `build.ps1` | restore / build / publish одного сервиса |
| `check-contracts.ps1` | проверка актуальности контрактов всех сервисов и сгенерированного API в MARS.ClientUi |
| `check-dev-volumes.ps1` | проверка dev-volume mounts в docker-compose.dev.yml |
| `clean.ps1` | очистка артефактов сборки |
| `common.ps1` | общие функции (подключается, не запускается) |
| `coverage.ps1` | локальный замер покрытия .NET; `-Frontend` — покрытие фронтенда, `-All` — то и другое |
| `deploy.ps1` | развёртывание стенда из опубликованных образов GHCR (Pull/Up) |
| `e2e.ps1` | стенд целиком + навигационные тесты клиента |
| `env-sync.ps1` | сверка и пересборка `.env.development`/`.env.production` по шаблону с сохранением значений |
| `format.ps1` | CSharpier format / check |
| `frontend.ps1` | сборка фронтендов (gateway client, MediaStorage) |
| `generate-contracts.ps1` | офлайн-экспорт OpenAPI всех сервисов, merged-схемы, снимки Alerts и перегенерация `src/shared/api` |
| `local.ps1` | локальный запуск сервисов |
| `migrate.ps1` | миграции БД (поиск проекта по design-time factory) |
| `ports.ps1` | пересборка хостовых портов из MARS_PORT_BASE |
| `pr.ps1` | вспомогательные операции с PR |
| `release.ps1` | образы релиза: список, сборка, публикация, тег версии; переиспользование неизменённых образов по хэшу входов, `-ForceBuild` — принудительная сборка |
| `stack.ps1` | стенд на docker compose: up/down/logs/restart |
| `sweep.ps1` | очистка устаревших артефактов/веток |
| `test.ps1` | тесты с фильтрами Microsoft.Testing.Platform |
| `verify.ps1` | fail-fast гейт: формат → правило типов → сборка → тесты |

## Интерактивный ввод

Без аргументов на терминале скрипт открывает общее меню из
`scripts/mars_prompt.py`. Не-TTY stdin, явный аргумент и `MARS_NONINTERACTIVE` с
выключающим значением оставляют прежнее неинтерактивное поведение; переменная
выключает диалог, если её значение не пусто и не равно `0`, `false` или `no`
(регистр не важен). Если Python недоступен, работает запасное нумерованное
меню: варианты печатаются через `Write-Host`, а выбранное значение возвращается
отдельно. `Esc`/`Ctrl-C` в выборе или текстовом вводе завершают скрипт ненулевым
кодом, а «нет» в подтверждении — обычный ответ, после которого скрипт идёт по
отрицательной ветке.

У пункта меню есть короткое описание; заголовок и описание разделены `|`
(`Title|Description`), ни заголовок, ни описание не содержат `|`, а фильтр ищет
совпадение и по заголовку, и по описанию.

## Примеры

```powershell
.\scripts\windows\verify.ps1
.\scripts\windows\test.ps1 -Project MARS.Gateway.Tests -FilterClass "*HealthCheck*"
.\scripts\windows\coverage.ps1 -Frontend
.\scripts\windows\release.ps1 -Action Tag -Version v0.1.0 -Push
.\scripts\windows\deploy.ps1 -Tag v0.1.0
```

## Документация

Общая карта и описание — в [`scripts/README.md`](../README.md). Соглашения запуска
и фильтров тестов — в корневом `AGENTS.md`.