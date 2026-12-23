# 02. Аутентификация

## Вход ✅

`POST https://cosmos.channel.or.jp/000000/api/user/auth`

```text
[
  { "titleCd": "025448", "userId": "", "session": "", "platform": 3 },
  [ "<steamId decimal>", "<ticketHex>", 0 ]
]
```

В захваченном трафике игры третий элемент — `0` (в `TekkenProfileClient/CosmosSession.cs` отправляется `1`;
по старым заметкам вход с `1` проходил, то есть поле, вероятно, нестрогое — точное назначение не проверено).
Длина `ticketHex` в эталонном запросе — 636 символов (318 байт), запрос весит ~703 байта, ответ ~80 байт.

Проверено 23.12.2026 живым запросом из MARS: с третьим элементом `1` Cosmos отвечает `result=1` и не выдаёт
сессию, с `0` — `result=0`, `session` и `backendUserId`. Отправлять нужно `0`.

Ответ:

```text
[
  { "result": 0, "date": "...", "session": "<token0>" },
  [ 0, [ "<backendUserId>", 0 ] ]
]
```

- `steamId` — 64-битный Steam ID в десятичной строке.
- `ticketHex` — Steam auth ticket в HEX (верхний регистр), выдаётся Steamworks.
- `backendUserId` — внутренний ID игрока (18-значная строка); он же `userId` в заголовке последующих запросов.
- `result != 0` — вход не выполнен; payload обычно `null`/пустой.

Дальше все запросы идут на `https://polaris.cosmos.channel.or.jp/025448/api/apimanager/run`
с rolling-сессией (см. `01-protocol.md`).

## Откуда берётся `ticketHex`

1. **Steamworks (правильный путь).** Запустить свой процесс, инициализировать Steam API с App ID
   Tekken 8 — `1778820`, затем получить тикет:
   - Steamworks.NET: `SteamUser.GetAuthSessionTicket(byte[] ticket, int maxTicket, out uint size, out SteamNetworkingIdentity identity)`
     или `GetAuthTicketForWebApi(identity)`;
   - Facepunch.Steamworks: `SteamUser.GetAuthSessionTicket()` → `AuthTicket.Data`.
   Байты переводятся в HEX: `Convert.ToHexString(ticketBytes)` (игра шлёт верхний регистр).
   Нужны запущенный Steam, залогиненный аккаунт с правами на игру и App ID
   (`steam_appid.txt` с `1778820` рядом с exe или явная инициализация).
2. **Перехват из трафика игры** — `ticketHex` лежит открытым текстом в теле запроса
   `/000000/api/user/auth`. Годится для разовой отладки; тикет короткоживущий и привязан к сессии игры.
3. **Кэш тикета** допустим, но при ошибке auth нужно перевыпустить тикет и повторить.

## Автоматизация повторной авторизации

Алгоритм:

```text
1. Получить ticketHex (Steamworks) + steamId.
2. POST auth (HTTP/2, application/x-msgpack) → token0 + backendUserId.
3. Каждый вызов apimanager/run: брать session из последнего ответа.
4. При result=1: один раз повторить auth (при неудаче — перевыпустить тикет)
   и повторить исходный вызов.
5. Все вызовы сериализовать: один токен — один запрос за раз.
```

Важно:

- Сервер держит одну rolling-цепочку на аккаунт. Внешний запрос с токеном запущенной игры ломает её:
  игра получает `result=1`, отваливается и затем сама вызывает `/000000/api/user/auth`
  (проверено 14.12.2026 в живом захвате). Поэтому автоматизацию запускать **при закрытой игре**;
  параллельная работа даёт «драку» за токен и постоянные дисконнекты.
- В `TekkenProfileClient/CosmosSession.cs` уже есть `AuthenticateAsync(steamId, ticketHex)`
  и ротация `Session` в `CallAsync`; не хватает источника тикета (Steamworks) и обработчика `result=1`.
- `TekkenProfileClient/session.json` хранит rolling-сессию между запусками; `auth.json` (тикет) в репозитории
  отсутствует, поэтому клиент не может переавторизоваться без нового `ticketHex`.

## Ограничения

- Тикет нельзя сгенерировать офлайн — только через Steam.
- Срок жизни тикета и сессии не зафиксированы; рассчитывайте на перевыпуск.
- Частые повторные auth могут упереться в серверные лимиты (не проверено).
- Всё — только для собственного аккаунта.
