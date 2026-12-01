# План: перенос TTS из `MARS_old/MARS.AudioController` в `src/MARS.TTS`

> Статус: согласовано с пользователем в Plan-режиме.
> В Build-режиме первым шагом этот файл переносится в репозиторий как
> `docs/plans/tts-migration.md` (после создания ветки `feat/tts-migration`).

## 1. Цель

Довести `src/MARS.TTS` до полноценного TTS-сервиса: приём сообщений чата, фильтрация,
выбор голоса, ONNX-синтез, хранение WAV в памяти и отдача на минимальную
Razor-страницу для OBS через SignalR-хаб (MessagePack).

Сейчас перенос фактически не выполнен:

| Часть | `MARS_old` | `src/MARS.TTS` сейчас |
|---|---|---|
| Вход из чата | `MARS.Server/Services/Twitch/Synthesizer/TtsHubBroadcaster` | нет |
| Очередь/голос | `MARS.AudioController/Services/TTS/SyntheziaQueueManager` | нет |
| ONNX-синтез | `MARS.AudioController/Services/TTS/Helper.cs` + `TtsPlaybackService` | нет |
| Воспроизведение | NAudio `WaveOut` (Windows) | нет |
| Веса/голоса | `MARS.AudioController/assets/{onnx,voice_styles}` | нет |
| Управление | SignalR-клиент к серверу | gRPC `TtsControlService` + `TtsNotifier` (без подписчиков) |
| Фильтр | сервер + `RootState.TtsFilterEnabled` | `TtsMessageFilterService` в памяти |

В новом репозитории `MARS.AudioController` содержит только микрофон/микшер (NAudio),
TTS там отсутствует полностью.

## 2. Целевая схема

```
MARS.Twitch
  TwitchMessagesPublisher
    └─ ChatEventMessageEvent (+ TwitchUser с AliasNickname)  ── RabbitMQ ──┐
    └─ ChatMessageDeletedEvent (+ Id)                        ── RabbitMQ ──┤
                                                                          ▼
MARS.TTS
  MarsEventListener<ChatEventMessageEvent>   (Wolverine)
    → TtsMessageFilterService (7TV strip, collapse, text dedupe 30s, messageId dedupe 10m)
    → VoiceAssignmentService (hash TwitchId → стиль)
    → TtsSpeechTextBuilder (приветствие, «{Имя} пишет:», URL→сайт)
    → TtsQueue (FIFO, текст без лимита)
        → TtsSynthesisWorker (пре-рендер, потолок 64 реплики / 256 МБ)
            → ITtsSynthesizer (MARS.TTS.Infrastructure.Onnx, CPU)
            → TtsAudioBufferStore (in-memory, TTL 10 мин)
            → TtsHub.Clients.All (MessagePack, byte[] WAV)
  MarsEventListener<ChatMessageDeletedEvent>
    → убрать из очереди (текущая реплика дослушивается)
  gRPC TtsControlService → TtsNotifier → EventBroadcaster<VoiceEvent> (как раньше)

MARS.TTS.Presentation.Player (RCL, Razor Page /player)
  signalr.min.js + signalr-protocol-msgpack.min.js + player.js
  → Web Audio GainNode, последовательное воспроизведение
  (страница открывается в OBS Browser Source через Gateway)
```

## 3. Принятые решения

| Тема | Решение |
|---|---|
| Рамка | Только TTS-конвейер. OBS-управление, WaifuChat, микрофон, STT, Discord-релей, MP3-плейлист, soundbar — вне рамок |
| Runtime | Linux-контейнер, ONNX CPU, без NAudio и System.Speech |
| Вход | Wolverine `ChatEventMessageEvent` из MARS.Twitch |
| Алиас | В `ChatEventMessageEvent` добавляется `TwitchUser?` (`MARS.Shared.Kernel`), заполняется в `TwitchMessagesPublisher` |
| Голос | Детерминированный хэш `TwitchId → 1 из 10` стилей; `!ttsvoice` — override в памяти |
| Фильтр | Паритет + дедуп по `message Id` (RabbitMQ at-least-once); флаг фильтра в памяти, сброс в `true` при рестарте |
| Очередь | FIFO, текст без лимита; пре-рендер всей очереди с потолком **64 реплики / 256 МБ**, новые ждут в текстовой очереди |
| Удаление сообщения | Убрать из очереди; если звучит — дослушать |
| Стоп/мьют | Очередь и клиент глушатся, буферы остаются до TTL |
| Аудио | WAV 44.1 кГц mono PCM16 (как `tts.json`) |
| Буферы | В памяти, TTL 10 мин |
| Транспорт | SignalR-хаб, MessagePack + `byte[]`, `Clients.All`, допущение «клиент один» |
| Реконнект | Только новые реплики |
| Страница | `MARS.TTS.Presentation.Player`, Razor Page, пустое полотно + вендоренные JS |
| MessagePack | Только для TTS через флаг `AddMarsSignalR(enableMessagePack: true)` |
| Файлы | MediaStorage в цепочке не участвует |
| Проекты | `Api.Rest` → `Api.Grpc`; новые `Api.Hub`, `Infrastructure.Onnx`, `Presentation.Player` |
| Веса | `*.onnx` в Git LFS; `voice_styles/*.json` обычным коммитом; CI `lfs: true`; `COPY assets/` в Dockerfile |
| Совместимость | `VoiceEvent`/`TtsNotifier` остаются вторым каналом |
| Команды | Вернуть Twitch в `!ttsstop` и `!ttsvolume` |

## 4. Работы по фазам

### Фаза 0. Ветка и документ
- Создать `feat/tts-migration`.
- Перенести этот план в `docs/plans/tts-migration.md`.

### Фаза 1. Контракты и вход
- `MARS.Shared.Contracts/Messaging/ChatEventMessageEvent.cs`: добавить `TwitchUser? User`.
- `MARS.Twitch.Infrastructure/Services/Rewards/TwitchMessagesPublisher.cs`: заполнять `User`
  из `TwitchUser` (включая `AliasNickname`). Учесть, что событие читают Alerts, WaifuGacha, Admin.
- `MARS.TTS`:
  - `AddMarsWolverine` + листенер `ChatEventMessageEvent`.
  - Листенер `ChatMessageDeletedEvent`.
  - Публикация события должна быть идемпотентной по `Id` (дедуп 10 мин).

### Фаза 2. Ассеты и сборка
- Скопировать из `D:\VS\MARS_old\MARS.Projects\MARS.AudioController\assets`:
  - `onnx/{duration_predictor,text_encoder,vector_estimator,vocoder}.onnx`, `tts.json`, `unicode_indexer.json`;
  - `voice_styles/{M1..M5,F1..F5}.json`.
- STT (`assets/stt`, 303 МБ) не копировать.
- `.gitattributes`: `*.onnx filter=lfs diff=lfs merge=lfs -text`.
- `.github/workflows/ci.yml` и `release-microservices.yml`: `actions/checkout` с `lfs: true`.
- `src/MARS.TTS/Dockerfile`: `COPY src/MARS.TTS/assets/` и новые проекты в build stage.
- `MARS.slnx`: новые проекты.
- `Directory.Packages.props`: `Microsoft.ML.OnnxRuntime`, `Microsoft.AspNetCore.SignalR.Protocols.MessagePack`.

### Фаза 3. `MARS.TTS.Infrastructure.Onnx`
- Перенос `Helper.cs`: `Config`, `UnicodeProcessor`, `Style`, 4 `InferenceSession`,
  denoise-loop, `ChunkText` (300/120), `NormalizeSpeechText`, `LengthToMask`, `GetLatentMask`.
- Выход — PCM16 WAV 44.1 кГц mono (без NAudio).
- `Lazy<TextToSpeech>` кэш по `onnxDir`, `Lazy<Style>` по пути стиля.
- CPU-only; `useGpu` не поддерживается.
- `InternalsVisibleTo("MARS.TTS.Tests")` для `BuildSpeechText`/`NormalizeSpeechText`.

### Фаза 4. Application
- `TtsMessageFilterService`: добавить дедуп по `message Id`, логику 7TV-стрипа вынести в вызывающий слой.
- `VoiceAssignmentService`: хэш `TwitchId` → индекс стиля; fallback `M1.json`; таблица имён; override.
- `TtsSpeechTextBuilder`: приветствие при первом голосе, префикс при смене говорящего,
  `AliasNickname` вместо `DisplayName`, URL→имя сайта.
- `TtsQueue`: FIFO, отмена по `messageId`, остановка/дренаж, потолки 64/256 МБ.
- `TtsSynthesisWorker` (`BackgroundService`): пре-рендер, готовые реплики → буфер + хаб.
- Порты: `ITtsSynthesizer`, `ITtsAudioBufferStore`, `IVoiceCatalog`.

### Фаза 5. API
- Переименовать `MARS.TTS.Api.Rest` → `MARS.TTS.Api.Grpc` (namespace, csproj, Dockerfile, slnx).
- Новый `MARS.TTS.Api.Hub`:
  - `TtsHub` с MessagePack; `Clients.All`;
  - события: `TtsAudioReady(id, messageId, wav, sampleRate, durationMs, user, text)`,
    `TtsStateChanged(isStopped, volume)`, `TtsStopped`;
  - хаб анонимный (как остальные хабы репозитория).
- `TtsControlGrpcService`: `SetMuteState` должен реально останавливать очередь и слать `TtsStopped`.
- `MARS.Platform.Infrastructure.Web.AspNetCore`:
  `AddMarsSignalR(bool enableMessagePack = false)` + `AddMessagePackProtocol()` при `true`.

### Фаза 6. Presentation
- Новый `MARS.TTS.Presentation.Player` (RCL):
  - `Pages/Player.cshtml` (+ `.cshtml.cs`) — пустое тёмное полотно;
  - `wwwroot/lib/signalr.min.js`, `wwwroot/lib/signalr-protocol-msgpack.min.js` (вендоринг);
  - `wwwroot/player.js`: подключение к `/hubs/tts` с MessagePack, очередная очередь проигрывания,
    `AudioContext` + `GainNode` (gain = clamp(volume,0,2)/2 × 4), обработка `TtsStopped`.
- `MARS.TTS.Host`: `AddRazorPages().AddApplicationPart(...)`, `MapRazorPages()`, `MapStaticAssets()`.

### Фаза 7. Инфраструктура
- Gateway `/hubs/tts/{**remainder}` → cluster `tts`.
- Gateway `/tts-player/{**remainder}` и `/_content/MARS.TTS.Presentation.Player/{**remainder}` → `tts`.
- compose не меняется (порты 8080/6008, без volume).
- `!ttsstop`, `!ttsvolume`: вернуть `AvailablePlatforms` с Twitch.

### Фаза 8. Тесты (`tests/MARS.TTS.Tests`)
- Фильтр: 7TV-стрип, схлопывание, текстовый дедуп, дедуп по `Id`, выключенный фильтр.
- Построитель речи: префикс/алиас/URL/пустой DisplayName.
- Голос: детерминированность, fallback, override, имена.
- Очередь: FIFO, удаление из очереди, дренаж по стопу, потолки 64/256 МБ.
- Буфер: TTL-вытеснение.
- Хаб: `TtsAudioReady`/`TtsStateChanged`/`TtsStopped`, `Clients.All`.
- Синтез: формат WAV/частота/непустой звук (медленный интеграционный тест, отдельная категория).

## 5. Чек-лист паритета бизнес-процессов

| Правило | Источник | В новом |
|---|---|---|
| Только основной канал, чёрный список | `MessageValidationBuilder` | уже в Twitch, до события |
| Вырезание 7TV-эмоутов по словам, пустое после — отбросить | `TtsHubBroadcaster.RemoveSevenTvEmotes` | TTS |
| Схлопывание 3+ одинаковых слов, повтор фразы | `TtsMessageFilterService` | TTS |
| Текстовый дедуп 30 с, глобальный | там же | TTS |
| Дедуп по `Id` 10 мин | новое | TTS |
| Голос случайный → теперь детерминированный | `SyntaxeQueueManager.ResolveOrAssignVoice` | TTS |
| Приветствие при первом голосе | `:145-151` | TTS |
| Префикс «Имя пишет:» при смене говорящего | `BuildSpeechText` | TTS |
| URL → имя сайта | `Helper.NormalizeSpeechText` | Onnx-проект |
| `na`, 8 шагов, speed 1.05, 0.3 с, 300 символов | `TtsPlaybackRequest`, `Call` | Onnx-проект |
| FIFO, один потребитель | `SyntheziaQueueManager` | TTS |
| Стоп: дренаж очереди, отказ новых | `ApplyStateAsync`/`EnqueueAsync` | TTS |
| Громкость 0..2, `!ttsvolume 0..200` | `TtsPlaybackStateService`, команда | TTS + клиент |
| `!ttsfilter` toggle | команда | TTS (в памяти) |
| `!ttsvoice` для любого зрителя | команда | TTS |

## 6. Критерии готовности

- `scripts/windows/verify.ps1` (или `scripts/unix/verify.sh`) зелёный.
- `dotnet test tests/MARS.TTS.Tests` зелёный.
- `docker compose -f docker-compose.yml build tts` проходит с весами из LFS.
- Ручной сценарий: сообщение в чате → речь в OBS-странице через Gateway; `!ttsstop`,
  `!ttsvolume`, `!ttsvoice`, удаление сообщения ведут себя как описано.
- Перезапуск TTS не ломает страницу (переподключение, только новые реплики).
- PR в `main` с разделами Что/Зачем/Как/Проверка/Миграция и откат/Сквозные правки.

## 7. Риски и ограничения

- Хаб анонимный, как и остальные хабы: OBS открывает без токена.
- `Clients.All` + два открытых источника = двойной звук (осознанно).
- Пре-рендер всей очереди на CPU: при спаме/рейде очередь растёт; потолок защищает только память.
- `VoiceEvent` остаётся без потребителей, кроме будущих gRPC-подписчиков — это не ошибка, но исключать его нельзя без отдельного решения.
- Git LFS обязателен для сборки; без `git lfs` образ соберётся без весов и синтез упадёт на старте
  (нужна явная проверка наличия `assets/onnx/tts.json` при запуске с понятной ошибкой).
- `!ttsstop` больше не очищает буферы: после снятия мьюта старые реплики могут прозвучать до TTL.

## 8. Вне рамок

OBS-управление (`ConnectObs`, сцены, скриншоты), WaifuChat, мониторинг микрофона,
STT/wav2vec2, Discord-релей (`RelayToDiscord`), MP3-очередь `AudioPlaybackController`,
soundbar-мьют процессов, админ-UI статусов TTS.
