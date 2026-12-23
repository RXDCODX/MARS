# 06. Мастер-данные игры

## Датасеты tekken-tkdata.com ✅

Сайт «Polaris TK Database» отдаёт мастер-данные игры обычными JSON-файлами; reverse-инжинирить pak и память
для справочников не нужно.

```text
https://tekken-tkdata.com/data/GameVersions.json
https://tekken-tkdata.com/data/<version>/fbsdata/<dataset>.json
https://tekken-tkdata.com/data/<version>/localize/loc_en.json
```

`GameVersions.json` на 14.12.2026: `latest = "3.03.01"` (также 3.02.01, 3.01.01).

| Файл | Содержимое |
|---|---|
| `fbsdata/character_list.json` | `character_code` (`chr_XXXX`), `full_name_key`, `is_playable`, `is_selectable`, `sort_order` |
| `fbsdata/rank_list.json` | группы рангов: `rank` → `text_key` / `name` |
| `fbsdata/stage_list.json` | `stage_code` (`stg_XXXX`), `stage_name_key`, `level_name`, флаги онлайна/ранкеда |
| `fbsdata/jukebox_list.json`, `customize_item_*_list.json` | музыка, предметы кастомизации |
| `localize/loc_en.json` | плоский словарь текст-ключ → строка |
| `motbin/*` | мувлисты (не относится к HTTP API) |

Имена не пересекаются с API один-в-один: API отдаёт `chr_XXXX` / `stg_XXXX` / номер ранга, а человекочитаемые
названия берутся из этих датасетов.

## Персонажи `charaId` ✅

В фильтрах API `""` = **All**. В мастер-данных есть служебная запись `chr_9999` с именем «All», но API-фильтры
используют пустую строку.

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

- `chr_0025`–`chr_0027`, `chr_0030`, `chr_0031` в данных 3.03.01 отсутствуют — это не пропуски таблицы.
- `chr_0037` (Azazel) помечен как неигровой и в фильтрах не появляется.
- В датасете также есть `chr_1000`–`chr_1005` (служебные/пустые) и `chr_9999` (All).

## Ранги ✅

Из `rank_list.json` + `loc_en`:

| `rank` | Название |
|---:|---|
| 0 | Beginner |
| 1 | 1st dan |
| 2 | 2nd dan |
| 3 | Fighter |
| 4 | Strategist |
| 5 | Combatant |
| 6 | Brawler |
| 7 | Ranger |
| 8 | Cavalry |
| 9 | Warrior |
| 10 | Assailant |
| 11 | Dominator |
| 12 | Vanquisher |
| 13 | Destroyer |
| 14 | Eliminator |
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

В датасете три группы (`group_id` 1, 200, 300): группа 1 обрывается на 29, группы 200/300 включают 30–37.
В ответах API наблюдались тиры 30–36, т.е. актуальные сезоны используют расширенную группу.

## Стадии `stageId` ✅

Полный список — в `stage_list.json`. Основные (selectable) коды:

| `stageId` | Название |
|---|---|
| `stg_0100` | ARENA |
| `stg_0101` | ARENA (UNDERGROUND) |
| `stg_0200` | URBAN SQUARE (EVENING) |
| `stg_0201` | URBAN SQUARE |
| `stg_0300` | YAKUSHIMA |
| `stg_0400` | COLISEUM OF FATE |
| `stg_0500` | REBEL HANGAR |
| `stg_0700` | FALLEN DESTINY |
| `stg_0900` | DESCENT INTO SUBCONSCIOUS |
| `stg_1000` | SANCTUM |
| `stg_1100` | INTO THE STRATOSPHERE |
| `stg_1200` | ORTIZ FARM |
| `stg_1300` | CELEBRATION ON THE SEINE |
| `stg_1400` | SECLUDED TRAINING GROUND |
| `stg_1500` | ELEGANT PALACE |
| `stg_1600` | MIDNIGHT SIEGE |
| `stg_1700` | SEASIDE RESORT |
| `stg_1800` | GENMAJI TEMPLE |
| `stg_1900` | PHOENIX GATE |
| `stg_2200` | BAOBAB HORIZON |
| `stg_9000` | BEACHSIDE |

Демо/варианты (`_01xx`, `_Demo*`, `stg_0600` PAC-PIXELS и т.п.) в фильтрах не участвуют.

## Локализация плейстайла ✅

`loc_en.json` содержит тексты `TEXT_000_UI_PROFILE_010..014` (категории) и
`TEXT_000_UI_PLAYSTYLE_001..020` (сабстаты). Соответствие `Aa..Ed` — в `03-profile.md`.

## Дамп из памяти игры (альтернатива) 🟡

Если датасет недоступен, таблицы можно достать из памяти запущенной `Polaris-Win64-Shipping.exe`:
мастер-таблица содержит записи `chr_XXXX` с текст-ключами `TEXT_000_UI_CHARACTER_0NN` / `_FULL_0MM`,
а в куче лежит таблица локализации `TEXT_000_UI_CHARACTER_FULL_NNN → строка`. Так были впервые получены
`chr_0014` = Lili и `chr_0018` = Alisa. Для регулярной работы проще и надёжнее JSON-датасеты.
