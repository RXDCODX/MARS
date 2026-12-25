# 03. Профиль игрока и статистика

## Профиль чужого игрока — opcode 601 ✅

Запрос:

```text
[ { "titleCd":"025448", "userId":"<backendUserId>", "session":"<session>", "platform":3 },
  [ 601, "{\"userId\":\"017104210405202738\"}" ] ]
```

или по Tekken ID (реализовано в `TekkenProfileClient`; на живом ответе проверено через поиск по ID в игре,
который сначала резолвит `userId`):

```text
[ 601, "{\"polarisId\":\"2MB5qq2YQ7N8\"}" ]
```

⚠️ Проверено 23.12.2026 живым запросом: `polarisId` сервер не принимает — `result=1`,
`リクエストパラメータエラー`. `601` работает только с числовым `userId`; Tekken ID сначала нужно
резолвить в `userId` (как это делает игра при поиске).

Резолв Tekken ID → `userId` (проверено 23.12.2026): опкод **102**,
`[ 102, "{\"searchType\":2,\"word\":\"65B7tD5FDF4E\"}" ]` → `userList[].userListData.userId`
(там же `pUserId` = Steam ID, `playerName`, `mainCharaId`, `mainCharaRank`, `userStatus`, `atTime`).
`userStatus` и `atTime` (проверено 23.12.2026 на друге, который сначала был оффлайн, потом зашёл
в игру): `userStatus=0` — оффлайн, `userStatus=1` — онлайн; `atTime` — время последней активности
(у оффлайн-игрока — когда он был в сети последний раз, у онлайн — текущее).

Себя поиск не показывает: для собственного Tekken ID `102` возвращает `{"userList":[]}` (проверено
23.12.2026). Свой `userId` — это `backendUserId` из ответа auth.

Ответ — JSON-строка с профилем (пример сокращён):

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
  "playStyleData": {
    "Aa": 25, "Ab": 25, "Ac": 16, "Ad": 24,
    "Ba": 16, "Bb": 21, "Bc": 25, "Bd": 22,
    "Ca": 21, "Cb": 24, "Cc": 21, "Cd": 25,
    "Da": 14, "Db": 22, "Dc": 22, "Dd": 16,
    "Ea": 21, "Eb": 25, "Ec": 24, "Ed": 25
  },
  "friendStatus": 2,
  "followStatus": 2,
  "rivalStatus": 1,
  "blockStatus": 1,
  "banType": 0,
  "playerTag": 0
}
```

Что есть:

- `playerName`, `polarisId`, `onlineId`, `platform`, `areaId`, `language`;
- `mainCharaId`, `mainCharaRank`, `mainCharaRankPoint`, `tekkenPower`;
- `playStyleData` — пятиугольник;
- кастомизация (`customizeItemDataSets`), титулы, фон профиля;
- социальные статусы.

Чего нет:

- `charaBattleList` (очки остальных персонажей);
- списка последних матчей и win/loss;
- имени персонажа для `mainCharaId` — берите из справочника (`06-master-data.md`).

## Свой профиль — opcode 604 ✅

Та же схема, но payload — свой `backendUserId`:

```text
[ 604, "{\"userId\":\"649374210805100624\"}" ]
```

## Своя сводка — opcode 100 ✅

Запрос:

```json
{ "areaId": "6", "language": "ru", "place": "5", "version": 30302, "pUserId": "<свой Steam ID>" }
```

Ответ (пример; `charaBattleList` сокращён):

```json
{
  "polarisId": "2jDRYgYEBjH4",
  "firstFlag": false,
  "banType": 0,
  "crossplayOffFlag": false,
  "playerName": "RXDCODX",
  "tekkenPower": 407946,
  "charaBattleList": [
    { "charaId": "chr_0000", "rank": 29, "rankPoint": 264000 },
    { "charaId": "chr_0029", "rank": 30, "rankPoint": 309330 }
  ],
  "playStyleData": { "Aa": 25, "Ab": 25, "Ac": 12, "Ad": 25,
                     "Ba": 17, "Bb": 19, "Bc": 24, "Bd": 20,
                     "Ca": 23, "Cb": 15, "Cc": 25, "Cd": 12,
                     "Da": 15, "Db": 17, "Dc": 17, "Dd": 21,
                     "Ea": 14, "Eb": 22, "Ec": 21, "Ed": 21 },
  "playerTag": 0,
  "seasonId": 3,
  "seasonResetFlag": false,
  "pastRankmatchBattleCount": 1295,
  "pastQuickmatchBattleCount": 41,
  "pastLobbymatchBattleCount": 0,
  "pastPlayermatchBattleCount": 418
}
```

- `charaBattleList` — 40+ записей по персонажам; новые DLC добавляют записи.
- `past*BattleCount` — накопительные счётчики по режимам, не последние игры.
- **opcode 100 всегда отдаёт данные владельца сессии.** Проверено 14.12.2026: с `pUserId` друга
  (`76561199097223166`) вернулась своя сводка (`polarisId 2jDRYgYEBjH4`, `playerName RXDCODX`),
  `result=0`. Поле `pUserId` игнорируется; для чужого игрока — `601` и `2600`, а очки его персонажей
  есть только в `2700` с `friendFlag=true`, если он в друзьях (`05-leaderboards.md`).
- ⚠️ Запрос с токеном живой игры «съедает» rolling-сессию: игра на следующем запросе получает
  `result=1` и отваливается, затем сама переавторизуется. Для экспериментов — отдельная сессия при закрытой игре.

## Пятиугольник `playStyleData` и сабстаты ✅/🟡

`playStyleData` — 20 числовых полей `Aa, Ab, Ac, Ad, Ba, …, Ed`:

- 5 групп `A..E` × 4 подканала `a..d`;
- каждое значение 0–25;
- сумма 4 значений группы = ось радара 0–100;
- в игре отображаются 5 категорий по 4 сабстата.

Точные локализованные названия (из `loc_en`, см. `06-master-data.md`):

| Группа | Категория | a | b | c | d |
|---|---|---|---|---|---|
| A | Attack | Attack Frequency | Heavy Damage | Aggressiveness | Dominance |
| B | Defense | Block | Evasion | Throw Escape | Composure |
| C | Technique | Accuracy | Judgment | Retaliation | Stage Use |
| D | Spirit | Close Battles | Comeback | Fighting Spirit | Concentration |
| E | Appeal | Respect | Ambition | Fairness | Versatility |

Соответствия со старыми названиями сообщества: Troublemaker=Attack Frequency, Heavy Hitter=Heavy Damage,
Aggressive=Aggressiveness, Overwhelming=Dominance, Block Up=Block, Dodge King=Evasion,
Escape Artist=Throw Escape, Composed=Composure, Precise=Accuracy, Discerning=Judgment,
Side Swapper=Retaliation, Stage User=Stage Use, Close Combatant=Close Battles, Underdog=Comeback,
Full of Fight=Fighting Spirit, Hyper Focused=Concentration, Respectful=Respect, Goal-Oriented=Ambition,
Fair and Square=Fairness, Myriad=Versatility.

Подтверждено названия и группировка по 4 (ключи `TEXT_000_UI_PROFILE_010..014` + `TEXT_000_UI_PLAYSTYLE_001..020`).
Маппинг групп `A..E` → Attack/Defense/Technique/Spirit/Appeal подтверждён сверкой с экраном CHART в игре
(23.12.2026: суммы игрока bankai `84/87/90/75/85` совпали точно). Соответствие подканалов `a..d`
конкретным сабстатам внутри группы — по порядку ключей 🟡.

Ошибка в текущем клиенте: `PrintPlayStyleRadar` усредняет 4 подканала и подписывает их как режимы
`Rnk/Qck/Lby/Plr`, а категории — как `Assault/Defense/Technical/Movement/Combo`. Это не режимы и не те названия;
правильно — сумма и таблица выше.

## Ранги и очки ✅/🟡

Поля:

- `mainCharaRank` + `mainCharaRankPoint` — ранг и очки главного персонажа (601/604);
- `charaBattleList[].rank` + `.rankPoint` — по каждому персонажу (100);
- `tekkenPower` — агрегатный показатель;
- в бинарнике есть поля результата боя `afterRank`, `afterRankPoint`, `afterTekkenPower`, `rankPoint`,
  `userWinPoint`, `userLosePoint`, `raiseRank`, бонусы за серию/реванш (см. `04-battle-history.md`).

Наблюдаемая калибровка (факты из ответов, не пороги):

| `rank` | Название | Наблюдаемые `rankPoint` |
|---:|---|---:|
| 25 | Tekken King | 196 728 – 199 248 |
| 26 | Tekken Emperor | 215 687 |
| 28 | Tekken God Supreme | 238 968 |
| 29 | God of Destruction | 265 502 – 271 176 |
| 30 | God of Destruction I | 308 847 – 309 330 |

Полная таблица рангов и младших тиров — в `06-master-data.md`.

- Точные пороги очков на тир в API не приходят 🟡.
- Почему у непрокачанных персонажей `rank=25` и ~197k очков — не объяснено ❓.

## Социальные данные ✅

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

Опкоды соцданных: 1500 (соперник), 1600 (друзья), 1601 (заявки), 1604 (ожидание), 1608 (поиск по токену),
1701 (блок-лист), 1800 (соперники/список). По `polarisId` можно найти `userId`, затем запросить 601.
