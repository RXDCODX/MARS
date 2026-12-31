# MARS.AudioController: управление звуком на Windows-хосте

Сервис управления громкостью микрофона и микшером приложений Windows. Работает только на Windows через Core Audio API (NAudio), запускается вручную на хосте и в `docker-compose.yml` не входит. Источник истины: `src/MARS.AudioController`, `docker-compose.yml`, `.env.development.example`, `.env.production.example`, `src/MARS.Alerts/MARS.Alerts.Infrastructure/Audio/SoundMuteCoordinator.cs`, `src/MARS.Alerts/MARS.Alerts.Presentation.Overlay/Hubs/AlertsHub.cs`, `src/MARS.Commands/MARS.Commands.Application/Services/Entitys/Commands/mutesound_command.cs`, `unmutesound_command.cs` и тесты `tests/MARS.AudioController.Integration.Tests`, `tests/MARS.Alerts.Tests/Services/SoundMuteCoordinatorTests.cs`.

## Запуск и адрес

Сервис слушает REST на `http://localhost:30695` на хосте; контейнеры обращаются к нему по `http://host.docker.internal:30695` (в compose у клиентов настроен `extra_hosts` и `AudioController__BaseUrl` из `AUDIO_CONTROLLER_URL`).

```bash
cd src/MARS.AudioController
dotnet run --project MARS.AudioController.Host
```

Настройки лежат в `src/MARS.AudioController/MARS.AudioController.Host/appsettings.json`:

| Ключ | Назначение |
|---|---|
| `Urls` | Адреса, которые слушает Kestrel; по умолчанию `http://0.0.0.0:30695` |
| `AudioController:BaseUrl` | Базовый адрес сервиса для клиентов; по умолчанию `http://localhost:30695` |
| `AudioController:DefaultExcludedProcessNames` | Процессы, которые по умолчанию не глушатся: `obs64`, `obs32`, `obs-browser-page`, чтобы OBS и его browser source остались слышимыми |

Кроме корня `/` и health-проверок, маршруты закрыты политикой `ServiceApiKey`: клиент передаёт общий ключ в заголовке `X-Api-Key` (тот же `SERVICE_API_KEY`, что и у остальных сервисов). Без ключа или с неверным ключом возвращается `401`.

## REST API

| Метод | Маршрут | Описание |
|---|---|---|
| GET | `/api/microphone/volume` | Текущая громкость микрофона, устройство и признак mute |
| POST | `/api/microphone/volume/{volume}` | Установить громкость (0.0–1.0) |
| POST | `/api/microphone/volume/max` | Установить максимальную громкость |
| POST | `/api/mixer/mute` | Заглушить аудиосессии приложений; можно передать `excludedProcessNames` |
| POST | `/api/mixer/unmute` | Снять mute |
| GET | `/api/mixer/muted` | Список заглушенных сессий |

Ответы приходят в обёртке `OperationResult<T>`; клиент `IAudioControllerClient` считает ошибкой транспортную ошибку, неуспешный статус или `success: false` в ответе.

## Координация mute

При mute одновременно глушатся три части:

1. **Микшер приложений** через `IAudioControllerClient.MuteAsync`.
2. **TTS** через `IMarsGrpcClient.Tts.SetMuteStateAsync`.
3. **Плеер SoundRequest** через `IMarsGrpcClient.SoundRequest.MuteAllAsync`.

Точка входа в `MARS.Alerts`: хаб `AlertsHub` (маршрут `/hubs/overlay`), его методы `MuteAll` и `UnmuteSessions` вызывают `SoundMuteCoordinator`, который оркестрирует все три части. Каждая часть выполняется в своём `try`, поэтому ошибка одной не отменяет остальные; ошибка `AudioController` запоминается и пробрасывается после попытки остальных частей. Если при mute исключения приложений не переданы, используется список по умолчанию из `AudioController:DefaultExcludedProcessNames`.

Команды `!mutesound` и `!unmutesound` в `MARS.Commands` используют тот же REST-клиент `IAudioControllerClient`.

## Переменные окружения и конфигурация

| Ключ | Назначение |
|---|---|
| `AUDIO_CONTROLLER_URL` | Базовый адрес REST `MARS.AudioController` для контейнеров; compose передаёт его в `AudioController__BaseUrl` |
| `SERVICE_API_KEY` | Общий ключ межсервисного доступа; передаётся в заголовке `X-Api-Key` |

## Откат

Остановите процесс `MARS.AudioController` на хосте. Если менялись переменные окружения или конфигурация стенда, пересоздайте стенд:

```bash
docker compose --env-file .env.production -f docker-compose.yml up -d --build
```

Сервис не входит в compose, поэтому его остановка не затрагивает контейнеры остальных сервисов.
