# AgentMemory: плагин захвата и команды

Вендоренная копия официальной интеграции [rohitg00/agentmemory](https://github.com/rohitg00/agentmemory) без изменений логики.

- Ревизия: `5b7715436af7d7e493171396bb8340b7e38ef4a5` (коммит `main` от 2026-12-13)
- Источник: `https://github.com/rohitg00/agentmemory/tree/5b7715436af7d7e493171396bb8340b7e38ef4a5/plugin/opencode`
- Лицензия: Apache-2.0, текст — `https://github.com/rohitg00/agentmemory/blob/5b7715436af7d7e493171396bb8340b7e38ef4a5/LICENSE`

## Файлы

| Файл | Назначение |
|---|---|
| `plugins/agentmemory-capture.ts` | плагин захвата событий OpenCode |
| `commands/recall.md` | команда `/recall` |
| `commands/remember.md` | команда `/remember` |

## Обновление

1. Получить SHA последнего коммита `main`: `https://api.github.com/repos/rohitg00/agentmemory/commits/main` (поле `sha`).
2. Скачать те же три файла по raw-URL с новым SHA (`plugin/opencode/...`).
3. Сравнить diff и подставить новый SHA в этот README.

## Требования к рантайму

- Локальный демон: `npx -y @agentmemory/agentmemory@latest`.
- API: `http://localhost:3111`, viewer: `http://localhost:3113` (переопределяется `AGENTMEMORY_URL`).
- Данные хранятся вне репозитория (`%APPDATA%\agentmemory`); в git ничего не пишется.
- Без запущенного демона захват просто не работает: сетевые вызовы плагина глушатся таймаутами и `try/catch`, сессии OpenCode не ломаются.

## Конфигурация

- MCP-сервер: `.opencode/opencode.json` → `mcp.agentmemory` (тип `local`, команда `npx -y @agentmemory/mcp`, `enabled: true`).
- Команды: `/recall` (поиск по прошлым наблюдениям и урокам), `/remember` (сохранить инсайт).

## Предупреждение

Не добавляйте `agentmemory-capture.ts` в ключ `plugins` в `opencode.json`: плагины из каталога `plugins/` загружаются автоматически, и дублирование даёт двойной захват событий.
