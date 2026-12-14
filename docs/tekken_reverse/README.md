# TEKKEN 8 API — reverse-engineering

Материалы исследования внутреннего HTTP API Tekken 8 (Cosmos/Polaris) и сопутствующих справочников игры.
Основа — дешифрованные сессии HTTP/2, живой захват 14.12.2026, статический анализ
`Polaris-Win64-Shipping.exe` и сверка с мастер-данными из [tekken-tkdata.com](https://tekken-tkdata.com/).

> API неофициальный. Всё описанное — для собственного аккаунта и отладки; токены сессий и Steam-билеты
> в примерах замаскированы. Игровые ToS никто не отменял.

## Статусы

- ✅ подтверждено трафиком или декодированным ответом сервера;
- 🟡 вывод по косвенным данным (бинарник, память, порядок ключей), не проверено на живом ответе;
- ❓ открытый вопрос, нужен новый захват или проверка.

## Документы

| Файл | О чём |
|---|---|
| [01-protocol.md](01-protocol.md) | Сеть, TLS/HTTP2, MessagePack, envelope, rolling session, общий формат `apimanager/run` |
| [02-authentication.md](02-authentication.md) | Вход по Steam-тикету, ответ auth, автоматизация повторной авторизации |
| [03-profile.md](03-profile.md) | Профиль по Tekken ID / userId (601, 604), своя сводка (100), `playStyleData`, ранги/очки, соцданные |
| [04-battle-history.md](04-battle-history.md) | История боёв (2600): фильтры, схема записи, лимит 999, `stageId` |
| [05-leaderboards.md](05-leaderboards.md) | Списки лидеров (2700/2701): типы, фильтры, пагинация `upperRanking` |
| [06-master-data.md](06-master-data.md) | Справочники: полная таблица `charaId`, ранги, стадии, локализация, датасеты tekken-tkdata.com |
| [07-opcodes.md](07-opcodes.md) | Сводная карта опкодов `apimanager/run` |
| [08-capture-decryption.md](08-capture-decryption.md) | Как снять и расшифровать трафик (`SSLKEYLOGFILE`, tshark), разбор ошибок записи |
| [09-gotchas-open-questions.md](09-gotchas-open-questions.md) | Грабли и открытые вопросы |
| [10-evidence-log.md](10-evidence-log.md) | Доказательная база: сессии, живые пробы, результаты проверок |
| [openapi.yaml](openapi.yaml) | OpenAPI 3.1 схема Cosmos API + датасетов tekken-tkdata.com |
| [archive/TEKKEN8_API_RESEARCH.md](archive/TEKKEN8_API_RESEARCH.md) | исходный монолитный текст исследования (для истории; актуальны структурированные документы выше) |

## Оценка полезности материалов

Что оставляем как проверенные факты и основу для клиента/пакета:

- протокол: TLS 1.3 + HTTP/2 + `application/x-msgpack`, двойная упаковка (MessagePack → JSON-строка), rolling `session` ✅;
- аутентификация по Steam-тикету и авто-переавторизация при `result=1` ✅;
- профиль 601/604, пятиугольник `playStyleData` с точными названиями категорий и сабстатов ✅/🟡;
- история боёв 2600 и её фильтры (`battleType`, `playerType`, `charaId`, `enemyCharaId`), 999-потолок ✅;
- лидерборды 2700/2701, фильтры и пагинация ✅;
- полные справочники персонажей, рангов, стадий через датасеты tekken-tkdata.com ✅;
- карта опкодов `apimanager/run` ✅.

Что помечено как непроверенное или шум:

- `tagType` и `highlightFlag` в 2600 — всегда `0`/`false`, смысл не установлен ❓;
- пороги очков на ранг и почему у непрокачанных персонажей `rank=25`/≈197k — не объяснено ❓;
- соответствие букв `A..E` и `a..d` в `playStyleData` категориям — по порядку ключей 🟡;
- `seasonFlag` в лидербордах всегда `true`, его смысл не проверен ❓;
- ETW-захват без `SSLKEYLOGFILE` бесполезен для HTTP/2; папка `captures/` с датой 2026-04-06 относится к GGST, а не Tekken ✅ (шум, в выводах не используем);
- `opcode_scan.csv` содержит ошибки сопоставления, верить только декодированным потокам ✅.

## Быстрый старт

1. Auth: `POST https://cosmos.channel.or.jp/000000/api/user/auth` с `[steamId, ticketHex, 1]` → `{session, backendUserId}`.
2. Далее все вызовы: `POST https://polaris.cosmos.channel.or.jp/025448/api/apimanager/run`
   с телом `[{titleCd:"025448", userId, session, platform:3}, [opcode, jsonPayload]]`.
3. После каждого ответа брать новый `session` из конверта и использовать в следующем запросе.
4. Игрок по Tekken ID: `601 {"polarisId":"..."}`; история боёв: `2600 {...}`; лидерборды: `2700/2701 {...}`.
5. Отправка запросов с токеном запущенной игры ломает её сессию — для автоматизации запускать отдельно.

Подробности — по файлам выше. Исходный монолитный текст исследования остался в `D:\VS\WireMCP\TEKKEN8_API_RESEARCH.md`.
