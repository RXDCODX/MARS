# AgentMemory: плагин захвата и команды

Вендоренная копия официальной интеграции [rohitg00/agentmemory](https://github.com/rohitg00/agentmemory) без изменений логики.

- Ревизия: `5b7715436af7d7e493171396bb8340b7e38ef4a5` (был `main` на 2026-12-13)
- Источник: `https://github.com/rohitg00/agentmemory/tree/5b7715436af7d7e493171396bb8340b7e38ef4a5/plugin/opencode`
- Лицензия: Apache-2.0, копия — `LICENSE-agentmemory`

## Файлы

| Файл | Назначение |
|---|---|
| `.opencode/plugins/agentmemory-capture.ts` | плагин захвата событий OpenCode |
| `.opencode/commands/recall.md` | команда `/recall` |
| `.opencode/commands/remember.md` | команда `/remember` |
| `.opencode/plugins/LICENSE-agentmemory` | копия Apache-2.0 из корня upstream |

## Обновление

1. Получить SHA последнего коммита `main`: `https://api.github.com/repos/rohitg00/agentmemory/commits/main` (поле `sha`).
2. Скачать по raw-URL с новым SHA: `plugin/opencode/agentmemory-capture.ts`, `plugin/opencode/commands/recall.md`, `plugin/opencode/commands/remember.md` и `LICENSE` (в корне репозитория). Файлы не редактировать локально.
3. Сравнить diff и подставить новый SHA и версии пакетов в этот README.
4. Проверить вендоринг через `git -C . hash-object <файл>` и сверить blob-хеши с upstream: плагин `9bbd34962942c4abfd98c114aa6dc1d9de0ba570`, `recall.md` `de01f0884ca35641d852159be189288861e5238e`, `remember.md` `196fc0043aa2a215aee7c7c8592aebd83fefb18f`, лицензия `cb13c72881997c8ad1662ec42c1484cc15859147`.
5. Версии MCP/демона, SHA ревизии, blob-хеши и лицензия обновляются одним PR.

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

Не дублируйте каталог `plugins/` в ключе `plugins` в `opencode.json`: файлы из него загружаются автоматически, и повторная регистрация даёт двойной захват событий.
