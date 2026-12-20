# Интеграционные тесты сервисов

Матрица охвата интеграционных тестов host-сервисов MARS: какие зависимости поднимаются через Testcontainers, нужен ли `.env` и где лежит тест или причина блокера. Источник истины — `tests/MARS.<Service>.Integration.Tests`, `MARS.TestKit` и мета-тест в `MARS.Gateway.Tests`.

## Правила

Интеграционный тест запускает настоящий `Program.Main` отдельным процессом на loopback-порту, ходит по реальному HTTP/gRPC и поднимает PostgreSQL и RabbitMQ в Testcontainers. Конфигурация передаётся явными аргументами: строка подключения, адрес брокера, тестовый `ServiceAuth:ApiKey`, временные каталоги. `.env` тест не читает.

Заглушка на границе допустима только там, где продолжение требует реального секрета из `.env`, входа пользователя или физического устройства. Живой внешний сервис (например, YouTube) проверяется в обычном прогоне, если ему не нужны `.env` и действие пользователя; `Assert.Skip` допустим только при недоступности сети, внешнего сервиса или бинарника с конкретной причиной.

Каждый host-сервис имеет либо `tests/MARS.<Service>.Integration.Tests`, либо явную запись о блокере в таблице ниже. Мета-тест `IntegrationCoverageTests` проверяет это соответствие.

## Матрица

| Сервис | Контейнеры и тестовая конфигурация | `.env` / действие пользователя | Где тест или блокер |
|---|---|---|---|
| `MARS.Admin` | PostgreSQL `AdminDb`, RabbitMQ, явный `ServiceAuth:ApiKey` | внешние Shikimori/Telegram требуют ключей и доступов | `tests/MARS.Admin.Integration.Tests` — запуск, health, миграции |
| `MARS.Alerts` | PostgreSQL `AlertsDb`, RabbitMQ | живые Twitch-события требуют OAuth и действия пользователя | `tests/MARS.Alerts.Integration.Tests` — запуск и сценарий `SoundMuteCoordinator` с реальным AudioController |
| `MARS.AudioController` | без БД и брокера; аудио-порты заменены фейками | реальный NAudio и звуковое устройство требуют Windows-железа | `tests/MARS.AudioController.Integration.Tests` — контракт `IAudioControllerClient`, auth, health, ошибки |
| `MARS.Commands` | PostgreSQL `CommandsDb`, RabbitMQ | живые Telegram/Discord/Twitch требуют токенов и действия пользователя; живой SoundCloud требует сети, `yt-dlp`/`ffmpeg`, при недоступности — `Skip`; живой трек Яндекс.Музыки дополнительно требует cookies (`MARS_LIVE_YTDLP_COOKIES_FILE`, вход пользователя), без них — `Skip` | `tests/MARS.Commands.Integration.Tests` — запуск, `mutesound`/`unmutesound` с реальным AudioController и `download_command` с реальными MediaStorage + MARS.YouTube (SoundCloud и Яндекс.Музыка) |
| `MARS.Discord` | RabbitMQ | токен бота, голосовой канал и Lavalink требуют `.env` и действия пользователя | `tests/MARS.Discord.Integration.Tests` — запуск, health, топология RabbitMQ |
| `MARS.Gateway` | без БД; RabbitMQ отключён пустым хостом | маршруты к живым соседним сервисам требуют запущенного стенда | `tests/MARS.Gateway.Integration.Tests` — запуск и health |
| `MARS.MediaStorage` | PostgreSQL `MediaStorageDb`, RabbitMQ, временный `webroot` с локальным bare git-репозиторием, `MediaGit:Enabled=false`; для SoundCloud — реальный MARS.YouTube с `yt-dlp` | внешний git-репозиторий и Telegram требуют токенов и действия пользователя; живой SoundCloud требует сети и `ffmpeg`/`ffprobe`, при недоступности — `Skip`; живой трек Яндекс.Музыки требует реального MARS.YouTube с `yt-dlp`, плагином и cookies (`MARS_LIVE_YTDLP_COOKIES_FILE`, вход пользователя), без cookies — `Skip` с причиной | `tests/MARS.MediaStorage.Integration.Tests` — запуск, health, локальный git-автокоммит и реальная загрузка SoundCloud и Яндекс.Музыки в mp3 (плейлист Яндекса отклоняется `InvalidArgument`) |
| `MARS.OBS` | без БД; RabbitMQ отключён | OBS WebSocket требует запущенного OBS и действия пользователя | `tests/MARS.OBS.Integration.Tests` — запуск и health |
| `MARS.Scoreboard` | PostgreSQL `ScoreboardDb` | нет | `tests/MARS.Scoreboard.Integration.Tests` — запуск, health, миграции |
| `MARS.Settings` | PostgreSQL `SettingsDb` | нет | `tests/MARS.Settings.Integration.Tests` — запуск, health, миграции и seed правил |
| `MARS.Shikimori` | PostgreSQL `ShikimoriDb` | Shikimori API требует клиентских ключей из `.env` | `tests/MARS.Shikimori.Integration.Tests` — запуск, health, миграции |
| `MARS.SoundRequest` | PostgreSQL `MediaDb`, RabbitMQ; для SoundCloud и Яндекс.Музыки — реальный MARS.YouTube с `yt-dlp` | живой SoundCloud требует сети; живой трек Яндекс.Музыки требует сети, `yt-dlp` и cookies (`MARS_LIVE_YTDLP_COOKIES_FILE`, вход пользователя), плейлисты Яндекс.Музыки покрыты юнит-тестами; при недоступности сети/сервиса/`yt-dlp`/cookies — `Skip` с причиной | `tests/MARS.SoundRequest.Integration.Tests` — запуск, health, реальный кеш аудио/обложки SoundCloud и живого трека Яндекс.Музыки |
| `MARS.Steam` | PostgreSQL `SteamDb` | вход в Steam требует QR/учётных данных пользователя | `tests/MARS.Steam.Integration.Tests` — реальный `Program.Main` и миграции |
| `MARS.Tekken` | PostgreSQL `TekkenDb` | Cosmos/Steam требуют Steam-тикет и действия пользователя | `tests/MARS.Tekken.Integration.Tests` — запуск, health, миграции |
| `MARS.Telegram` | PostgreSQL `ChatDb`, RabbitMQ | MTProto/Bot API требуют `TELEGRAM_API_ID`/`TELEGRAM_API_HASH` и входа пользователя | `tests/MARS.Telegram.Integration.Tests` — запуск, health, RabbitMQ |
| `MARS.TTS` | RabbitMQ, временные фиктивные TTS-ассеты для валидатора путей | реальные ONNX-модели и синтез требуют LFS-ассетов | `tests/MARS.TTS.Integration.Tests` — запуск, health, RabbitMQ |
| `MARS.Twitch` | PostgreSQL `TwitchDb`, RabbitMQ; Redis-кэш каталога эмодзи проверяется в `MARS.Twitch.Tests` через Testcontainers, внешние API 7TV/BTTV/FFZ — через моки HTTP | Twitch OAuth, чат и EventSub требуют `.env` и действия пользователя; живой 7TV недоступен без прокси/сети | `tests/MARS.Twitch.Integration.Tests` — запуск, health, health-статистика AudioController |
| `MARS.Videos365` | PostgreSQL `Videos365Db`; воркер выключен пустой конфигурацией | сайт-источник и Telegram требуют учётных данных из `.env` | `tests/MARS.Videos365.Integration.Tests` — запуск, health, миграции |
| `MARS.WaifuGacha` | PostgreSQL `WaifuDb`, RabbitMQ | Redis-кэш, Shikimori и Twitch требуют внешних сервисов и токенов | `tests/MARS.WaifuGacha.Integration.Tests` — запуск, health, RabbitMQ |
| `MARS.YouTube` | PostgreSQL `YouTubeCookiesDb` (опциональна для старта: при недоступности БД работает env-fallback и переподключается), брокера и `.env` нет; детерминированные тесты cookies — реальный ASP.NET host и PostgreSQL с подменённым процессом `yt-dlp`; живые тесты — реальный `yt-dlp` в общем временном кэше | живой YouTube/SoundCloud, Яндекс.Музыка и GitHub требуют сети; Яндекс.Музыка также требует cookies (`MARS_LIVE_YTDLP_COOKIES_FILE`, вход пользователя) и плагин `yt-dlp-yandex-music`; YouTube может вернуть bot-check на общий IP раннера; при недоступности — `Skip` с причиной | `tests/MARS.YouTube.Integration.Tests` — реальный поиск, видео и аудиоформаты, разрешение и скачивание SoundCloud и Яндекс.Музыки; управление cookies — `ManagedCookiesIntegrationTests` (auth, upload/reject, verify, delete/fallback, БД и tmpfs) |
