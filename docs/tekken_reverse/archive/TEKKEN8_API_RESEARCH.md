# TEKKEN 8 API: профиль игрока, статистика и ранкед

> Исследование по материалам репозитория WireMCP: дешифрованные HTTP/2-сессии, экспортированные объекты, клиент `TekkenProfileClient` и статический анализ `Polaris-Win64-Shipping.exe`.
>
> Документ дополняет `TEKKEN_CLIENT_SERVER_INTERACTION.md` и не заменяет его.
>
> **Легенда статусов**
> - ✅ подтверждено реальным трафиком (или декодированным ответом сервера);
> - 🟡 косвенные данные: один источник, вывод по размеру/строке бинарника, не проверено на живом ответе;
> - ❓ открытый вопрос, требуется новый capture.

Сессии, тикеты и персональные идентификаторы в примерах замаскированы. Полные токены не публикуются: `session` — это фактически краткоживущий bearer-токен.

---

## 0. TL;DR

1. Бэкенд игры — **Cosmos/Polaris** (`*.cosmos.channel.or.jp`, `titleCd=025448`), прикладной протокол — **HTTP/2 + MessagePack**, транспорт — **TLS 1.3**. ✅
2. Каждый ответ сервера содержит **новый `session` (rolling nonce)**; следующий запрос обязан использовать его, иначе `result=1` и пустой payload. ✅
3. Вход — по **Steam auth ticket** (`ticketHex`), который нельзя сгенерировать офлайн. ✅
4. **Профиль любого игрока по Tekken ID** (`polarisId` = Tekken ID без дефисов) отдаёт opcode **601**. В ответе есть `playStyleData` (пятиугольник), `mainCharaRank`, `mainCharaRankPoint`, `tekkenPower`. ✅
5. **Пятиугольник** — это `playStyleData` из 20 значений: **5 групп × 4 сабстата**, каждое 0–25. Сумма четырёх сабстатов группы = ось радара 0–100. ✅ (структура), 🟡 (имена групп).
6. **Ранкед-очки** на персонажа (`charaBattleList: [{charaId, rank, rankPoint}]`) и счётчики боёв приходят в **собственной сводке** (opcode **100**). Для чужого игрока в профиле 601 есть только очки главного персонажа. ✅
7. **Последние игры** отдаёт opcode **2600** (`replayDetailList`) по Tekken ID (`polarisId`): оба участника, результат, ранг, Tekken Power, стадия, время боя. Проверено живым захватом 14.12.2026. ✅

---

## 1. Источники и доказательная база

| Источник | Что даёт |
|---|---|
| `decrypt_captures/tekken_decrypt_capture_20260313_181920/capture_fixed.pcapng` + `sslkeys.log` | рабочая дешифрованная сессия: 1860 HTTP/2-кадров, все ответы ниже |
| `exported_http2/` (≈270 объектов) | тела HTTP/2-запросов и ответов; в т.ч. полный профиль JINJER и сводка своего аккаунта |
| `opcode_scan.csv` | агрегированная карта opcode → payload, **есть ошибки**, см. §4.3 |
| `TEKKEN_CLIENT_SERVER_INTERACTION.md` | предыдущая сводка по протоколу и auth |
| `TekkenProfileClient/` | рабочий C# клиент: auth, profile по `userId`, profile по Tekken ID |
| `profile_jinjer.json`, `profile_response_hex.txt` | сохранённый JSON профиля и сырой MessagePack-envelope |
| `H:\SteamLibrary\steamapps\common\TEKKEN 8\Polaris\Binaries\Win64\Polaris-Win64-Shipping.exe` | имена JSON-полей, UI-текст-иды, replay-шаблоны URL, классы Polaris/Diarkis |
| живой захват 14.12.2026 (временная папка `%TEMP%\opencode\tekken_live_20261214`, вне репозитория) | проверка на реальной игре: Steam + `SSLKEYLOGFILE`, opcode 2600 (история боёв по Tekken ID), 2600-фильтры, 2700/2701 (списки лидеров и пагинация) |
| память `Polaris-Win64-Shipping.exe` (чтение через `ReadProcessMemory`) | мастер-таблица персонажей и таблица локализации → соответствие `chr_XXXX` ↔ имя (см. §5.7) |
| **tekken-tkdata.com** («Polaris TK Database») | датасеты мастер-данных игры в JSON: персонажи, ранги, стадии, локализация, мувлисты. Как получить см. ниже |

Проверка opcode выполнялась не по порядку файлов, а по TCP-потокам: для каждого потока бралось тело запроса и ответа, они декодировались из MessagePack. Это устранило ошибки «соседнего» сопоставления, которые возможны при простом чтении экспортированных объектов по порядку.

### 1.1 Датасеты tekken-tkdata.com

Сайт «Polaris TK Database» отдаёт мастер-данные игры обычными JSON-файлами; reverse-инжинирить pak и память для справочников не нужно. Схема путей:

```text
https://tekken-tkdata.com/data/GameVersions.json
https://tekken-tkdata.com/data/<version>/fbsdata/<dataset>.json
https://tekken-tkdata.com/data/<version>/localize/loc_en.json
```

`GameVersions.json` на 14.12.2026: `latest = "3.03.01"` (есть также 3.02.01 и 3.01.01).

Полезные dataset'ы:

| Файл | Содержимое |
|---|---|
| `fbsdata/character_list.json` | `character_code` (`chr_XXXX`), `full_name_key`, `is_playable`, `is_selectable`, `sort_order` |
| `fbsdata/rank_list.json` | три группы рангов: `rank` → `text_key`/`name` |
| `fbsdata/stage_list.json` | `stage_code` (`stg_XXXX`), `stage_name_key`, `level_name`, флаги онлайна/ранкеда |
| `fbsdata/jukebox_list.json`, `customize_item_*_list.json` | музыка и предметы кастомизации |
| `localize/loc_en.json` | плоский словарь текст-ключ → строка (имена персонажей, рангов, стадий и т.д.) |
| `motbin/*` | мувлисты (не относится к HTTP API) |

Имена не пересекаются с API один-в-один: API отдаёт `chr_XXXX`/`stg_XXXX`/номер ранга, а человекочитаемые названия берутся из этих датасетов.

---

## 2. Сетевая модель

### 2.1 Хосты ✅

Из DNS-ответов дешифрованной сессии:

| Хост | IP | Назначение |
|---|---|---|
| `cosmos.channel.or.jp` | `35.186.241.36` | bootstrap/auth (`/000000/api/...`) |
| `polaris.cosmos.channel.or.jp` | `34.36.123.7` | игровой API (`/025448/api/...`) |
| `shared.steamstatic.com` | CDN | картинки предметов Steam |

`get_env_v3` (REST и opcode 256) возвращает ровно эти два базовых URL:

```json
[0, "https://cosmos.channel.or.jp/", "https://polaris.cosmos.channel.or.jp/"]
```

### 2.2 Транспорт ✅

- TLS 1.3 поверх TCP 443, после расшифровки — HTTP/2.
- User-Agent: `Pola/473324 (Cosmos 0.3.0; W64)`.
- Content-Type: `application/x-msgpack`.
- `titleCd`: `025448` (Tekken 8), `platform`: `3` (PC/Steam). В соцданных других игроков встречаются платформы `8` и `9` (консоли, точные значения не проверены).
- WebSocket-кадров в этой сессии: 0. Порт 7000: 0 пакетов.
- Проверка на том же PCAP: `http2_without_keylog = 0`, `http2_with_keylog = 1860`.

### 2.3 Что не относится к HTTP API 🟡

- В бинарнике есть **Diarkis** (matchmaking/P2P): `IDiarkisMatchMakerDelegate`, `DiarkisModuleP2p`, `PushBattleConfirm` и т.п.
- Там же есть шаблон **WebSocket для лобби**: `wss://polaris-sync-dev-025448-lobby-001.cosmos.channel.or.jp:18800` (dev-хост; прод-хост не пойман).
- ETW-capture от 12.03 показывает UDP-инкапсуляцию/ESP (IPsec/VPN), то есть боевой трафик идёт мимо HTTP-API.
- UE-реплеи стримятся по HTTP: `/Script/HttpNetworkReplayStreaming`, шаблоны `/replay/<id>/...` (см. §10).

---

## 3. Протокол

### 3.1 Envelope ✅

Запрос `apimanager/run`:

```text
[
  { "titleCd": "025448", "userId": "<backendUserId>", "session": "<session>", "platform": 3 },
  [ <opcode:int>, "<json-payload-string>" ]
]
```

Ответ:

```text
[
  { "result": <int>, "date": "YYYY/MM/DD HH:MM:SS", "session": "<newSession>" },
  0,
  "<json-payload-string>",
  ""
]
```

- `result=0` — успех; `result=1` — как правило, протухшая/чужая сессия.
- Тело ответа всегда «двойная упаковка»: MessagePack-массив, внутри которого лежит JSON-строка.

### 3.2 Аутентификация ✅

`POST https://cosmos.channel.or.jp/000000/api/user/auth`

```text
[
  { "titleCd": "025448", "userId": "", "session": "", "platform": 3 },
  [ "<steamId decimal>", "<ticketHex>", 1 ]
]
```

Ответ:

```text
[
  { "result": 0, "date": "...", "session": "<token0>" },
  [ 0, [ "<backendUserId>", 0 ] ]
]
```

- `steamId` — 64-битный Steam ID в десятичной строке.
- `ticketHex` — Steam auth ticket в HEX; выдаётся Steamworks (`ISteamUser::GetAuthSessionTicket`), живёт ограниченное время.
- `backendUserId` — внутренний ID игрока (в примерах 18-значная строка), он же `userId` в заголовке последующих запросов.
- Дальше все запросы идут на `https://polaris.cosmos.channel.or.jp/025448/api/apimanager/run` с rolling-сессией.

### 3.2.1 Автоматизация повторной авторизации

Для повторного входа в коде нужно ровно два значения: `steamId` (свой) и свежий `ticketHex`.

**Где взять `ticketHex`**

1. **Steamworks (правильный путь).** Запустить свой процесс, инициализировать Steam API с App ID Tekken 8 (`1778820`), получить ticket:
   - Steamworks.NET: `SteamUser.GetAuthSessionTicket(byte[] ticket, int maxTicket, out uint size, out SteamNetworkingIdentity identity)` (или `GetAuthTicketForWebApi(identity)` для Web API тикетов);
   - Facepunch.Steamworks: `SteamUser.GetAuthSessionTicket()` → `AuthTicket.Data`.
   Затем `Convert.ToHexString(ticketBytes)` (верхний регистр — так шлёт сама игра).
   Нужен запущенный Steam, залогиненный аккаунт с правами на игру; процесс должен знать App ID (через `steam_appid.txt` с `1778820` рядом с exe или API-вызов инициализации).
2. **Перехват из трафика игры** — `ticketHex` открытым текстом лежит в теле запроса `/000000/api/user/auth`. Годится для разовой отладки, но тикет короткоживущий и привязан к сессии игры.
3. **Кэшировать `ticketHex`** можно, но при `auth` с ошибкой запросить новый тикет у Steamworks и повторить.

**Как автоматизировать сессию**

```text
1. Получить ticketHex (Steamworks) + steamId.
2. POST auth (HTTP/2, application/x-msgpack):
   [{"titleCd":"025448","userId":"","session":"","platform":3},
    ["<steamId>","<ticketHex>",1]]
   → result=0, session=<token0>, backendUserId.
3. Каждый вызов apimanager/run: взять session из последнего ответа.
4. Если result=1: один раз повторить auth (при неудаче — перевыпустить тикет)
   и повторить исходный вызов.
5. Все вызовы сериализовать (один токен — один запрос за раз), иначе параллельные
   запросы будут друг друга инвалидировать.
```

**Важно:** сервер держит одну rolling-цепочку на аккаунт. Внешний запрос с токеном запущенной игры ломает её (игра получает `result=1` и отваливается, затем сама переавторизуется) — проверено 14.12.2026. Поэтому автоматизацию запускать **при закрытой игре**; параллельная работа с запущенной игрой приведёт к «драке» за токен и постоянным дисконнектам.

В C# основа уже есть: `TekkenProfileClient/CosmosSession.cs` (`AuthenticateAsync`, `CallAsync`, ротация `Session`). Не хватает только источника тикета (Steamworks) и обработчика `result=1` с повтором.

### 3.3 Rolling session ✅

- Сервер возвращает новый `session` в каждом успешном ответе.
- Следующий запрос должен использовать именно его.
- Старый токен → обычно `result=1` и `null`/пустой payload.
- После рестарта игры/истечения сессии нужен новый auth (или повторный auth по сохранённому тикету, если он ещё валиден).
- В репозитории `TekkenProfileClient/session.json` содержит сессию от 13.03.2026, `auth.json` отсутствует — на момент исследования клиент не может автоматически переавторизоваться.

### 3.4 MessagePack ✅

Тела на проводе — MessagePack (не JSON). Внутри лежат строки JSON. Минимальный декодер для воспроизведения:

```python
import struct

def mp(b, i=0):
    c = b[i]; i += 1
    if c < 0x80: return c, i
    if c > 0xe0: return c - 256, i
    if 0x80 <= c < 0x90: return _map(b, i, c & 15)
    if 0x90 <= c < 0xa0: return _arr(b, i, c & 15)
    if 0xa0 <= c < 0xc0: return _str(b, i, c & 31)
    if c == 0xc0: return None, i
    if c == 0xc2: return False, i
    if c == 0xc3: return True, i
    if c == 0xc4: n, i = b[i], i + 1; return b[i:i+n], i + n
    if c == 0xca: return struct.unpack('>f', b[i:i+4])[0], i + 4
    if c == 0xcb: return struct.unpack('>d', b[i:i+8])[0], i + 8
    if c == 0xcc: return b[i], i + 1
    if c == 0xcd: return struct.unpack('>H', b[i:i+2])[0], i + 2
    if c == 0xce: return struct.unpack('>I', b[i:i+4])[0], i + 4
    if c == 0xcf: return struct.unpack('>Q', b[i:i+8])[0], i + 8
    if c == 0xd0: return struct.unpack('>b', b[i:i+1])[0], i + 1
    if c == 0xd1: return struct.unpack('>h', b[i:i+2])[0], i + 2
    if c == 0xd2: return struct.unpack('>i', b[i:i+4])[0], i + 4
    if c == 0xd3: return struct.unpack('>q', b[i:i+8])[0], i + 8
    if c == 0xd9: n, i = b[i], i + 1; return _str(b, i, n)
    if c == 0xda: n = struct.unpack('>H', b[i:i+2])[0]; return _str(b, i + 2, n)
    if c == 0xdb: n = struct.unpack('>I', b[i:i+4])[0]; return _str(b, i + 4, n)
    if c == 0xdc: n = struct.unpack('>H', b[i:i+2])[0]; return _arr(b, i + 2, n)
    if c == 0xdd: n = struct.unpack('>I', b[i:i+4])[0]; return _arr(b, i + 4, n)
    if c == 0xde: n = struct.unpack('>H', b[i:i+2])[0]; return _map(b, i + 2, n)
    if c == 0xdf: n = struct.unpack('>I', b[i:i+4])[0]; return _map(b, i + 4, n)
    raise ValueError(hex(c))

def _str(b, i, n): return b[i:i+n].decode('utf-8', 'replace'), i + n
def _arr(b, i, n):
    out = []
    for _ in range(n):
        v, i = mp(b, i); out.append(v)
    return out, i
def _map(b, i, n):
    out = {}
    for _ in range(n):
        k, i = mp(b, i); v, i = mp(b, i); out[k] = v
    return out, i
```

### 3.5 Tekken ID ↔ polarisId ✅

`polarisId` = Tekken ID без дефисов.

```text
2MB5-qq2Y-Q7N8  →  2MB5qq2YQ7N8
2jDR-YgYE-BjH4  →  2jDRYgYEBjH4
```

`TekkenProfileClient tekkenid <id>` отправляет `[601, {"polarisId":"..."}]`. Приём `polarisId` сервером реализован в клиенте, но на живом ответе в этом исследовании не проверялся (сессия истекла). 🟡

---

## 4. Карта opcode

### 4.1 Проверенные соответствия ✅

Opcode — это номер действия внутри `apimanager/run`. Значения могут меняться с патчами игры.

| Opcode | Запрос (payload) | Ответ (JSON-ключи) |
|---:|---|---|
| 100 | `{"areaId","language","place","version","pUserId"}` | **своя сводка**: `polarisId, firstFlag, banType, crossplayOffFlag, playerName, tekkenPower, charaBattleList, playStyleData, playerTag, seasonResetFlag, past*BattleCount` |
| 101 | `{}` | `notifyList, informationList, systemConfigVersion` |
| 105 | `{"country","language"}` | `distributeList, disconnectNotice` |
| 256 | заголовок без user/session | окружение: `[0, cosmosUrl, polarisUrl]` (совпадает с `get_env_v3`) 🟡 |
| 601 | `{"userId"}` или `{"polarisId"}` | **профиль игрока**: `pUserId, playerName, polarisId, onlineId, platform, areaId, language, mainCharaId, mainCharaRank, mainCharaRankPoint, tekkenPower, customization, playStyleData, социальные статусы` |
| 604 | `{"userId": "<свой backendUserId>"}` | свой профиль; та же схема, что 601 |
| 1200 | `{"language","country","transitionSourceType",...}` | витрина магазина: `storeId, itemList, showcasePickupList, showcaseList, remainingTime` |
| 1202 | `{}` | `notifyFlag` |
| 1204 | `{"language","country"}` | `detailList` |
| 1205 | `{}` | `storeId, sellDataList` |
| 1401 | `{}` | `dataList` |
| 1500 | `{}` | `followList` |
| 1600 | `{}` | `friendList` |
| 1601 | `{}` | `applyingFriendList` |
| 1604 | `{}` | `awaitingFriendList` |
| 1608 | `{"token":"<steamId>"}` | `pFriendList` |
| 1701 | `{}` | `blockList` |
| 1800 | `{}` | `rivalUserId, userListData` |
| 2300 | `{"place":"5"}` | `infoList` (новости) |
| 2500 | `{}` | `itemList` (инвентарь/контент) |
| 2503 | `{"token":"<steamId>","dlcAppId":[...]}` | `cheatCheck` |
| 2600 | `{"playerType","battleType","charaId","enemyCharaId","tagType","highlightFlag","battleVersion","polarisId"}` | **история боёв**: `replayDetailList[]` (см. §5.5) |
| 2700 | `{"leaderboardType","seasonId","upperRanking","platformFlag","charaId","seasonFlag","friendFlag"}` | **список лидеров**: `rankingList[]` (см. §5.6) |
| 2701 | то же без `upperRanking` | своя позиция: `ownRanking, ownScore, ownRank, ownCharaId, totalRankingNum` |
| 2900 | `{"transitionSourceType","transitionSourceId"}` | Fight Pass (большой ответ) |
| 2901 | `{}` | Fight Pass детали (`roundNum, fightpassName, fightpassLvNow, ...`) |
| 2902 | `{}` | Fight Pass награды (`rewardList, vcTotalAmount, ...`) |
| 3001 | `{}` | пустой массив (служебная проверка) |

### 4.2 Что важно для задачи

- **601** — профиль **чужого** игрока по `userId` или Tekken ID: даёт пятиугольник, ранг и очки главного персонажа, Tekken Power.
- **2600** — история боёв **чужого** игрока по Tekken ID (`polarisId`), см. §5.5.
- **2700/2701** — списки лидеров (топ, друзья, своя позиция) по типу таблицы, сезону, платформе и персонажу, см. §5.6.
- **604** — то же для себя, но по своему `userId`.
- **100** — только для себя (`pUserId` = свой Steam ID): единственное место, где есть `charaBattleList` (очки по всем персонажам) и счётчики боёв по режимам.

### 4.3 Оговорки

- `opcode_scan.csv` содержит ошибку: для payload `{"areaId":"6",...}` указан opcode `88`, тогда как декодированный MessagePack-объект даёт `100`. Используйте CSV только как подсказку, истина — сырые объекты.
- Порядок экспортированных файлов не гарантирует пары «запрос → ответ». Сопоставляйте по TCP-потоку/HTTP2-stream, а не по соседним именам файлов.

---

## 5. Данные игрока

### 5.1 Профиль игрока — opcode 601 ✅

Запрос:

```text
[ { "titleCd":"025448", "userId":"<backendUserId>", "session":"<session>", "platform":3 },
  [ 601, "{\"userId\":\"017104210405202738\"}" ] ]
```

или по Tekken ID (реализовано в `TekkenProfileClient`; поддержка сервером не проверена на живом ответе):

```text
[ 601, "{\"polarisId\":\"2MB5qq2YQ7N8\"}" ]
```

Ответ (сокращённый пример, полный сохранён в `profile_jinjer.json`):

```json
{
  "pUserId": "<steamId>",
  "playerName": "JINJER",
  "polarisId": "2MB5qq2YQ7N8",
  "onlineId": "<steamId>",
  "platform": 3,
  "areaId": "6",
  "language": "en",
  "mainCharaId": "chr_0014",
  "mainCharaRank": 30,
  "mainCharaRankPoint": 308847,
  "tekkenPower": 396995,
  "playStyleData": { "Aa": 25, "Ab": 25, "Ac": 16, "Ad": 24,
                     "Ba": 16, "Bb": 21, "Bc": 25, "Bd": 22,
                     "Ca": 21, "Cb": 24, "Cc": 21, "Cd": 25,
                     "Da": 14, "Db": 22, "Dc": 22, "Dd": 16,
                     "Ea": 21, "Eb": 25, "Ec": 24, "Ed": 25 },
  "friendStatus": 2, "followStatus": 2, "rivalStatus": 1, "blockStatus": 1,
  "banType": 0, "playerTag": 0
}
```

Что есть:
- `playerName`, `polarisId`, `onlineId`, `platform`, `areaId`, `language`;
- `mainCharaId`, `mainCharaRank`, `mainCharaRankPoint`, `tekkenPower`;
- `playStyleData` (пятиугольник);
- кастомизация (`customizeItemDataSets`), титулы, фон профиля;
- социальные статусы.

Чего нет:
- `charaBattleList` (очки остальных персонажей);
- списка последних матчей, win/loss, серий;
- точного ника персонажа для `mainCharaId` (таблица `chr_XXXX → имя` лежит в pak-файлах).

### 5.2 Своя сводка — opcode 100 ✅

Запрос:

```json
{ "areaId": "6", "language": "en", "place": "5", "version": 20901, "pUserId": "<свой Steam ID>" }
```

Ответ (пример с своего аккаунта; `charaBattleList` сокращён):

```json
{
  "polarisId": "2jDR…BjH4",
  "firstFlag": false,
  "banType": 0,
  "crossplayOffFlag": false,
  "playerName": "RXDCODX",
  "tekkenPower": 407946,
  "charaBattleList": [
    { "charaId": "chr_0000", "rank": 25, "rankPoint": 197026 },
    { "charaId": "chr_0001", "rank": 25, "rankPoint": 197026 },
    { "charaId": "chr_0029", "rank": 30, "rankPoint": 309330 }
  ],
  "playStyleData": { "Aa": 25, "Ab": 25, "Ac": 12, "Ad": 25,
                     "Ba": 17, "Bb": 19, "Bc": 24, "Bd": 20,
                     "Ca": 23, "Cb": 15, "Cc": 25, "Cd": 12,
                     "Da": 15, "Db": 17, "Dc": 17, "Dd": 21,
                     "Ea": 14, "Eb": 22, "Ec": 21, "Ed": 21 },
  "playerTag": 0,
  "seasonResetFlag": false,
  "pastRankmatchBattleCount": 1295,
  "pastQuickmatchBattleCount": 41,
  "pastLobbymatchBattleCount": 0,
  "pastPlayermatchBattleCount": 418
}
```

- `charaBattleList` содержит 40+ записей (по одной на персонажа; новые DLC добавляют записи).
- `past*BattleCount` — это **накопительные** счётчики по режимам, а не последние игры.
- Запрос `pUserId` принимает, но **игнорирует** его для чужих аккаунтов: проверено 14.12.2026 — при `pUserId` друга в ответе вернулась своя сводка (свой `polarisId`/`playerName`/`charaBattleList`), `result=0`. То есть opcode 100 всегда отдаёт данные владельца сессии. Для чужого игрока — только 601 (профиль) и 2600 (история), см. §5.5.
- ⚠️ Отправка запроса с токеном живой игры «съедает» rolling-сессию: игра на следующем запросе получает `result=1` и на несколько секунд отваливается от серверов, затем сама переавторизуется (`/000000/api/user/auth`). Для экспериментов лучше отдельная сессия.

### 5.3 Пятиугольник и сабстаты ✅/🟡

`playStyleData` — это ровно 20 числовых полей с ключами `Aa, Ab, Ac, Ad, Ba, …, Ed`:

- 5 групп `A..E` × 4 подканала `a..d`;
- каждое значение наблюдалось в диапазоне **0–25**;
- сумма 4 значений группы = ось радара в диапазоне **0–100**;
- в игре отображается 5 категорий, каждая с 4 сабстатами.

Локализация из `loc_en.json` (tekken-tkdata.com) + группировка ключей из бинарника дают полный набор категорий и сабстатов:

| Группа | Категория | a | b | c | d |
|---|---|---|---|---|---|
| A | Attack | Attack Frequency (`PLAYSTYLE_001`) | Heavy Damage (`002`) | Aggressiveness (`003`) | Dominance (`004`) |
| B | Defense | Block (`005`) | Evasion (`006`) | Throw Escape (`007`) | Composure (`008`) |
| C | Technique | Accuracy (`009`) | Judgment (`010`) | Retaliation (`011`) | Stage Use (`012`) |
| D | Spirit | Close Battles (`013`) | Comeback (`014`) | Fighting Spirit (`015`) | Concentration (`016`) |
| E | Appeal | Respect (`017`) | Ambition (`018`) | Fairness (`019`) | Versatility (`020`) |

Что подтверждено:
- локализованные названия 5 категорий (`TEXT_000_UI_PROFILE_010` Attack, `011` Defense, `012` Spirit, `013` Technique, `014` Appeal) и 20 сабстатов (`TEXT_000_UI_PLAYSTYLE_001` … `_020`);
- в бинарнике ключи сгруппированы по 4: `PROFILE_010` + `001–004`, `011` + `005–008`, `013` + `009–012`, `012` + `013–016`, `014` + `017–020` — т.е. имена соответствуют сообществу (Troublemaker→Attack Frequency, Heavy Hitter→Heavy Damage, Aggressive→Aggressiveness, Overwhelming→Dominance, Block Up→Block, Dodge King→Evasion, Escape Artist→Throw Escape, Composed→Composure, Precise→Accuracy, Discerning→Judgment, Side Swapper→Retaliation, Stage User→Stage Use, Close Combatant→Close Battles, Underdog→Comeback, Full of Fight→Fighting Spirit, Hyper Focused→Concentration, Respectful→Respect, Goal-Oriented→Ambition, Fair and Square→Fairness, Myriad→Versatility).

Что остаётся выводом (🟡):
- буквы `A..E` назначены в порядке отображения категорий в UI (Attack → Defense → Technique → Spirit → Appeal); порядок `a..d` — в порядке номеров `PLAYSTYLE_0NN`. Прямой сверки «буква → экран» не делали; это стоит подтвердить на одном профиле в игре.

Ошибка в текущем клиенте: `PrintPlayStyleRadar` усредняет 4 подканала и подписывает их как режимы `Rnk/Qck/Lby/Plr`, а также использует старые названия `Assault/Defense/Technical/Movement/Combo`. По совокупности данных это не режимы, а 4 сабстата одной категории; правильное отображение оси — **сумма**, а не среднее.

### 5.4 Ранкед-очки ✅/🟡

Поля:
- `mainCharaRank` + `mainCharaRankPoint` — ранг и очки главного персонажа (601/604);
- `charaBattleList[].rank` + `.rankPoint` — по каждому персонажу (100, только себя);
- `tekkenPower` — отдельный агрегатный показатель;
- в полях результата боя из бинарника (см. §10) есть `afterRank`, `afterRankPoint`, `afterTekkenPower`, `rankPoint`, `userWinPoint`, `userLosePoint`, `raiseRank` и бонусы за серию/реванш.

Наблюдаемая калибровка (не пороги, а факты из ответов):

| `rank` | Наблюдаемые `rankPoint` | Комментарий |
|---:|---:|---|
| 25 | 196 728 – 199 248 | у большинства персонажей одинаковый «пол» ~197 026 |
| 26 | 215 687 | |
| 28 | 238 968 | |
| 29 | 265 502 – 271 176 | |
| 30 | 308 847 – 309 330 | |

- `rank` монотонен с `rankPoint`, но точные пороги (сколько очков нужно на тир) в API не приходят. 🟡
- Почему у непрокачанных персонажей всё равно `rank=25` и ~197k очков — не объяснено. Возможные гипотезы: сезонный «пол», тестовый аккаунт, особенность заполнения списка. ❓
- Соответствие числа → названию ранга восстановлено из датасета `rank_list` (tekken-tkdata.com, см. §1):

| `rank` | Название |
|---:|---|
| 15 | Garyu |
| 16 | Shinryu |
| 17 | Tenryu |
| 18 | Mighty Ruler |
| 19 | Flame Ruler |
| 20 | Battle Ruler |
| 21 | Fujin |
| 22 | Raijin |
| 23 | Kishin |
| 24 | Bushin |
| 25 | Tekken King |
| 26 | Tekken Emperor |
| 27 | Tekken God |
| 28 | Tekken God Supreme |
| 29 | God of Destruction |
| 30–36 | God of Destruction I–VII |
| 37 | God of Destruction ∞ |

Младшие тиры: 0 Beginner, 1–2 1st/2nd dan, 3 Fighter, 4 Strategist, 5 Combatant, 6 Brawler, 7 Ranger, 8 Cavalry, 9 Warrior, 10 Assailant, 11 Dominator, 12 Vanquisher, 13 Destroyer, 14 Eliminator.
В датасете три группы (`group_id` 1, 200, 300): группа 1 обрывается на 29, группы 200/300 включают 30–37. В ответах API наблюдались тиры 30–36, т.е. актуальные сезоны используют расширенную группу.

### 5.5 Последние игры / история боёв — opcode 2600 ✅

Проверено живым захватом 14.12.2026 (поиск по Tekken ID в игре). Запрос:

```text
[ { "titleCd":"025448", "userId":"<backendUserId>", "session":"<session>", "platform":3 },
  [ 2600, "{\"playerType\":0,\"battleType\":0,\"charaId\":\"\",\"enemyCharaId\":\"\",\"tagType\":0,\"highlightFlag\":false,\"battleVersion\":30301,\"polarisId\":\"2Dj9b9itteLn\"}" ] ]
```

- `polarisId` = Tekken ID без дефисов; **пустая строка** означает собственную историю игрока.
- `playerType`, `battleType`, `charaId`, `enemyCharaId`, `tagType`, `highlightFlag` — фильтры.

Подтверждённые значения фильтров (сопоставление с UI, 14.12.2026):

| Поле | Значение | Смысл |
|---|---|---|
| `battleType` | 1 | Быстрая игра (Quick Match) |
| `battleType` | 2 | Ранговая игра (Ranked Match) |
| `battleType` | 3 | Совместная игра (Group Match) |
| `battleType` | 4 | Своя игра / лобби (Player Match) |
| `playerType` | 0 | Все (значение по умолчанию) |
| `playerType` | 1 | Друзья |
| `playerType` | 2 | Подписки (follower) |
| `playerType` | 3 | Соперники (rival) |
| `charaId` | `chr_0018` | Alisa |
| `enemyCharaId` | `chr_0029` | Leroy |

`tagType` и `highlightFlag` пока наблюдались только как `0`/`false`; отдельного запроса для TekkenBall-реплеев в захвате не появилось (в TekkenBall их может просто не быть).

Остальные значения (`playerType`, `tagType`, `highlightFlag`, другие `charaId`) не проверены: в снятых запросах они были `0`/`false`.

- `battleVersion` — версия боевого протокола/билда (в примере 30301; в записях `gameVersion` = 30302).

Список на экране повторов ограничен **999 играми** (по наблюдению в UI); фильтры уменьшают выборку.

Ответ — JSON-объект с ключом `replayDetailList`. Пример одной записи:

```json
{
  "battleId": "fb0aeede05ef4a01b7e05f3d981bad87",
  "battleType": 2,
  "gameVersion": 30302,
  "winResult": 1,
  "totalRoundNum": 4,
  "battleAt": 1797249223,
  "viewNum": 0,
  "stageId": "stg_1100",
  "highlightFlag": false,
  "1pUserId": "...", "1pPlayerName": "FCM|GarderG", "1pPolarisId": "2Dj9b9itteLn",
  "1pOnlineId": "...", "1pNgWordFlag": 0, "1pPlatform": 3,
  "1pRank": 35, "1pTekkenPower": 502673, "1pCharaId": "chr_0008", "1pWinRoundNum": 3,
  "1pTagType01": 0, "1pTagType02": 0, "1pTagType03": 0, "1pPlayerTag": 0,
  "2pUserId": "...", "2pPlayerName": "Fps|Costin", "2pPolarisId": "3GNtiRqGqgnB",
  "2pOnlineId": "...", "2pNgWordFlag": 0, "2pPlatform": 3,
  "2pRank": 35, "2pTekkenPower": 398505, "2pCharaId": "chr_0017", "2pWinRoundNum": 1,
  "2pTagType01": 0, "2pTagType02": 0, "2pTagType03": 0, "2pPlayerTag": 0
}
```

- `battleAt` — unix-время боя; `winResult` — результат для 1p; `1pWinRoundNum`/`2pWinRoundNum` — взятые раунды.
- `stageId` — код стадии; названия берутся из `stage_list.json` (tekken-tkdata.com): `stg_0100` ARENA, `stg_0700` FALLEN DESTINY, `stg_1100` INTO THE STRATOSPHERE, `stg_1500` ELEGANT PALACE, `stg_1600` MIDNIGHT SIEGE, `stg_1700` SEASIDE RESORT.
- `1pRank`, `1pTekkenPower` — ранг и Tekken Power на момент боя; **`rankPoint` в записи нет** (очки берите из 601/100).
- Ответ очень большой: заявленная длина JSON-строки ~780 КБ. Захват оборвался на 202 566 байтах, поэтому терпимым парсером по балансу скобок восстановлено 259 полных записей; остальное потеряно из-за потери пакетов (см. §8.15). Нужен повторный чистый capture на одном интерфейсе.
- Признаков пагинации в запросе не было; полная схема ответа за пределами `replayDetailList` из-за обрыва неизвестна. ❓

### 5.6 Списки лидеров — opcode 2700 / 2701 ✅

Проверено живым захватом 14.12.2026 (вкладка «Списки лидеров»). На каждое действие UI уходят **два** запроса: 2700 (сам список) и 2701 (своя позиция).

Запрос 2701:

```text
[ 2701, "{\"leaderboardType\":1,\"seasonId\":\"3\",\"platformFlag\":false,\"charaId\":\"\",\"seasonFlag\":true,\"friendFlag\":true}" ]
```

Запрос 2700 — то же самое + `"upperRanking":1`:

```text
[ 2700, "{\"leaderboardType\":1,\"seasonId\":\"3\",\"upperRanking\":1,\"platformFlag\":false,\"charaId\":\"\",\"seasonFlag\":true,\"friendFlag\":true}" ]
```

Фильтры:

| Поле | Значение | Смысл |
|---|---|---|
| `leaderboardType` | 1 | «Мастерство TEKKEN» (`score` ≈ Tekken Power) |
| `leaderboardType` | 2 | «Очки ранга» (`score` = rank points) |
| `leaderboardType` | 3 | «Победы в ранговых боях» (`score` = число побед) |
| `friendFlag` | true | Друзья |
| `friendFlag` | false | Топ (общий список) |
| `platformFlag` | false | Все платформы (в списке платформы 3, 8, 9) |
| `platformFlag` | true | Только Steam (платформа 3) |
| `seasonId` | `"1"` / `"2"` / `"3"` | сезон |
| `charaId` | `""` | все персонажи |
| `charaId` | `chr_XXXX` | конкретный персонаж (только для типов 2 и 3) |
| `seasonFlag` | true | сезонный учёт (всегда true в снятых запросах) |
| `upperRanking` | 1 | стартовая позиция страницы (только в 2700); шаг 25 |

Кнопка «На себя» отдельного запроса не порождает: 2701 всегда возвращает свои поля.

Ответ 2701:

```json
{
  "ownRanking": 625,
  "ownScore": 333380,
  "ownRank": 32,
  "ownCharaId": "chr_0018",
  "ownTitleTextId1": "sho_SHOGO_ID_290",
  "ownTitlePlateId1": "sbg_SHOGO_BG_ID_295",
  "totalRankingNum": 3
}
```

- `ownRanking` — место в таблице лидеров (0, если не ранжирован); `ownScore` — значение таблицы; `ownRank` — тир ранга; `ownCharaId` — выбранный персонаж.
- `totalRankingNum` — размер выборки: для топа упирается в **10000**, для друзей — число друзей (в примерах 5, 3, 2).

Ответ 2700:

```json
{
  "rankingList": [
    {
      "index": 1,
      "ranking": 1117,
      "userId": "173424210615150059",
      "pUserId": "76561198122375492",
      "playerName": "VoxRex",
      "polarisId": "5dbadN4BQB6T",
      "onlineId": "76561198122375492",
      "ngWordFlag": 0,
      "platform": 3,
      "score": 469280,
      "rank": 36,
      "charaId": "chr_0044",
      "titleTextId1": "sho_SHOGO_ID_81",
      "titlePlateId1": "sbg_SHOGO_BG_ID_38",
      "playerTag": 0
    }
  ]
}
```

- `index` — номер строки в выдаче (1..25), `ranking` — место в таблице, `score` — значение (`Tekken Power` / очки ранга / число побед), `rank` — тир ранга.
- В выдаче топа — 25 записей; для друзей — все друзья.
- Своя запись в `rankingList` не выделена: для этого и нужен 2701.

**Пагинация (проверено скроллом, 14.12.2026):** поле `upperRanking` — это **стартовая позиция (1-based)** в таблице.

- Первая страница: `upperRanking = 1` → записи с `ranking` 1..25.
- Следующая страница: `upperRanking = N` → 25 записей с `ranking` N..N+24 (например, `upperRanking=23` → `ranking` 23..47; `2073` → 2073..2097).
- UI назначает `upperRanking` по первой видимой строке при скролле (отсюда «некруглые» значения: 23, 58, 76, 114, 132, 2073…), поэтому следующую страницу можно запросить вручную: `upperRanking = prev + 25`.
- Верхний предел — `totalRankingNum` (10000 для топа). Для `friendFlag=true` пагинация не нужна: возвращаются все друзья.
- Ответы 2700 маленькие (~8 КБ), потери пакетов им не страшны.

**Парсинг:** в `playerName` встречаются управляющие символы, которые валит строгий JSON-парсер (`Invalid control character`). Используйте `json.loads(..., strict=False)` или чистите строку перед парсингом.

### 5.7 Схема `charaId` ✅

`charaId` — строка `chr_NNNN`; в фильтрах значение `""` = **All** (все персонажи). В мастер-данных есть служебная запись `chr_9999` с именем «All», но API-фильтры используют именно пустую строку.

Таблица ниже взята из датасета `character_list` + `loc_en` проекта **tekken-tkdata.com** (см. §1) и сверена с трафиком: `chr_0018` = Alisa, `chr_0029` = Leroy, `chr_0014` = Lili, `chr_0044` = Armor King (встречался в лидерборде).

| `charaId` | Персонаж |
|---|---|
| `chr_0000` | Paul Phoenix |
| `chr_0001` | Marshall Law |
| `chr_0002` | King |
| `chr_0003` | Yoshimitsu |
| `chr_0004` | Hwoarang |
| `chr_0005` | Ling Xiaoyu |
| `chr_0006` | Jin Kazama |
| `chr_0007` | Bryan Fury |
| `chr_0008` | Kazuya Mishima |
| `chr_0009` | Steve Fox |
| `chr_0010` | Jack-8 |
| `chr_0011` | Asuka Kazama |
| `chr_0012` | Devil Jin |
| `chr_0013` | Feng Wei |
| `chr_0014` | Lili |
| `chr_0015` | Sergei Dragunov |
| `chr_0016` | Leo |
| `chr_0017` | Lars Alexandersson |
| `chr_0018` | Alisa Bosconovitch |
| `chr_0019` | Claudio Serafino |
| `chr_0020` | Shaheen |
| `chr_0021` | Nina Williams |
| `chr_0022` | Lee Chaolan |
| `chr_0023` | Kuma |
| `chr_0024` | Panda |
| `chr_0028` | Zafina |
| `chr_0029` | Leroy Smith |
| `chr_0032` | Jun Kazama |
| `chr_0033` | Reina |
| `chr_0034` | Azucena Milagros Ortiz Castillo |
| `chr_0035` | Victor Chevalier |
| `chr_0036` | Raven |
| `chr_0037` | Azazel (неигровой) |
| `chr_0038` | Eddy Gordo |
| `chr_0039` | Lidia Sobieska |
| `chr_0040` | Heihachi Mishima |
| `chr_0041` | Clive Rosfield |
| `chr_0042` | Anna Williams |
| `chr_0043` | Fahkumram |
| `chr_0044` | Armor King |
| `chr_0045` | Miary Zo |
| `chr_0046` | Kunimitsu |
| `chr_0047` | Bob |
| `chr_0048` | Roger Jr. |

Замечания:

- Идентификаторы `chr_0025`–`chr_0027`, `chr_0030`, `chr_0031` в данных 3.03.01 отсутствуют — это не пропуски таблицы.
- `chr_0037` (Azazel) помечен как неигровой и в фильтрах не появляется.
- В датасете также есть `chr_1000`–`chr_1005` (служебные/пустые записи) и `chr_9999` (All).

---

## 6. Социальные данные ✅

`userListData` (друзья, подписки, блок-лист, соперники) содержит:

```json
{
  "userId": "<backendUserId>",
  "pUserId": "<steamId или platform id>",
  "playerName": "...",
  "polarisId": "<tekkenId без дефисов>",
  "onlineId": "...",
  "ngWordFlag": 0,
  "platform": 3,
  "mainCharaId": "chr_0029",
  "mainCharaRank": 32,
  "userStatus": 0,
  "lobbyId": "", "lobbyName": "", "lobbyIndex": "", "lobbyPlace": "", "lobbyPlatform": 0, "lobbyUrl": "",
  "atTime": "2026-03-13T02:41:38.000000Z",
  "friendStatus": 1, "followStatus": 2, "rivalStatus": 1, "blockStatus": 1,
  "banType": 0, "playerTag": 0
}
```

Полезно: по Tekken ID можно найти `userId`, а по `userId` запросить профиль 601. Для очков главного персонажа достаточно `mainCharaRank`, по очкам нужен 601.

---

## 7. Как снять и расшифровать трафик

### 7.1 Рабочая схема: Npcap + `SSLKEYLOGFILE` ✅

`tekken_decrypt_capture.ps1` делает следующее:

1. Закрыть Steam (иначе переменная окружения не дойдёт до процессов Steam).
2. `$env:SSLKEYLOGFILE = <path>\sslkeys.log`.
3. Запустить Steam, затем `steam://rungameid/1778820`.
4. Снять трафик `tshark` со всех подходящих интерфейсов.
5. Разложить `capture.pcapng` + `sslkeys.log` в `decrypt_captures/<timestamp>/`.

Именно этот ключевой лог и дал расшифровку HTTP/2. Проверено 14.12.2026: прямой запуск `TEKKEN 8.exe` завершается с кодом **53**, поэтому игру нужно запускать через Steam. Чтобы `SSLKEYLOGFILE` дошёл до игры, Steam перезапускается из окружения с этой переменной (в проверке keylog вырос до ~182 КБ, HTTP/2 расшифровался).

### 7.2 ETW-вариант 🟡

`tekken_capture.ps1` снимает через `etwdump.exe` провайдеры NDIS/Winsock/Schannel. Это даёт метаданные и пакеты, но **не даёт TLS-ключей**: без `sslkeys.log` HTTP/2 не расшифруется. ETW полезен для live-снимков TCP/UDP/DNS и сопоставления с процессами.

### 7.3 Пост-обработка ✅

```powershell
# Использовать исправленный capture, не убивать tshark посреди записи
tshark -r capture_fixed.pcapng -o tls.keylog_file:sslkeys.log --export-objects http2,http2_objects

# список запросов
tshark -r capture_fixed.pcapng -o tls.keylog_file:sslkeys.log -Y "http2.headers.method" `
  -T fields -e http2.headers.authority -e http2.headers.method -e http2.headers.path
```

Затем каждый объект декодировать MessagePack-декодером (§3.4) и достать вложенную JSON-строку.

### 7.4 Проверка сессии

```powershell
tshark -r capture_fixed.pcapng -o tls.keylog_file:sslkeys.log -Y http2 -T fields -e frame.number | Measure-Object
# ожидаем сотни/тысячи кадров; 0 = ключи не подошли или трафик не попал в capture
```

---

## 8. Проблемы и грабли

1. **TLS 1.3 без keylog не расшифровать.** `http2_without_keylog = 0`, `http2_with_keylog = 1860` — вся польза только от `sslkeys.log`.
2. **`SSLKEYLOGFILE` должен быть установлен до старта процесса.** Если Steam уже запущен без переменной, игра, запущенная через Steam, ключей не запишет. Прямой запуск exe не помогает (exit code 53), поэтому Steam нужно перезапустить из окружения с переменной.
3. **Пустой `sslkeys.log`.** Сессия `20260313_181806` содержит 0 байт ключей: переменная не дошла до игры. Проверяйте размер лога сразу после старта.
4. **Слишком короткий capture.** Сессия `20260313_181003`: ключи есть (49 KB), но PCAP всего 9.7 KB — почти ничего не поймано.
5. **Убийство `tshark` через `Stop-Process` обрезает pcapng.** В `20260313_181920` `capture.pcapng` нечитаем («cut short in the middle of a packet»); рабочий файл — `capture_fixed.pcapng`. Останавливайте захват штатно (Ctrl+C / корректный сигнал).
6. **Захват на всех интерфейсах даёт шум.** В SNI-листе той же сессии видны Twitch, NVIDIA, Cloudflare и т.п. от браузера. Фильтруйте по хосту `*.cosmos.channel.or.jp` или снимайте только активный адаптер.
7. **`http2.data.data` может отдавать несколько значений на кадр**, причём последним иногда идёт всё реассебмблированное тело. Если склеить все HEX-токены подряд, тело удвоится и JSON не распарсится. Правило: если среди токенов есть один длиной ≈ сумме `http2.length` потока — берите его, иначе конкатенируйте сырые сегменты и проверяйте длину по заголовку MessagePack (`str16`/`str32`).
8. **MessagePack, а не JSON.** `jq` по сырому телу не работает; нужен декодер, а внутри лежит JSON-строка.
9. **Rolling session.** Один и тот же запрос с протухшим токеном вернёт `result=1` и пустой payload. В каждом ответе сохраняйте новый `session`.
10. **Steam ticket истекает.** `ticketHex` нельзя получить офлайн; при истечении нужен новый билет из Steamworks.
11. **`opcode_scan.csv` содержит ошибки** (пример: 88 вместо 100). Проверяйте по сырым объектам.
12. **Папка `captures/` не гарантирует Tekken.** Сессия `20260406_103347` снимала процесс `GGST-Win64-Shipping` (Guilty Gear Strive) — заголовок папки вводит в заблуждение.
13. **Профиль чужого игрока не содержит очков остальных персонажей.** Не путайте 601 и 100.
14. **ToS.** Автоматизация допустима только для своего аккаунта и с учётом правил игры/платформ.
15. **Потеря пакетов при многомнтерфейсном захвате.** Ответ opcode 2600 заявлял JSON-строку 780 281 байт, а в PCAP попало 202 566 байт: Npcap/tshark дропают пакеты при большом объёме трафика на нескольких интерфейсах. На машине исследования игровой трафик шёл через **AmneziaVPN** (NPF index 4) — снимайте только этот интерфейс, увеличивайте буфер и повторяйте запрос.
16. **Порядок запуска.** Прямой запуск `TEKKEN 8.exe` → exit code 53. Игра запускается только через Steam, а `SSLKEYLOGFILE` доходит до неё лишь тогда, когда Steam сам запущен из окружения с переменной.

---

## 9. Открытые вопросы и следующие шаги

- [x] Найти opcode истории боёв: **2600** (`replayDetailList`) по `polarisId`.
- [ ] Повторить захват 2600 на одном интерфейсе, чтобы получить полный ответ (~780 КБ) и полную схему.
- [x] Определить значения `battleType`: 1 = Quick, 2 = Ranked, 3 = Group, 4 = Player/Lobby; `playerType`: 1 = друзья, 2 = подписки, 3 = соперники (0 = все); `chr_0018` = Alisa, `chr_0029` = Leroy.
- [x] Списки лидеров: 2700/2701, `leaderboardType` 1/2/3, `friendFlag`, `platformFlag`, `seasonId`, `charaId`.
- [x] Пагинация лидерборда: `upperRanking` = стартовая позиция, шаг выдачи 25, потолок `totalRankingNum` (10000).
- [x] Схема `charaId` полностью закрыта по датасету `character_list` (tekken-tkdata.com), включая DLC `chr_0040`–`chr_0048` и NPC `chr_0037`; `""` = All (`chr_9999` в мастер-данных).
- [ ] Определить `tagType`, `highlightFlag`.
- [ ] Снять трафик экрана **Profile → Fighter Stats** и найти opcode, отдающий `rankMatchWinCount`/`afterRankPoint`/`enemyData`.
- [ ] Поймать базовый URL replay-стриминга (`/replay/...`) и проверить, отдаёт ли он список реплеев игрока.
- [x] Проверить, принимает ли opcode 100 чужой `pUserId`: **нет**, поле игнорируется, ответ всегда по владельцу сессии (проверено 14.12.2026).
- [x] Проверить `601` c `polarisId` на живом сервере (поиск по Tekken ID отдал профиль через 601 по `userId`; прямой `polarisId`-запрос ещё не проверен).
- [x] Таблица `chr_XXXX → имя персонажа` и `rank → название ранга` получены из датасетов tekken-tkdata.com (`character_list`, `rank_list`, `loc_en`).
- [x] Локализация `TEXT_000_UI_PLAYSTYLE_001..020` и `TEXT_000_UI_PROFILE_010..014` получена из `loc_en`; осталось подтвердить в UI соответствие букв `A..E`/`a..d` категориям.
- [ ] Проверить прод-адрес лобби-WebSocket (`wss://...:18800`) и его роль в синхронизации лобби.
- [ ] Проверить семантику `rank=25` по умолчанию у непрокачанных персонажей.

---

## 10. Приложение A: поля payload из бинарника

Строки в `Polaris-Win64-Shipping.exe` рядом с JSON-ключами образуют таблицы полей. Ниже — извлечённые наборы (сокращённо).

**Статистика игрока / боевые списки**

```text
charaBattleList, rankChangeBattleWinRate, perfectWinRate, greatWinRate,
finalRoundWinRate, punishComboDamage, counterComboDamage, zoneDamage,
playSideSelectRate, playerMatchStreak, playerMatchMaxStreak,
tournamentJoinCount, tournamentChampionCount, maxRankPoint,
rankMatchWinCount, rankMatchBattleCount, rankMatchStreak, rankMatchMaxStreak,
quickMatchWinCount, quickMatchBattleCount, quickMatchStreak, quickMatchMaxStreak,
playerMatchWinCount, playerMatchBattleCount, lobbyMatchWinCount,
lobbyMatchBattleCount, lobbyMatchStreak, lobbyMatchMaxStreak,
tournamentWinCount, tournamentBattleCount, tekkenBallWinCount,
tekkenBallBattleCount, tekkenBallStreak, tekkenBallMaxStreak
```

**Результат боя**

```text
afterRank, afterRankPoint, afterTekkenPower, rankPoint, userWinPoint,
userLosePoint, enemyWinPoint, enemyLosePoint, raiseRank, userRankUpBonus,
userWinStreakBonusValue, userWinStreakBonusRate, userRevengeMatchBonusValue,
userRevengeMatchBonusRate, enemyData, enemyCharaId, stageList,
RageartsRoundNum, ThrowEscapeSuccessRate, LowerGuardRate, ZoneRoundNum,
DashCancelRoundNum, ZoneDriveRoundNum, lagSwitchCount, playStyleData,
otherCharaRank, otherCharaRankPoint
```

**История боёв (opcode 2600, `replayDetailList[]`)**

```text
battleId, battleType, gameVersion, winResult, totalRoundNum, battleAt, viewNum,
stageId, highlightFlag,
1pUserId, 1pPlayerName, 1pPolarisId, 1pOnlineId, 1pNgWordFlag, 1pPlatform,
1pRank, 1pTekkenPower, 1pCharaId, 1pWinRoundNum, 1pTagType01, 1pTagType02,
1pTagType03, 1pPlayerTag,
2pUserId, 2pPlayerName, 2pPolarisId, 2pOnlineId, 2pNgWordFlag, 2pPlatform,
2pRank, 2pTekkenPower, 2pCharaId, 2pWinRoundNum, 2pTagType01, 2pTagType02,
2pTagType03, 2pPlayerTag
```

**Сезонная сводка**

```text
mainCharaRankPoint, beforeMaxRank, beforeTekkenPower,
pastRankmatchBattleCount, pastQuickmatchBattleCount,
pastLobbymatchBattleCount, pastPlayermatchBattleCount,
seasonId, rewardItemList, firstFlag, seasonResetFlag
```

**Replay (UE HttpNetworkReplayStreaming)**

```text
%<base>replay/<id>/users
%<base>replay/<id>/event?group=<group>
%<base>replay/<id>/file/replay.header
%<base>replay/<id>/file/stream.<n>
%<base>replay/<id>/viewer/<viewerId>
%<base>replay/<id>/startDownloading?user=<user>
```

---

## 11. Приложение B: инвентарь файлов

| Путь | Что это |
|---|---|
| `decrypt_captures/tekken_decrypt_capture_20260313_181920/capture_fixed.pcapng` | рабочий дешифрованный capture (71 MB) |
| `.../sslkeys.log` | TLS-ключи (150 KB, 385 строк) |
| `.../http2_verbose_backend.txt` | дамп HTTP/2 |
| `.../friend_profile_evidence.txt` | доказательство профильного запроса (frame 38664 → 38940) |
| `exported_http2/` | 270 HTTP/2-объектов: запросы и ответы |
| `opcode_scan.csv` | карта opcode (с ошибками) |
| `profile_jinjer.json` | JSON профиля 601 (JINJER) |
| `profile_response_hex.txt` | сырой hex MessagePack-ответа профиля |
| `TekkenProfileClient/` | C# клиент: `auth`, `profile`, `tekkenid` |
| `TekkenProfileClient/session.json` | сохранённая rolling-сессия (от 13.03.2026) |
| `TEKKEN_CLIENT_SERVER_INTERACTION.md` | предыдущая документация по протоколу |
| `tekken_capture.ps1` | ETW-capture |
| `tekken_decrypt_capture.ps1` | capture + `SSLKEYLOGFILE` для дешифровки |
