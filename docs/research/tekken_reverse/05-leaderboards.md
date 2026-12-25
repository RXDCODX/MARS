# 05. Списки лидеров (opcode 2700 / 2701)

Проверено живым захватом 14.12.2026 (вкладка «Списки лидеров»). На каждое действие UI уходят **два** запроса:
2700 — сам список, 2701 — своя позиция.

## Запросы ✅

2701:

```text
[ 2701, "{\"leaderboardType\":1,\"seasonId\":\"3\",\"platformFlag\":false,\"charaId\":\"\",\"seasonFlag\":true,\"friendFlag\":true}" ]
```

2700 — то же самое + `"upperRanking":1`:

```text
[ 2700, "{\"leaderboardType\":1,\"seasonId\":\"3\",\"upperRanking\":1,\"platformFlag\":false,\"charaId\":\"\",\"seasonFlag\":true,\"friendFlag\":true}" ]
```

## Фильтры ✅

| Поле | Значение | Смысл |
|---|---|---|
| `leaderboardType` | 1 | «Мастерство TEKKEN» (`score` ≈ Tekken Power) |
| `leaderboardType` | 2 | «Очки ранга» (`score` = rank points) |
| `leaderboardType` | 3 | «Победы в ранговых боях» (`score` = число побед) |
| `friendFlag` | true | Друзья |
| `friendFlag` | false | Топ (общий список) |
| `platformFlag` | false | Все платформы (в выдаче встречаются 3, 8, 9) |
| `platformFlag` | true | Только Steam (платформа 3) |
| `seasonId` | `"1"` / `"2"` / `"3"` | сезон |
| `charaId` | `""` | все персонажи |
| `charaId` | `chr_XXXX` | конкретный персонаж (для типов 2 и 3; для типа 1 встречается `chr_0029` и т.п.) |
| `seasonFlag` | true | сезонный учёт (всегда true в снятых запросах) ❓ |
| `upperRanking` | 1 | стартовая позиция страницы (только 2700), шаг 25 |

Кнопка «На себя» отдельного запроса не порождает: 2701 всегда возвращает свои поля.

## Ответ 2701 — своя позиция ✅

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

- `ownRanking` — место в таблице (0, если не ранжирован);
- `ownScore` — значение таблицы (Tekken Power / очки ранга / число побед);
- `ownRank` — тир ранга (расшифровка — `06-master-data.md`);
- `ownCharaId` — выбранный персонаж;
- `totalRankingNum` — размер выборки: для топа упирается в **10000**, для друзей — число друзей (в примерах 5, 3, 2).

## Ответ 2700 — список ✅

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

- `index` — номер строки в выдаче (1..25);
- `ranking` — место в таблице;
- `score` — значение (`Tekken Power` / очки ранга / число побед);
- `rank` — тир ранга;
- в выдаче топа — 25 записей; для друзей — все друзья;
- своей записи в `rankingList` нет — свои поля берутся из 2701.

## Очки персонажа друга ✅

Проверено живым захватом и probe 25.12.2026: для друга `2700` с `leaderboardType=2`,
`friendFlag=true`, `seasonId` из `100`, `upperRanking=1`, `charaId=<персонаж>` возвращает
его `score` (очки ранга) и `rank` (тир ранга) в `rankingList[]`.

Запрос:

```text
[ 2700, "{\"leaderboardType\":2,\"seasonId\":\"3\",\"upperRanking\":1,\"platformFlag\":false,\"charaId\":\"chr_0018\",\"seasonFlag\":true,\"friendFlag\":true}" ]
```

Ответ (сокращён):

```json
{
  "rankingList": [
    { "index": 1, "ranking": 601, "playerName": "HowCarried.EWHK", "polarisId": "5T6rA5EggAyn",
      "score": 355000, "rank": 34, "charaId": "chr_0018" },
    { "index": 2, "ranking": 663, "playerName": "RXDCODX", "polarisId": "2jDRYgYEBjH4",
      "score": 346110, "rank": 33, "charaId": "chr_0018" }
  ]
}
```

- `score` — очки ранга, `rank` — тир ранга, `ranking` — место в мировом лидерборде;
- выдача — все друзья с очками за персонажа (при `charaId=""` — по одному на друга, его основной персонаж);
- выборка «Друзья» объединяет Tekken-друзей (`1600`) и платформенных друзей (`1608`);
- нужна дружба: у аккаунта Cosmos-сессии и игрока (`102` → `1602`, принять → `1605`);
- если игрока нет в списке друзей или у него нет очков за персонажа, записи в `rankingList` нет.
  Для не-друга `2700` с `friendFlag=false` показывает только глобальный топ (по 25 записей), не игрока.

## Пагинация ✅

`upperRanking` — **стартовая позиция (1-based)** в таблице:

- `upperRanking = 1` → записи с `ranking` 1..25;
- `upperRanking = N` → 25 записей с `ranking` N..N+24
  (например, `23` → 23..47; `2073` → 2073..2097; `5527` → 5527..5551).

UI ставит `upperRanking` по первой видимой строке при скролле (отсюда 23, 58, 76, 114, 132, 2073…),
следующую страницу можно запросить вручную: `upperRanking = prev + 25`.
Верхний предел — `totalRankingNum` (10000 для топа). Для `friendFlag=true` пагинация не нужна.

Ответы 2700 маленькие (~8 КБ), потери пакетов им не страшны.

**Парсинг:** в `playerName` встречаются управляющие символы, которые валит строгий JSON-парсер
(`Invalid control character`). Используйте `json.loads(..., strict=False)` или чистку строки.

Соответствие персонажей `charaId` и рангов — в `06-master-data.md`.
