# AgentMemory: плагин захвата и команды

Вендоренная копия официальной интеграции [rohitg00/agentmemory](https://github.com/rohitg00/agentmemory) без изменений логики.

- Ревизия: `5b7715436af7d7e493171396bb8340b7e38ef4a5` (коммит `main` от 2026-12-13)
- Источник: `https://github.com/rohitg00/agentmemory/tree/5b7715436af7d7e493171396bb8340b7e38ef4a5/plugin/opencode`
- Лицензия: Apache-2.0, копия — `LICENSE-agentmemory`

## Файлы

| Файл | Назначение |
|---|---|
| `plugins/agentmemory-capture.ts` | плагин захвата событий OpenCode |
| `commands/recall.md` | команда `/recall` |
| `commands/remember.md` | команда `/remember` |

## Обновление

1. Получить SHA последнего коммита `main`: `https://api.github.com/repos/rohitg00/agentmemory/commits/main` (поле `sha`).
2. Скачать те же три файла по raw-URL с новым SHA (`plugin/opencode/...`). Файлы не редактировать локально.
3. Сравнить diff и подставить новый SHA и версии пакетов в этот README.
4. Проверить вендоринг: `git -C . hash-object .opencode/plugins/agentmemory-capture.ts` и сверить blob-хеш с файлом из upstream (сейчас `9bbd34962942c4abfd98c114aa6dc1d9de0ba570`).
5. Версии MCP/демона, SHA плагина и blob-хеш обновляются одним PR.

## Требования к рантайму

- Локальный демон: `npx -y @agentmemory/agentmemory@0.9.35`.
- API: `http://localhost:3111`, viewer: `http://localhost:3113`.
- `AGENTMEMORY_URL` переопределяет адрес, который используют плагин и MCP-сервер; на порт viewer (`3113`) она не влияет.
- Данные хранятся вне репозитория (`%APPDATA%\agentmemory`); в git ничего не пишется.
- Без запущенного демона захват просто не работает: сетевые вызовы плагина глушатся таймаутами и `try/catch`, сессии OpenCode не ломаются.

## Побочные эффекты

- Плагин в каждой сессии добавляет в системный промпт блок инструкций AgentMemory.
- Промпты и вывод инструментов (срезы до ~8000 символов) отправляются в локальное хранилище демона.
- Без запущенного демона данные не пишутся, но блок инструкций про инструменты `memory_*` всё равно попадает в промпт.

## Конфигурация

- MCP-сервер: `.opencode/opencode.json` → `mcp.servers.agentmemory` (схема V2; тип `local`, команда `npx -y @agentmemory/mcp@0.9.35`).
- Команды: `/recall` (поиск по прошлым наблюдениям и урокам), `/remember` (сохранить инсайт).

## Предупреждение

Не добавляйте `agentmemory-capture.ts` в ключ `plugins` в `opencode.json`: плагины из каталога `plugins/` загружаются автоматически, и дублирование даёт двойной захват событий.
