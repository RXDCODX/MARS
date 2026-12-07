# Миграция компонентов на `HubAdapter`: что уже сделано и что мешает

Документ описывает результат первой попытки переноса подписок с
`useSignalREffect` на `useOverlayEvent` и то, что остановило перенос целиком.
Список невосстановленных подписок получен автоматически из исходников, а не
по памяти.

## Инвентаризация подписок

Из 22 подписок **переведены все 22**. Таблица ниже — что переведено и что при
этом оказалось не тем, за что принимали.

| Подписка                                              | Файл                                    | Что вскрылось при переносе                                            |
| ----------------------------------------------------- | --------------------------------------- | --------------------------------------------------------------------- |
| `Credits`, `MichaelJackson`, `PhonkEdit`, `explosion` | четыре компонента                       | без полезной нагрузки; имя `explosion` → `Explosion`                  |
| `adhd`                                                | `ADHDLayout/ADHDController.tsx`         | имя в нижнем регистре; число из поля `seconds`                        |
| `fumofriday`                                          | `FumoFriday/FumoFridayController.tsx`   | имя в нижнем регистре **и** поле `color` против читаемого `chatColor` |
| `AutoMessage`                                         | `AutoMessageBillboard/…`                | строка лежит в поле `message`                                         |
| `AllRefund`, `GaoAlert`                               | два компонента                          | полезная нагрузка в `bytes`                                           |
| `MikuMikuBeam`                                        | `MikuMikuBeam/…`                        | `repeated bytes` — список списков                                     |
| `NewMessage`, `DeleteMessage`                         | `ChatHorizontal`, `ChatVertical`        | ждали два аргумента; `deletemessage` в нижнем регистре                |
| `Highlite`                                            | `HighliteMessage/Message.tsx`           | ждал два аргумента                                                    |
| `alert`, `alerts`                                     | `PyroAlerts/PyroAlerts.tsx`             | имена в нижнем регистре; `alerts` несёт список                        |
| `RandomMem`                                           | `RandomMem/RandomMem.tsx`               | полезная нагрузка — `MediaPayload`                                    |
| `MakeScreenParticles`, `MakeScreenEmojisParticles`    | `ScreenParticles/Manager.tsx`           | обе в `bytes`                                                         |
| `TiktokEdit`                                          | `TikTokBigEdit/TikTokLayoutManager.tsx` | имя в нижнем регистре; ждал два аргумента                             |
| `TunaMusicInfo`                                       | `SoundRequest/CurrentTrack/…`           | хаба Tuna на сервере не было                                          |

Отдельно переведены четыре прямых `.build()` и обёртки: `wrapper.tsx`,
`mikuMondayStore.ts`, `twitchStore.ts`, `VideoScreen.stories.tsx`.
`twitchStore` подписывался на `posttwitchinfo` и держал **пятое** соединение к
хабу оверлея при уже поднятом общем.

### Что ещё тянуло `signalr-clients`

> **Историческая часть.** Каталог `src/shared/api/signalr-clients` и пакет
> `react-signalr` удалены, и таблица ниже описывает состояние до переноса.
> Состояние после переноса — в разделе «Итог» в конце файла.

Каталог `src/shared/api/signalr-clients` и пакет `react-signalr` удалить
**нельзя**: на них остались четыре потребителя, и все — через бочку
`@/shared/api`, а не прямым путём, поэтому поиск по путям их не находит.

| Файл                                                    | Нужен хаб    | Есть на сервере (до переноса) |
| ------------------------------------------------------- | ------------ | ----------------------------- |
| `Scoreboard/AdminPanel/store/scoreboardStore.ts`        | Scoreboard   | нет                           |
| `SoundRequest/Player/hooks/useSoundRequestPlayer.ts`    | SoundRequest | нет                           |
| `SoundRequest/VideoScreen/store/useVideoScreenStore.ts` | SoundRequest | нет                           |
| `Site/Pages/LogsPage/hooks/useLogsData.ts`              | Logger       | нет                           |

`AudioControllerHub` и `VoiceRecognitionHub` не используются нигде и могут быть
удалены сразу — они ни на что не подписаны.

Чтобы удалить каталог, нужны три серверных хаба: `ScoreboardHub`,
`SoundRequestHub`, `LoggerHub`. `MARS.Alerts` держит широковещатели `Tuna` и
`Telegramus`, так что по образцу `TunaHubRelay` это рядовая работа, но объём
её — отдельный шаг.

## Что сделано и остаётся в проекте

- `src/shared/realtime/overlayHub.ts` — реестр адаптера стал наблюдаемым.
  Раньше `setOverlayAdapter` менял значение молча: компонент, смонтированный
  раньше `start()`, получал `null` во время рендера и больше не перерисовывался,
  то есть терял подписку навсегда. Теперь есть `subscribeToOverlayAdapter`, и
  значение читается через `useSyncExternalStore`.
- `src/shared/realtime/useOverlayAdapter.ts` — один хук на чтение адаптера для
  подписки и для вызова, чтобы они не разошлись по разным соединениям.
- `src/shared/realtime/useHubInvoke.ts` — вызов метода хаба с проверкой имени
  по карте `HubInvocationMap`.
- `src/shared/realtime/hubAdapter.ts` — карта вызовов дополнена реальными именами
  команд оверлея.
- `tests/.../useOverlayEvent.test.ts` — три теста на гонку старта: подписка на
  адаптер, появившийся после монтирования, и отписка от прежнего при смене.
- `overlayPayload.ts` — разбор полезной нагрузки по измеренному формату.
- `src/tests/subscriptionLifecycle.test.tsx` — проверка того, что размонтированный
  компонент не остаётся подписчиком. Автоочистки в проекте не было: тесты
  протекали друг в друга, и проверка на получение события могла проходить
  засчёт компонента из соседнего теста.
- Переведены компоненты: `Credits`, `MichaelJackson`, `PhonkLayoutManager`,
  `ExplosionVideo`, `ADHDController`.

Компоненты переведены **не все** — см. таблицу и следующий раздел.

## Почему перенос был остановлен

> **Историческая часть.** Остановка была снята: подписки переведены, хабы на
> сервере появились, `signalr-clients` и `react-signalr` удалены. Разбор ниже
> объясняет, почему автоматический перенос нельзя было довести механически.

Автоматический перенос 22 подписок выполнил замену вызовов, и компилятор тут же
назвал то, что невозможно увидеть иначе.

### 1. Имена подписок разошлись с контрактом

Работали только потому, что резолвер SignalR регистронезависим:

| В коде было       | В контракте       | Файл                                  |
| ----------------- | ----------------- | ------------------------------------- |
| `adhd`            | `Adhd`            | `ADHDLayout/ADHDController.tsx`       |
| `explosion`       | `Explosion`       | `ADHDLayout/ExplosionVideo.tsx`       |
| `fumofriday`      | `FumoFriday`      | `FumoFriday/FumoFridayController.tsx` |
| `alert`, `alerts` | `Alert`, `Alerts` | `PyroAlerts/PyroAlerts.tsx`           |
| `deletemessage`   | `DeleteMessage`   | `ChatVertical/ChatVertical.tsx`       |

Само по себе это полезно: с типизированным хуком расхождение видно на сборке.

### 2. Форма события не совпадает с кодом компонентов

Сервер отдаёт **одно** proto-сообщение на событие. Клиент написан под другую
форму — местами два аргумента:

| Подписка        | Ожидает компонент                       | Приходит                     |
| --------------- | --------------------------------------- | ---------------------------- |
| `NewMessage`    | `(id: string, message: ChatMessage)`    | `{ id, messageJson }`        |
| `Highlite`      | `(message: ChatMessage, color: string)` | `{ id, message, color }`     |
| `DeleteMessage` | `(id: string)`                          | `{ id }` — совпадает         |
| `AutoMessage`   | `(message: string)`                     | `{ message }` — не совпадает |
| `Adhd`          | `(seconds?: number)`                    | `{ seconds }` — не совпадает |

Расхождение прикрывалось тем, что полезная нагрузка объявлена как `unknown`:
компилятор не мог проверить форму, и всё, что оставалось, — поверить сигнатуре
на глаз. Стор это обходит распаковкой (`unpackWaifuRoll`), а компоненты — нет.

### 3. В proto полезная нагрузка лежит в `bytes` — и едет массивом байт

Это была главная неизвестная, и она измерена:
`tests/MARS.Alerts.Tests/Hubs/OverlayPayloadWireFormatTests.cs`.

Ожидание было обратным. По отображению protobuf поле `bytes` полагается
base64-строкой, и клиент, написанный на это предположение, получил бы вместо
сообщения строку, из которой `JSON.parse` вернул бы мусор. Фактически
`System.Text.Json` сериализует `ByteString` как **массив чисел**:

```json
{"newMessage":{"id":"42","messageJson":[123,34,116,101,120,116,34,…]}, …}
```

Значит браузеру надлежит собрать `Uint8Array`, декодировать UTF-8 и только потом
парсить JSON.

Измерением вскрылось и второе, чего не предполагал: **незаполненные ветки `oneof`
приезжают как `null`, а не отсутствуют.** Ключ есть у всех 36 веток, поэтому по
наличию ключа событие не опознать — различать надо по `eventCase` или по
единственному не-`null` значению. Побочно на каждое событие едет около
тридцати пяти ключей с `null`.

Фактическая форма события `NewMessage`, одним замером:

| Поле               | Форма                 |
| ------------------ | --------------------- |
| `id`               | строка                |
| `messageJson`      | массив байт           |
| `adhd.seconds`     | число                 |
| `gaoAlert`         | имя ветки в camelCase |
| остальные 35 веток | `null`                |

### 4. Восемь команд не имеют серверной реализации

Компоненты вызывают `invoke` для `MuteAll`, `UnmuteSessions`, `ObsFreeze`,
`ObsUnfreeze`, `ExplosionGo`, `MikuMikuDeleteTwitchMessages`, `LogError`,
`TwitchMsg`. Из них на сервере есть только `LogError` и `TwitchMsg`
(`TelegramusGrpcService`, gRPC). Остальные шесть не реализованы нигде: ни в
`OverlayHub`, ни в gRPC-сервисах. Это наследие монолита.

`MARS.Alerts` ссылается только на `MARS.Shared`, поэтому реализация потребовала
бы сервис-клиентов (OBS, Commands) и проверки прав — отдельная работа, не
входящая в перенос клиента.

Имена перечислены в `HubInvocationMap` явно, с этим предупреждением: иначе
несуществующий метод и опечатка выглядели бы одинаково.

## Итог: что из этого выяснилось и что сделано

Разделы выше — разбор, который предшествовал переносу. Он остаётся верным по
существу: расхождения в именах, в форме события и в байтовых полях были
настоящими. Ниже — что с каждым пунктом в итоге, чтобы документ не читался как
план невыполненной работы.

### Форма на проводе

Проверена фактическим измерением, а не предположением, и оказалась не той, что
написана в пунктах 2 и 3. Реле хаба отправляет в метод **содержимое ветки**
`oneof`, а не конверт `TelegramusEvent`: `SendCoreAsync(имя, [notification.Ветка])`.
Поэтому браузер получает `{ id, messageJson }`, а не объект с тридцатью шестью
ключами. Первая версия клиентского разбора искала ветку внутри объекта по
единственному непустому полю и на реальном проводе возвращала первое поле ветки.

Замерённые факты, на которых стоит код:

- ветки с `bytes` едут массивом чисел, а не base64-строкой;
- имена полей — camelCase;
- перечисления едут **именами**: настройка MVC на хабы не действует, свой
  сериализатор у SignalR, см. `AddMarsSignalR` в `MARS.Shared`.

Форму закрепляют тесты на стороне C#, которые сериализуют именно то, что уходит
в метод хаба, а не конверт: `OverlayPayloadWireFormatTests`,
`TunaHubRelayTests.Relay_argument_is_the_branch_content_not_the_envelope`.

### Хабы

`OverlayHub`, `TunaHub` (`/hubs/overlay`, `/hubs/tuna` в `MARS.Alerts`),
`ScoreboardHub` (`/hubs/scoreboard`) и `SoundRequestHub` (`/hubs/soundrequest`)
существуют и обслуживаются. Клиентские команды очереди звуковых запросов
вынесены в `ISoundRequestPlayback`, и его зовут и gRPC-сервис, и хаб: логика не
расходится между транспортами.

`LoggerHub` не появился и не появится: логи уходят в Loki через Grafana Alloy,
REST-эндпоинта логов в `MARS.Admin` нет by design.

### Восемь команд без серверной реализации

Так и остаётся: ни один из восьми методов карты `HubInvocationMap` хабом не
обслуживается. `LogError` и `TwitchMsg` существуют только как методы gRPC-сервиса
`TelegramusGrpcService`, а браузер до gRPC не ходит. Отказ такого вызова больше
не превращается в «Unhandled promise rejection»: `useHubInvoke` пишет одно
сообщение на метод, а перечень и его контракт сторожит
`OverlayHubContractTests` на стороне C#.

### События без издателя

Девятнадцать событий из тридцати шести веток `oneof` не публикуются ниоткуда:
`ITelegramusNotifier` их объявляет, но вызова `notifier.Событие(` в `src/` нет
ни одного — семнадцать из тридцати шести вызываются, остальные девятнадцать нет.

Критерий проверки — именно `notifier.Событие(`, а не любое `.Событие(`. Разница
оказалась существенной: у `AddNewWaifu` есть одноимённый метод доменного сервиса
в `MARS.WaifuGacha` (`waifuRollService.AddNewWaifu`), и поиск по точке находит его,
пропуская событие. Прежде здесь стояло «одиннадцать» при тринадцати строках в
таблице, а реально не хватало шести; теперь число совпадает с перечислением и
пересчитывается тем же поиском.

| Событие                                                                          | Что читает клиент         |
| -------------------------------------------------------------------------------- | ------------------------- |
| `WaifuRoll`, `AddNewWaifu`, `ShowCurrentWife`, `MergeWaifu`, `UpdateWaifuPrizes` | `/waifu`                  |
| `FumoRoll`, `UpdateFumoPrizes`                                                   | `/fumo`                   |
| `FrogRoll`, `UpdateFrogPrizes`                                                   | `/frogs`                  |
| `MikuRoll`, `UpdateMikuPrizes`                                                   | `/miku-roll`              |
| `MikuMonday`                                                                     | `/MikuMonday`             |
| `AutoMessage`                                                                    | `/auto-message`           |
| `AudioQuizStart`, `AudioQuizStop`                                                | `/audio-quiz`             |
| `LeroyAlert`                                                                     | `/leroy`                  |
| `PostTwitchInfo`                                                                 | ключи Twitch API для чата |
| `MakeScreenEmojisParticles`                                                      | `/confetti`               |
| `AdhdConfig`                                                                     | `/adhd`                   |

### Отдельно про `Highlite`

Событие доставляется: `HighlightedChatMessageListener` в
`MARS.Alerts.Application.TwitchRewards` реагирует на
`ChatEventMessageEvent.IsHighlighted` и отправляет `Highlite` через хаб. RickRoll
из монолита сохранён: с вероятностью из `AppSettings:RickRoll:Chance` вместо
подсвеченного сообщения уходит обычный алерт.

`HighliteEvent` несёт `{ id, message, color }`, где `message` — объект
сообщения чата. Клиент читает его через `normalizeChatMessage`, поэтому ник и
цвет рисуются из тех же полей, что и в чат-экранах. Старый строковый payload
(`message` — строка текста) остаётся рабочим фолбэком: плашка покажет текст без
ника, а не исчезнет.

Лицо берётся локально из бандла (`getRandomFace()`), а не с сервера: поле
`faceUrl` сервер не заполняет, и второй набор лиц в `wwwroot` не нужен.

Клиентская часть этих экранов написана, типизирована и покрыта тестами на
разбор формы, но сами события не придут, пока сервис, который их порождает, не
подключён. Это объём серверной части, а не переноса клиента, и он здесь
перечислен явно: иначе «переведены все 22 подписки» читалось бы как
«работают все 22 подписки».

Про `AdhdConfig` отдельно: у стороны сервера есть RPC
`TelegramusService.UpdateAdhdConfig`, но его никто не вызывает, и клиент
`GetAdhdConfig` не зовёт вовсе. То есть конфигурация раскладки на `/adhd` не
придёт никогда, хотя разбор её формы написан и покрыт тестами.

Отдельно про `WaifuRoll`: `SystemEventsConsumer` по `WaifuRollResult` зовёт
`notifier.Explosion()`, то есть результат ролла вайфу сейчас показывается как
взрыв на экране, а не как вайфу.
