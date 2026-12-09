# Lavalink — аудио-узел Discord

`MARS.Discord` больше не отправляет голос сам. С включением Discord DAVE (E2EE)
встроенный голос DSharpPlus перестал работать: бот заходит в канал по gateway,
но звук не доходит. Медиа отдаёт отдельный узел **Lavalink v4**, который DAVE
поддерживает; сервис остаётся управляющей стороной (ws-сессия, плеер, треки).

| Что | Где |
|---|---|
| Служба compose | `lavalink` в `docker-compose.yml` |
| Образ | `ghcr.io/lavalink-devs/lavalink:4.2.2` (закреплённый тег, из чужого registry) |
| Конфиг | `deploy/lavalink/application.yml`, монтируется только на чтение |
| Порт | `2333` внутри `mars-network`; на хост **не публикуется** |
| Метрики | `http://lavalink:2333/metrics`, задача `lavalink` в `infrastructure/prometheus/prometheus.yml` |
| Потребитель | `MARS.Discord`: `Lavalink__Host` / `Lavalink__Port` / `Lavalink__Password` |

## Как работает релей

Цепочка от сообщения чата до звука в голосовом канале:

1. `MARS.Twitch` публикует `ChatEventMessageEvent` в exchange
   `mars.chat-event-message`.
2. `MARS.TTS` (`TtsChatMessageListener` → `TtsQueueService`) синтезирует WAV и
   рассылает по хабу `/hubs/tts` событие `TtsAudioReady`: `id`, `messageId`,
   `wav`, `sampleRate`, `durationMs`, `user`, `text`. Синтез не начинается, пока
   к хабу не подключён хотя бы один слушатель — браузерный плеер или Discord:
   сообщение ждёт слушателя 5 секунд и затем отбрасывается.
3. `MARS.Discord` (`SignalRTtsHubClient`) принимает событие, а
   `DiscordTtsVoiceRelayService` кладёт WAV в `ITtsAudioBuffer.Put(id, wav)` и
   ставит в очередь воспроизведения ссылку
   `http://discord:8080/tts/audio/{id}` — это `ServiceEndpoints:Discord` плюс
   `/tts/audio/{id}`.
4. Внутренний `TtsAudioController` (`GET /tts/audio/{id}`) отдаёт байты WAV.
   Маршрута в YARP у эндпоинта нет, поэтому узел обращается к сервису напрямую
   по имени службы.
5. `GET /v4/loadtracks?identifier=<URL>` — узел сам скачивает WAV и возвращает
   `encoded`-строку. Клиент передаёт URL экранированным: в нём есть `?` и `&`.
6. `PATCH /v4/sessions/{nodeSessionId}/players/{guildId}` с телом
   `{ "track": { "encoded": "…" }, "volume": 100 }` запускает воспроизведение.
   Следующая фраза стартует после `TrackEndEvent` узла (ожидание
   `durationMs + 3 с`), поэтому хвост не обрезается, а дрейф расчётной паузы
   между фразами не накапливается. Если событие не пришло, релей откатывается
   на паузу `durationMs + 300` мс и пишет предупреждение. Очередь ограничена
   32 фразами: при переполнении отбрасывается старейшая. Событие сверяется по
   `track.info.identifier` (URL фразы), а не по `track.encoded`: узел 4.2.2
   перекодирует трек при воспроизведении, и encoded в событии отличается от
   выданного `loadtracks`; `reason` приходит в нижнем регистре (`finished`).

Медиа отправляет узел, сервис только управляет плеером. Бот сам ничего не
кодирует и не пишет в UDP: он входит в канал через gateway **op 4**
(`VOICE_STATE_UPDATE`), дожидается пары `VOICE_STATE_UPDATE` (`session_id`) и
`VOICE_SERVER_UPDATE` (`token`, `endpoint`), собирает из них
`DiscordVoiceSession` и передаёт её узлу тем же `PATCH`:

```json
{
  "voice": {
    "token": "…",
    "endpoint": "…",
    "sessionId": "…",
    "channelId": "…"
  }
}
```

`channelId` в voice-обновлении обязателен для Lavalink 4.2+ с DAVE: без него
узел отклоняет сессию.

WebSocket `ws://lavalink:2333/v4/websocket` нужен только для событий узла:
клиент ждёт `ready` и запоминает `sessionId` узла (это идентификатор сессии
Lavalink, а не голосовой сессии Discord). Команды узел в WebSocket не
принимает: на текстовое сообщение v4 отвечает предупреждением «please use the
REST api».

Маршрутизация включается, когда целевой пользователь заходит в заданный канал
(`DiscordConfig:TtsRelayTargetUserId` и `TtsRelayTargetVoiceChannelId`), и
снимается, когда он выходит, бота выкидывают из канала или узел теряет
соединение. Состояние дополнительно сверяется раз в 5 секунд по голосовому
кэшу gateway. Команды mute/stop из хаба (`TtsStopped`, `TtsStateChanged`)
очищают очередь и останавливают трек, не разрывая голосовую сессию.

Если WebSocket узла рвётся или `lavalink` перезапускается, клиент
переподключается сам и получает новый `sessionId`, но плееры старой сессии
узел теряет. Релей замечает смену `sessionId` в событии `ready`: уничтожает
старый плеер, заново входит в канал за свежими `token`/`endpoint` (кэш
координатора входа сбрасывается) и передаёт узлу новую voice-сессию. Фразы,
пришедшие во время восстановления, ждут его и играются после. Если
восстановление не удалось, релей выключается, очередь отбрасывается с
предупреждением, а монитор через 5 секунд повторяет полное включение.

## Почему не встроенный голос DSharpPlus

Discord включил для голоса DAVE (E2EE): медиапоток теперь шифруется на уровне
протокола, и одной передачи opus-кадров недостаточно. Встроенный голос
DSharpPlus (`DSharpPlus.Voice`) опирается на реализацию DAVE/MLS (koana),
которая под текущий стек не собирается. Пока она не работает, медиа-сессия не
поднимается, и наружу это выглядит обманчиво спокойно:

- бот заходит в канал, индикатор микрофона горит;
- звука нет, ошибок в логе может не быть;
- gateway-часть (op 4) проходит, ломается только шифрование медиа.

Поэтому медиа отдано узлу: Lavalink 4.2.2 реализует DAVE сам. Старый путь
удалён вместе с `DSharpPlus.Voice`, `WavToPcmConverter` и `AudioWriter`, так что
вернуть его можно только отдельной задачей и только с рабочей реализацией DAVE.

## Почему только HTTP

В конфиге включён ровно один источник — `sources.http: true`, остальные
(`youtube`, `soundcloud`, `twitch`, `bandcamp`, `vimeo`, `nico`, `local`)
выключены. Бот передаёт узлу готовые прямые URL (медиахранилище и внешние прямые
ссылки), а поиск и стриминговые платформы требуют сторонних плагинов и сети,
которых узлу не нужно. Это же снимает большинство причин, по которым Lavalink
обычно ломается после обновлений на стороне платформ.

## Пароль

Пароль один — `LAVALINK_PASSWORD` из файла окружения. Он попадает в два места:

1. в контейнер `lavalink` как переменная окружения; Lavalink подставляет её в
   `application.yml` сам (`password: "${LAVALINK_PASSWORD}"`);
2. в `MARS.Discord` как `Lavalink__Password`, чтобы клиент прошёл авторизацию.

Значение обязано быть непустым. Подстановка `${ИМЯ}` в Lavalink — простая замена
без умолчаний: синтаксис `${ИМЯ:-значение}` не поддерживается, а при отсутствии
переменной подставляется пустая строка, и узел остаётся без действующего пароля.
Поэтому у службы в compose стоит дефолт `${LAVALINK_PASSWORD:-mars}` — он
только для стенда разработки (и срабатывает в том числе на пустое значение), —
а боевой шаблон `.env.production.example` требует задать ключ явно.

Пароль защищает весь API узла, включая `/version`, — без заголовка
`Authorization` любой запрос получает `401`.

## Проверка

```bash
# Служба поднялась и узел принял конфиг (в конце — "ready to accept connections")
docker compose --env-file .env.production -f docker-compose.yml logs lavalink

# /version отвечает только с паролем: без заголовка 401, с ним 200 и номер версии.
# Пароль подставьте из своего .env.production (в оболочке он не экспортирован).
docker exec mars-prod-lavalink-1 \
  curl -s -H "Authorization: <LAVALINK_PASSWORD>" http://127.0.0.1:2333/version

# Метрики: тот же порт, отдельного порта у 4.2.2 нет
docker exec mars-prod-lavalink-1 curl -s http://127.0.0.1:2333/metrics | head

# Здоровье по мнению compose
docker inspect --format '{{.State.Health.Status}}' mars-prod-lavalink-1
```

Имя контейнера выводится из `name: mars-prod` и имени службы; отдельного
`container_name` в проекте нет ни у одного сервиса.

Healthcheck службы опрашивает `/version` тем же паролем из окружения контейнера.
Без пароля проверка всегда получала бы `401` и узел считался бы больным.

## Диагностика

Смотреть два контейнера:

```bash
docker logs --tail 200 mars-prod-lavalink-1
docker logs --tail 200 mars-prod-discord-1
```

Те же записи доступны в Loki и на Dashboard по сервисам `Discord` и
`lavalink`.

Признаки исправной цепочки в логе `discord`:

```text
Lavalink: WebSocket подключён к ws://lavalink:2333/v4/websocket
Lavalink: узел готов, sessionId …
Discord подключился к хабу TTS http://tts:8080/hubs/tts
```

Узел на уровне `INFO` печатает каждый шаг работы с фразой, но **без тела и без
query string** (см. предупреждение ниже):

```text
l.server.player.AudioLoaderRestHandler : Loaded track Unknown title
l.server.io.RequestLoggingFilter       : GET /v4/loadtracks
l.server.io.RequestLoggingFilter       : PATCH /v4/sessions/<sessionId>/players/<guildId>
```

По этим строкам видно, где оборвалась цепочка: нет `Loaded track` — узел не
скачал WAV; нет `PATCH` — релей не дошёл до воспроизведения. Детали запроса в
логе узла не видны: у `GET /v4/loadtracks` остаётся только путь без
`identifier`, а у `PATCH` — id сессии и гильдии без тела. Какой именно трек и
канал просили, видно в логе `discord`. Успешный `PATCH` клиент в свой лог не
пишет, в нём появляются только отказы
(`Lavalink: play для guild … вернул HTTP …`), поэтому «нет строки» в логе
`discord` само по себе ничего не доказывает — смотрите лог узла.

> **Не включайте `logging.request.include-payload`.** У Lavalink 4.2.2 фильтр
> запросов включён по умолчанию (класс `RequestLoggingConfig`,
> префикс `logging.request`) и печатает тело, а в теле `PATCH …/players/…`
> лежит `voiceUpdate` с голосовыми credentials Discord:
> `{"voice":{"token":…,"endpoint":…,"sessionId":…,"channelId":…}}`. С
> `include-payload: true` они уходят в `docker logs`, а оттуда в Loki через
> Alloy. Поэтому в `deploy/lavalink/application.yml` стоит
> `include-payload: false` и `include-query-string: false`; диагностика
> строится по строке запроса и по логам `discord`, а не по телам.

Типовые причины тишины:

| Что видно | Причина | Что делать |
|---|---|---|
| `Lavalink: соединение с узлом lavalink:2333 не установлено`, внутри — `response ended prematurely`; нет строки `узел готов` | Контейнер `discord` получил `HTTP_PROXY`/`HTTPS_PROXY`, а `lavalink` нет в `NO_PROXY`: и WebSocket, и REST уходят на egress-proxy | Добавить `lavalink` в `NO_PROXY` (сделано в `464916b6`) и перезапустить `discord` |
| `Lavalink: узел lavalink:2333 не прислал ready за 00:00:10`, `Узел Lavalink не готов принимать команды`; в логе узла `401`, healthcheck службы красный | `LAVALINK_PASSWORD` пуст или не совпадает с `Lavalink__Password` | Задать одно непустое значение в файле окружения; проверить `docker exec mars-prod-lavalink-1 printenv LAVALINK_PASSWORD` и `Lavalink__Password` у `discord` |
| `Lavalink: по запросу http://discord:8080/tts/audio/… нет одиночного трека` | Узел не смог скачать URL: другой адрес, сеть или `sources.http` выключен | Проверить доступность из контейнера узла (см. ниже) |
| `Lavalink не вернул трек для фразы TTS …: фраза пропущена` | `LoadTrackAsync` вернул `null` — следствие предыдущей строки | Разбирать ответ `loadtracks`, а не сам релей |
| `Lavalink: voice update для guild … без channelId; узел 4.2+ (DAVE) его отклонит` | Вызвана перегрузка `SendVoiceUpdateAsync` без канала | Использовать перегрузку с `channelId` (релей так и делает) |
| `Lavalink: play для guild … пропущен — узел не готов` | WebSocket-сессия узла потеряна (перезапуск, пароль, сеть) | Смотреть лог узла, дождаться реконнекта |
| `Lavalink: плеер гильдии … потерян после переподключения узла` | Узел переподключился и получил новый `sessionId`; ожидайте `голосовая сессия … восстановлена` | Если вместо этого `не удалось восстановить` — смотреть лог узла и вход в канал по gateway |
| Ошибок нет, но и звука нет | Релей не включён (целевой пользователь не в канале) или TTS не синтезировал (нет слушателей хаба) | Проверить `TtsRelayTargetUserId`/`TtsRelayTargetVoiceChannelId` и лог `tts` |

## Проверка вручную

Скрипта для публикации тестового сообщения в репозитории нет, поэтому событие
отправляется вручную. Сначала убедитесь, что бот уже в целевом канале и релей
включён: иначе TTS не увидит слушателя и отбросит сообщение через 5 секунд.

```bash
# Ответ узла: версия, плагины, источники. Без заголовка — 401.
docker exec mars-prod-lavalink-1 \
  curl -s -H "Authorization: <LAVALINK_PASSWORD>" http://127.0.0.1:2333/v4/info
```

```bash
# Узел видит эндпоинт сервиса: 404 — связь есть, файла просто нет (штатно).
docker exec mars-prod-lavalink-1 \
  curl -s -o /dev/null -w '%{http_code}\n' http://discord:8080/tts/audio/nonexistent
```

```bash
# Тестовое сообщение чата. Id должен быть уникальным: по нему TTS отсекает дубли.
docker exec mars-prod-rabbitmq-1 rabbitmqadmin publish \
  exchange=mars.chat-event-message \
  routing_key="" \
  payload='{"Id":"tts-check-1","UserId":"1","UserName":"tester","DisplayName":"tester","Message":"проверка релея","Timestamp":"2026-01-01T00:00:00","Channel":"test"}' \
  properties='{"type":"MARS.Shared.Contracts.Messaging.ChatEventMessageEvent","content_type":"application/json"}'
```

`routing_key` оставляйте пустым: маршрут задаёт binding очереди, а не ключ.
Самое хрупкое место здесь — кавычки: внешняя оболочка снимает один слой,
`rabbitmqadmin` получает второй. В PowerShell одинарные кавычки сохраняют JSON
как есть, но при передаче через `powershell -Command` и в `bash` правила разные.
Если `rabbitmqadmin` отвечает, что payload не JSON, запустите команду внутри
контейнера (`docker exec -it mars-prod-rabbitmq-1 sh`) или положите JSON в файл
и передайте его содержимое.

## Ограничения

- **Только прямой HTTP.** Включён один источник — `sources.http: true`;
  `youtube`, `soundcloud`, `local` и остальные выключены. Узел играет лишь
  прямые URL, доступные из его контейнера, — внутренние адреса compose и
  внешние прямые ссылки. Поиск и стриминговые платформы не поддерживаются.
- **Один плеер на гильдию.** Плеер адресуется парой `sessionId` узла +
  `guildId`, поэтому одновременная озвучка двух каналов одной гильдии требует
  второго плеера и отдельной маршрутизации. Релей обслуживает один целевой
  канал.
- **Короткая жизнь WAV.** `TtsAudioBuffer` хранит фразу 5 минут
  (`EntryLifetime`), не больше 64 записей и 128 МБ суммарно. Очередь
  воспроизведения ограничена 32 фразами — вдвое меньше лимита записей, поэтому
  по количеству фраза не вытесняется. Но глубокая очередь длинного аудио может
  простоять дольше TTL: тогда узел получит `404` на `/tts/audio/{id}`, фраза
  пропускается с предупреждением — это штатный ответ, а не ошибка. При
  переполнении очереди отбрасывается старейшая фраза с предупреждением.
  Повторный синтез дешевле хранения.
- **Нет состояния на диске.** Плееры и сессии живут в памяти узла. После
  перезапуска `lavalink` клиент получает новый `sessionId`, а релей сам
  пересоздаёт плеер и voice-сессию (см. «Как работает релей»): без этого
  `PlayAsync` создал бы плеер без voice-состояния и играл в тишину.

## Ресурсы

`_JAVA_OPTIONS: -Xmx384m -XX:+UseSerialGC` — узлу хватает 384 МБ кучи на голос
одного канала, SerialGC на таком объёме не тратит потоки на сборщик. Если
появятся параллельные плееры, первым делом поднимается `-Xmx`, а не число
воркеров.

## Откат

Узел не хранит состояния: тома у службы нет, конфиг читается с диска. Чтобы
вернуть прежнее поведение, достаточно убрать `lavalink` из `docker-compose.yml` и
переменные `Lavalink__*` у `discord`; данные и миграции не затрагиваются.
