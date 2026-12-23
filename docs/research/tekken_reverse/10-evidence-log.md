# 10. Доказательная база и журнал проверок

## Материалы в `D:\VS\WireMCP`

| Путь | Что даёт |
|---|---|
| `decrypt_captures/tekken_decrypt_capture_20260313_181920/capture_fixed.pcapng` + `sslkeys.log` | дешифрованная сессия: 1860 HTTP/2-кадров, профили, сводка, соцданные |
| `.../http2_verbose_backend.txt`, `friend_profile_evidence.txt` | дамп HTTP/2 и доказательство профильного запроса (frame 38664 → 38940) |
| `exported_http2/` (~270 объектов) | тела HTTP/2-запросов и ответов |
| `opcode_scan.csv` | карта опкодов (с ошибками — см. `07-opcodes.md`) |
| `profile_jinjer.json`, `profile_response_hex.txt` | JSON профиля 601 и сырой MessagePack-ответ |
| `TekkenProfileClient/` | C#-клиент auth/profile/tekkenid, `CosmosSession.cs` |
| `TEKKEN8_API_RESEARCH.md` | исходный монолитный текст исследования |
| `H:\SteamLibrary\steamapps\common\TEKKEN 8\Polaris\Binaries\Win64\Polaris-Win64-Shipping.exe` | имена JSON-полей, UI-текст-иды, replay-шаблоны, классы Polaris/Diarkis |

Временные материалы живого захвата 14.12.2026 (вне репозитория):
`%TEMP%\opencode\tekken_live_20261214\` — pcapng, `sslkeys.log`, дампы ответов 2600/2700 и JSON-выгрузки.

## Проверки на живой игре (14.12.2026)

1. **Запуск и ключи.** Steam + `SSLKEYLOGFILE` → keylog ~182 КБ, HTTP/2 расшифрован.
   Прямой запуск `TEKKEN 8.exe` → exit code 53.
2. **Повторная проверка протокола.** Подтверждены auth, `100` (сводка), `604`, `601` (профиль по `userId`
   после поиска по Tekken ID), `1701`, `204` (лобби) и др.
3. **История боёв — opcode 2600.** Поиск по Tekken ID `2Dj9b9itteLn`. Запрос 2600 с `polarisId` вернул
   `replayDetailList`; из обрезанного 202 566 байт ответа восстановлено 259 записей. Распределения:
   `battleType` 2×135, 4×119, 3×5; `winResult` 1×176, 2×83; `gameVersion` 30302.
4. **Фильтры 2600.** Последовательные поиски в UI дали: `battleType` 1/2/3/4 = Quick/Ranked/Group/Player;
   `playerType` 1/2/3 = друзья/подписки/соперники; `charaId chr_0018` = Alisa, `enemyCharaId chr_0029` = Leroy.
5. **Лидерборды — 2700/2701.** Переключение вкладок/фильтров дало:
   `leaderboardType` 1/2/3 = Мастерство TEKKEN / Очки ранга / Победы в ранговых боях;
   `friendFlag` true/false = Друзья/Топ; `platformFlag` false/true = All/Steam (в топе All были платформы 3,8,9,
   в Steam — только 3); `seasonId` 1/2/3; `charaId` фильтрует персонажа.
6. **Пагинация лидерборда.** Скролл: `upperRanking` в запросе 2700 = стартовая позиция; ответы дают 25 записей
   с `ranking` N..N+24 (N = 23, 58, 76, 114, 132, 2073, 4238, 5527 и т.д.).
7. **Проверка opcode 100 с чужим `pUserId`** (ручной пробный запрос через HTTP/2):
   запрос с `pUserId=76561199097223166` (JINJER) вернул `result=0`, но в ответе — своя сводка
   (`polarisId 2jDRYgYEBjH4`, `playerName RXDCODX`, `tekkenPower 385786`, 43 записи `charaBattleList`).
   Вывод: 100 игнорирует `pUserId`, отдаёт только владельца сессии.
   Побочный эффект: использованный токен провернул rolling-сессию игры; игра получила `result=1`,
   отвалилась от серверов и через несколько секунд сама вызвала `/000000/api/user/auth` и продолжила работу
   (видно в post-probe захвате).
8. **Персонажи/ранги/стадии/локализация.** Полная таблица получена из датасетов tekken-tkdata.com
   (`3.03.01`) и сверена с трафиком (`chr_0014` Lili, `chr_0018` Alisa, `chr_0029` Leroy, `chr_0044` Armor King).

## Как проверялся опкод

Для каждого TCP-потока брались тела запроса и ответа, декодировались MessagePack-декодером и сопоставлялись
по потоку/HTTP2-stream. Простое чтение экспортированных объектов по порядку даёт сдвиг пар «запрос → ответ»
и неверные опкоды.
