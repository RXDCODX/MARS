# 04. История боёв (opcode 2600)

⚠️ 23.12.2026 `2600` возвращает `result=0` и пустой `replayDetailList` для своей истории,
для известного игрока из захвата 14.12.2026 и для нового Tekken ID, при `battleVersion`
от `30301` до `40000`. Схема запроса, видимо, изменилась после патча; раздел ниже описывает
захват 14.12.2026.

✅ Тот же день, второй захват: игра шлёт `battleVersion: 30305`, и `2600` по `polarisId`
другого игрока вернул 15 записей `replayDetailList`. То есть версия боевого протокола
должна совпадать с текущим билдом (`30305` на 23.12.2026), иначе список молча пустой.
Проверено на чужом профиле: поля `1pPolarisId`/`2pPolarisId` содержат искомого игрока.

Проверено живым захватом 14.12.2026 (поиск по Tekken ID в игре). На экране «Повтор» список ограничен
**999 играми**; фильтры уменьшают выборку.


## Запрос ✅

```text
[ { "titleCd":"025448", "userId":"<backendUserId>", "session":"<session>", "platform":3 },
  [ 2600, "{\"playerType\":0,\"battleType\":0,\"charaId\":\"\",\"enemyCharaId\":\"\",\"tagType\":0,\"highlightFlag\":false,\"battleVersion\":30301,\"polarisId\":\"2Dj9b9itteLn\"}" ] ]
```

- `polarisId` — Tekken ID без дефисов; пустая строка = собственная история.
- `battleVersion` — версия боевого протокола/билда (на 14.12.2026 — `30301`; в записях `gameVersion` = `30302`).

## Фильтры (сопоставлены с UI) ✅

| Поле | Значение | Смысл |
|---|---|---|
| `battleType` | 1 | Быстрая игра (Quick Match) |
| `battleType` | 2 | Ранговая игра (Ranked Match) |
| `battleType` | 3 | Совместная игра (Group Match) |
| `battleType` | 4 | Своя игра / лобби (Player Match) |
| `battleType` | 0 | Все режимы (дефолт) |
| `playerType` | 0 | Все (дефолт) |
| `playerType` | 1 | Друзья |
| `playerType` | 2 | Подписки (follower) |
| `playerType` | 3 | Соперники (rival) |
| `charaId` | `""` | Все персонажи |
| `charaId` | `chr_0018` | Alisa (пример) |
| `enemyCharaId` | `chr_0029` | Leroy (пример) |
| `tagType` | 0 | Смысл не установлен ❓ |
| `highlightFlag` | false | Смысл не установлен ❓ |

Косвенное подтверждение `playerType`: выборка «Друзья» ~65 КБ, «Подписки» ~361 КБ, «Соперники» — пустой ответ
83 байта (соперников не было). Выборка без фильтра по игроку возвращает до 999 игр.
Отдельного запроса для TekkenBall-реплеев в захвате не появилось ❓.

## Ответ ✅

JSON-объект с ключом `replayDetailList`:

```json
{
  "replayDetailList": [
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
      "1pUserId": "076307221127110115",
      "1pPlayerName": "FCM|GarderG",
      "1pPolarisId": "2Dj9b9itteLn",
      "1pOnlineId": "...",
      "1pNgWordFlag": 0,
      "1pPlatform": 3,
      "1pRank": 35,
      "1pTekkenPower": 502673,
      "1pCharaId": "chr_0008",
      "1pWinRoundNum": 3,
      "1pTagType01": 0, "1pTagType02": 0, "1pTagType03": 0, "1pPlayerTag": 0,
      "2pUserId": "482592191123222051",
      "2pPlayerName": "Fps|Costin",
      "2pPolarisId": "3GNtiRqGqgnB",
      "2pOnlineId": "...",
      "2pNgWordFlag": 0,
      "2pPlatform": 3,
      "2pRank": 35,
      "2pTekkenPower": 398505,
      "2pCharaId": "chr_0017",
      "2pWinRoundNum": 1,
      "2pTagType01": 0, "2pTagType02": 0, "2pTagType03": 0, "2pPlayerTag": 0
    }
  ]
}
```

Семантика полей:

- `battleId` — идентификатор боя; `battleType` — режим (1/2/3/4, см. фильтры);
- `winResult` — результат для 1p: `1` — победа 1p, `2` — победа 2p (по наблюдениям: 1=победа, 2=поражение 1p);
- `totalRoundNum` — число раундов; `1pWinRoundNum`/`2pWinRoundNum` — взятые раунды;
- `battleAt` — unix-время; `viewNum` — число просмотров; `highlightFlag`;
- `stageId` — код стадии; названия — из `stage_list` (`06-master-data.md`):
  `stg_0100` ARENA, `stg_0700` FALLEN DESTINY, `stg_1100` INTO THE STRATOSPHERE,
  `stg_1500` ELEGANT PALACE, `stg_1600` MIDNIGHT SIEGE, `stg_1700` SEASIDE RESORT;
- `1p*/2p*` — данные обоих участников: имена, Tekken ID (`PolarisId`), onlineId, платформа,
  ранг (`rank`), Tekken Power, персонаж (`CharaId`), теги;
- **rank points в записи нет** — только ранг и Tekken Power; очки берите из 601/100.
- В записях выборки один и тот же игрок может быть как 1p, так и 2p; фильтровать/нормализовать по `*PolarisId`.

## Размер ответа и потери пакетов ⚠️

- Полный ответ на 999 игр — около **780 КБ JSON** (MessagePack-строка ~780 281 байт).
- В живом захвате на четырёх интерфейсах было поймано только 202 566 байт из-за потери пакетов;
  восстановлено 259 полных записей парсером по балансу скобок. Для полного ответа снимайте один активный
  интерфейс (на машине исследования трафик шёл через AmneziaVPN / NPF index 4 либо Ethernet, когда VPN выключен),
  увеличивайте буфер и повторяйте.
- Признаков пагинации в запросе нет; полная схема за пределами `replayDetailList` неизвестна ❓.
- В `playerName` встречаются символы, ломающие строгий JSON-парсер (`Invalid control character`) — используйте
  `json.loads(..., strict=False)` или чистку.

## Связанные данные в бинарнике 🟡

В `Polaris-Win64-Shipping.exe` рядом с JSON-ключами есть поля, которые в пойманных ответах 2600 не встречались,
но относятся к боям/статистике:

- результат боя: `afterRank`, `afterRankPoint`, `afterTekkenPower`, `rankPoint`, `userWinPoint`,
  `userLosePoint`, `enemyWinPoint`, `enemyLosePoint`, `raiseRank`, `userRankUpBonus`,
  `userWinStreakBonusValue`, `userWinStreakBonusRate`, `userRevengeMatchBonusValue`, `userRevengeMatchBonusRate`,
  `enemyData`, `enemyCharaId`, `stageList`, `RageartsRoundNum`, `ThrowEscapeSuccessRate`, `LowerGuardRate`,
  `ZoneRoundNum`, `DashCancelRoundNum`, `ZoneDriveRoundNum`, `lagSwitchCount`, `playStyleData`,
  `otherCharaRank`, `otherCharaRankPoint`;
- статистика игрока: `charaBattleList, rankChangeBattleWinRate, perfectWinRate, greatWinRate, finalRoundWinRate,
  punishComboDamage, counterComboDamage, zoneDamage, playSideSelectRate, playerMatchStreak, playerMatchMaxStreak,
  tournamentJoinCount, tournamentChampionCount, maxRankPoint, rankMatchWinCount, rankMatchBattleCount,
  rankMatchStreak, rankMatchMaxStreak, quickMatch..., playerMatch..., lobbyMatch..., tournament..., tekkenBall...`.

Опкод, отдающий эти поля (экран Profile → Fighter Stats), пока не пойман ❓.

## Реплеи (UE HTTP streaming) 🟡

В бинарнике: `/Script/HttpNetworkReplayStreaming`, шаблоны URL
`%<base>replay/<id>/users`, `/event?group=<group>`, `/file/replay.header`, `/file/stream.<n>`,
`/viewer/<viewerId>`, `/startDownloading?user=<user>`. UI: `WBP_UI_Replay`, `WBP_UI_Replay_List`,
`WBP_UI_Replay_Info`, `WBP_UI_Replay_IDPlayer`. Базовый URL replay-стриминга в снятой сессии не встречался ❓.
