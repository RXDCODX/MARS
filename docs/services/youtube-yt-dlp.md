# YouTube: yt-dlp, JS-рантайм и cookies

Как `MARS.YouTube` скачивает медиа с YouTube в Docker Compose: источник истины — `docker-compose.yml`, `src/MARS.YouTube/Dockerfile`, `src/MARS.YouTube` и `.env.*.example`.

## JS-рантайм (Deno) и EJS

С cookies YouTube требует решить JS-челленджи через встроенный в yt-dlp `yt_dlp_ejs`: официальный PyInstaller-бинарь yt-dlp 2026.12.12 несёт `yt_dlp_ejs` 0.9.0. Без JS-рантайма в контейнере yt-dlp пишет `JS runtimes: none`, получает только `images` (`Signature solving failed`, `n challenge solving failed`, `Requested format is not available`), и проверка cookies падает.

Образ `MARS.YouTube` ставит Deno 2.9.10 в `/usr/local/bin/deno`: отдельная стадия `denoland/deno:bin-2.9.10 AS deno` и `COPY --from=deno /deno /usr/local/bin/deno` в стадии `base`. yt-dlp находит рантайм в `PATH` (`JS runtimes: deno-2.9.10`) и решает челленджи как с managed cookies, так и анонимно.

## Плагины yt-dlp

При старте `MARS.YouTube` в томе `youtube_tool` устанавливается только плагин `yt-dlp-yandex-music` (см. раздел «Яндекс.Музыка по ссылкам»): wheel скачивается в `/app/yt-dlp/yt-dlp-plugins`, повторная установка не перекачивает существующий файл, а ошибка скачивания логируется без остановки сервиса. Все вызовы `yt-dlp` получают `--plugin-dirs /app/yt-dlp/yt-dlp-plugins`, поэтому плагин находится независимо от расположения символической ссылки `current`.

## SoundCloud по ссылкам

Тот же контейнер `MARS.YouTube` обслуживает URL-эндпоинты `api/YouTube/media`, `api/YouTube/media/playlist` и `api/YouTube/media/file` (белый список хостов YouTube и SoundCloud: `soundcloud.com`, поддомены, `snd.sc`; для Яндекс.Музыки — см. следующий раздел). `MARS.SoundRequest` кеширует через них `m4a`-аудио и обложку SoundCloud, а `MARS.MediaStorage` использует их для download job с перекодированием в `mp3`. Потоки с `preview` в идентификаторе формата и DRM-защищённые треки считаются недоступными.

## Яндекс.Музыка по ссылкам

Те же эндпоинты `api/YouTube/media`, `api/YouTube/media/playlist` и `api/YouTube/media/file` работают с Яндекс.Музыкой. Белый список хостов: `music.yandex.ru`, `music.yandex.com`, `music.yandex.kz`, `music.yandex.by`, `music.yandex.ua`.

Встроенный экстрактор yt-dlp для Яндекс.Музыки не используется: при старте в `/app/yt-dlp/yt-dlp-plugins` устанавливается плагин `yt-dlp-yandex-music` (wheel `yt_dlp_yandex_music-2026.9.24-py3-none-any.whl`) из `YouTube__YandexMusicPluginUrl`. Пустое значение отключает установку; ошибка скачивания логируется, сервис продолжает работать без плагина.

Нужна авторизованная сессия Яндекс.Музыки: Netscape-файл cookies с `Session_id` для `.yandex.ru`, подключённый как `YouTube:CookiesFile` (`YTDLP_COOKIES_FILE`). Без валидной сессии плагин отдаёт `smart_preview` (13–30 с) и пишет предупреждение в stderr; скачивание такого потока отклоняется как недоступное (`404`).

Поддерживаются отдельные треки (`/album/<id>/track/<id>`) и общие плейлисты (`/playlists/<uuid>`, `/users/<login>/playlists/<id>`). Плейлист извлекается не в flat-режиме с `--playlist-end`, не более 25 треков за запрос. Альбомы (`/album/<id>`) не гарантируются: экстрактор может отвечать `album <id> not found in page`.

## Cookies

Управляемые cookies можно загружать через Control Room и `API /api/YouTube/cookies`: они проверяются живым yt-dlp, шифруются Data Protection и хранятся в БД `mars_youtube`; расшифрованный общий Netscape-файл живёт только в tmpfs `/run/cookies`. Подробности, контракт API и ограничения — в [youtube-cookies-management.md](youtube-cookies-management.md).

Ручной fallback сохранён: если managed-cookies нет, можно смонтировать Netscape-файл в контейнер только на чтение и указать `YouTube__CookiesFile` (`YTDLP_COOKIES_FILE`):

```yaml
volumes:
  - ./youtube-cookies.txt:/run/secrets/youtube-cookies.txt:ro
```

Пустое значение отключает аргумент `--cookies`. Managed-cookies всегда приоритетнее env-файла и не смешиваются с ним. Без валидной сессии Яндекс.Музыки плагин отдаёт `smart_preview`, и такие cookies отклоняются живой проверкой.

## Поиск, метаданные и параллелизм

`YouTubeService.SearchAsync` (`GET /api/YouTube/search`) кэширует успешные результаты в `YouTubeSearchCache` (`src/MARS.YouTube/MARS.YouTube.Application/Services/YouTubeSearchCache.cs`): ключ — нормализованный запрос (trim, схлопнутые внутренние пробелы, нижний регистр) и `limit`, TTL 5 минут, не больше 256 записей с вытеснением истёкших и самых старых. Исключения и неуспешные ответы не кэшируются.

В `YtDlpRunner` два независимых семафора: метаданные, поиск и плейлисты (`--dump-single-json`) ограничены `YouTube:MetadataMaxConcurrency` (по умолчанию 2), скачивания — `YouTube:MaxConcurrentDownloads` (по умолчанию 2). Долгие загрузки видео в кэш не блокируют поиск и метаданные.

Скачивание по `GET /api/YouTube/videos/{videoId}/file` (кэш `MARS.SoundRequest` и YouTube-скачивания `MARS.MediaStorage`) запускает yt-dlp с `--socket-timeout 15 --retries 1`: при недоступном формате ошибка возвращается быстро, чтобы вызывающая сторона переключилась на следующий формат или аудио. `GET /api/YouTube/media/file` (ручные и `MARS.MediaStorage` скачивания по URL) остаётся с настройками повторов yt-dlp по умолчанию.

## Сеть и egress-маршрут

`MARS.YouTube` ходит через `egress-proxy` (`docker-compose.yml`, `configs.egress_proxy_config`): `youtube.com`, `youtu.be` и `googlevideo.com` направлены в `EGRESS` (UPSTREAM mihomo с fallback на `DIRECT` при недоступности `UPSTREAM`). Прямой маршрут к `www.youtube.com` на текущей сети упирается в таймаут, а через внешний узел YouTube отвечает; он же скачивает медиа-CDN, которое напрямую обрывает крупные ролики по таймауту. `ytimg.com`, `ggpht.com`, `googleapis.com`, `gstatic.com` и `google.com` идут `DIRECT`.

## Диагностика

`GET /api/YouTube/status` (через Gateway — `/api/YouTube/status`) возвращает кроме версии и канала обновления:

- `proxyConfigured` — задан ли прокси;
- `cookiesConfigured` — задан ли файл cookies.

Если скачивание завершилось ошибкой 403, `YtDlpRunner` один раз повторяет попытку с новой экстракцией после удаления временного каталога. Повторный 403 возвращается клиенту как ошибка процесса; проверьте статус выше, наличие JS-рантайма Deno в образе и актуальность cookies.
