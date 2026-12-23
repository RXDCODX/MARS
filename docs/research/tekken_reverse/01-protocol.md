# 01. Транспорт и протокол

## Сетевая модель ✅

| Хост | IP (на 14.12.2026) | Назначение |
|---|---|---|
| `cosmos.channel.or.jp` | `35.186.241.36` | bootstrap и auth (`/000000/api/...`) |
| `polaris.cosmos.channel.or.jp` | `34.36.123.7` | игровой API (`/025448/api/...`) |
| `shared.steamstatic.com` | CDN | картинки предметов Steam |

`get_env_v3` (REST и opcode 256) возвращает ровно два базовых URL:

```json
[0, "https://cosmos.channel.or.jp/", "https://polaris.cosmos.channel.or.jp/"]
```

## Транспорт ✅

- TLS 1.3 поверх TCP 443, после расшифровки — HTTP/2.
- User-Agent: `Pola/473324 (Cosmos 0.3.0; W64)`.
- Content-Type: `application/x-msgpack`.
- `titleCd`: `025448` (Tekken 8), `platform`: `3` (PC/Steam).
- В соцданных других игроков встречаются платформы `8` и `9` (консоли; точные значения не проверены).
- WebSocket-кадров в снятой сессии: 0; порт 7000: 0 пакетов.
- Проверка того же PCAP: `http2_without_keylog = 0`, `http2_with_keylog = 1860`.

Не по HTTP:

- **Diarkis** (matchmaking/P2P) — `IDiarkisMatchMakerDelegate`, `DiarkisModuleP2p`, `PushBattleConfirm` и т.п.
- Лобби-WebSocket: шаблон `wss://polaris-sync-dev-025448-lobby-001.cosmos.channel.or.jp:18800` (dev-хост; прод не пойман). 🟡
- UE-replay поверх HTTP: `/Script/HttpNetworkReplayStreaming`, шаблоны `/replay/<id>/...` (см. `04-battle-history.md`).

## Envelope ✅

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
- Тело — «двойная упаковка»: MessagePack-массив, внутри которого лежит JSON-строка.
- Внутри JSON-строки у разных опкодов разные схемы (профиль, история, лидерборд и т.д.).

## Rolling session ✅

- Сервер возвращает новый `session` в каждом успешном ответе.
- Следующий запрос должен использовать именно его.
- Старый токен → обычно `result=1` и `null`/пустой payload.
- Одна rolling-цепочка на аккаунт: запрос с токеном запущенной игры ломает следующую сессию игры
  (игра получает `result=1`, отваливается и переавторизуется). Проверено 14.12.2026.

## MessagePack ✅

Тела на проводе — MessagePack (не JSON). Минимальный декодер на Python:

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

## Tekken ID ↔ polarisId ✅

`polarisId` = Tekken ID без дефисов.

```text
2MB5-qq2Y-Q7N8  →  2MB5qq2YQ7N8
2jDR-YgYE-BjH4  →  2jDRYgYEBjH4
```

`601` принимает `{"polarisId":"..."}`; `2600` — тоже `polarisId`. Для 601 по `userId` нужен внутренний
`backendUserId` (см. `02-authentication.md` и соцданные в `03-profile.md`).

## Коды и константы

- `titleCd`: `025448`
- `platform`: `3` (Steam/PC); в данных других игроков — `8`, `9`.
- `battleVersion`: `30301` в запросах 2600 (на 14.12.2026; `30305` на 23.12.2026); `gameVersion`: `30302` в записях боёв (на 14.12.2026).
- `version` в 100: `30302` (на 14.12.2026); в старом захвате — `20901`.
- `areaId`: `"6"` (RU) в снятой сессии; у других игроков встречаются `"5"`.
