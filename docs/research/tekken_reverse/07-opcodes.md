# 07. Карта опкодов `apimanager/run`

Опкод — номер действия внутри `POST /025448/api/apimanager/run`.
Значения могут меняться с патчами игры. Таблица собрана по декодированным TCP-потокам
(не по порядку экспортированных файлов — тот порядок даёт ошибки).

Опкод в MessagePack-конверте кодируется беззнаковым целым (`0xcd` для `601`/`2600`).
`int64` (`0xd3`) сервер отвергает: `result=1`, `API番号が不正です` (проверено 23.12.2026).


## Проверенные ✅

| Opcode | Payload запроса | Ответ (JSON-ключи) |
|---:|---|---|
| 100 | `{"areaId","language","place","version","pUserId"}` | **своя сводка**: `polarisId, firstFlag, banType, crossplayOffFlag, playerName, tekkenPower, charaBattleList, playStyleData, playerTag, seasonId, seasonResetFlag, past*BattleCount` |
| 101 | `{}` | `notifyList, informationList, systemConfigVersion` |
| 102 | `{"searchType","word"}` | **поиск игрока**: `userList[].userListData` — `userId, pUserId, playerName, polarisId, onlineId, platform, mainCharaId, mainCharaRank, userStatus, atTime, friend/follow/rival/blockStatus`. `searchType=2`, `word=<Tekken ID без дефисов>` (проверено 23.12.2026) |
| 105 | `{"country","language"}` | `distributeList, disconnectNotice` |
| 204 | `{"language","place"}` | `lobbyList` |
| 256 | заголовок без user/session | окружение: `[0, cosmosUrl, polarisUrl]` (совпадает с `get_env_v3`) |
| 601 | `{"userId"}` или `{"polarisId"}` | **профиль**: `pUserId, playerName, polarisId, onlineId, platform, areaId, language, mainCharaId, mainCharaRank, mainCharaRankPoint, tekkenPower, customization, playStyleData, соцстатусы` |
| 604 | `{"userId": "<свой backendUserId>"}` | свой профиль; та же схема, что 601 |
| 1200 | `{"language","country","transitionSourceType",...}` | витрина: `storeId, itemList, showcasePickupList, showcaseList, remainingTime` |
| 1202 | `{}` | `notifyFlag` |
| 1204 | `{"language","country"}` | `detailList` |
| 1205 | `{}` | `storeId, sellDataList` |
| 1401 | `{}` | `dataList` |
| 1500 | `{}` | `followList` |
| 1600 | `{}` | `friendList` |
| 1601 | `{}` | `applyingFriendList` |
| 1602 | `{"targetUserId","socialRequestSource":2,"battleType":-1,"commentBoardDetailSetting":""}` | отправить заявку в друзья: `targetUserId` — внутренний `userId` из 102; у получателя заявка видна в `1604` с `friendStatus=4` (проверено 25.12.2026) |
| 1604 | `{}` | `awaitingFriendList` (входящие заявки) |
| 1605 | `{"targetUserId","socialRequestSource":2}` | принять входящую заявку: игрок переходит в `1600 friendList` с `friendStatus=2` (проверено 25.12.2026) |
| 1608 | `{"token":"<steamId>"}` | `pFriendList` (платформенные/Steam-друзья; `token` фактически игнорируется) |
| 1701 | `{}` | `blockList` |
| 1800 | `{}` | `rivalUserId, userListData` |
| 2300 | `{"place":"5"}` | `infoList` (новости) |
| 2500 | `{}` | `itemList` (инвентарь/контент) |
| 2503 | `{"token":"<steamId>","dlcAppId":[...]}` | `cheatCheck` |
| 2600 | `{"playerType","battleType","charaId","enemyCharaId","tagType","highlightFlag","battleVersion","polarisId"}` | **история боёв**: `replayDetailList[]` |
| 2700 | `{"leaderboardType","seasonId","upperRanking","platformFlag","charaId","seasonFlag","friendFlag"}` | **список лидеров**: `rankingList[]` |
| 2701 | то же без `upperRanking` | своя позиция: `ownRanking, ownScore, ownRank, ownCharaId, ownTitleTextId1, ownTitlePlateId1, totalRankingNum` |
| 2900 | `{"transitionSourceType","transitionSourceId"}` | Fight Pass (большой ответ) |
| 2901 | `{}` | Fight Pass детали (`roundNum, fightpassName, fightpassLvNow, ...`) |
| 2902 | `{}` | Fight Pass награды (`rewardList, vcTotalAmount, ...`) |
| 3001 | `{}` | пустой массив (служебная проверка) |

Также в трафике встречались `result=0`, `result=1` и служебные вызовы без опкода (kpi, agree_kpi,
get_env_v3, get_tracking_num, auth) — они идут на REST-пути `/000000/api/...` и `/025448/api/...`,
а не через `apimanager/run`.

## Важное

- **601** — профиль любого игрока (по `userId` или `polarisId`).
- **2600** — история боёв любого игрока по `polarisId`; пустой `polarisId` = своя.
- **2700/2701** — лидерборды. `2700` с `friendFlag=true`, `leaderboardType=2` и `charaId` отдаёт
  ранг и очки персонажа для друзей (см. `05-leaderboards.md`); для чужого игрока вне друзей — только 601.
- **100** — только свои данные: `pUserId` игнорируется (проверено 14.12.2026). Из ответа `100`
  полезен общий `seasonId` для запросов `2700`.
- Ошибка в `opcode_scan.csv` старого репозитория: для payload `{"areaId":"6",...}` указан опкод `88`,
  тогда как декодированный MessagePack даёт `100`. Верить только сырым объектам/потокам.

## Семантика `result`

- `0` — успех;
- `1` — как правило, протухшая/чужая/уже использованная rolling-сессия (payload `null` или пустой).
