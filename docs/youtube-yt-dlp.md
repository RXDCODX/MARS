# YouTube: yt-dlp, PO token и cookies

Как `MARS.YouTube` скачивает медиа с YouTube в Docker Compose: источник истины — `docker-compose.yml`, `src/MARS.YouTube` и `.env.*.example`.

## PO token provider

В `docker-compose.yml` рядом с сервисом `youtube` поднят `bgutil-provider` (`brainicism/bgutil-ytdlp-pot-provider`). Сервис `youtube` по умолчанию получает `YouTube__PoTokenProviderUrl=http://bgutil-provider:4416`; переопределить адрес можно переменной `YTDLP_PO_TOKEN_PROVIDER`. Прокси для провайдера задаётся через `HTTP_PROXY`/`HTTPS_PROXY` на сервисе.

Плагин `bgutil-ytdlp-pot-provider` устанавливается автоматически при старте `MARS.YouTube` в том `youtube_tool`:

- архив скачивается из `YouTube__PoTokenPluginUrl` (по умолчанию релиз `2.0.2`, совпадающий с образом провайдера) в `/app/yt-dlp/yt-dlp-plugins`;
- все вызовы `yt-dlp` получают `--plugin-dirs /app/yt-dlp/yt-dlp-plugins`, поэтому плагин находится независимо от расположения символической ссылки `current`;
- повторная установка не перекачивает уже существующий архив; ошибка установки пишется в лог, сервис продолжает работать без плагина.

Тем же установщиком ставится плагин `yt-dlp-yandex-music` для Яндекс.Музыки (см. ниже).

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

## Диагностика

`GET /api/YouTube/status` (через Gateway — `/api/YouTube/status`) возвращает кроме версии и канала обновления:

- `proxyConfigured` — задан ли прокси;
- `poTokenProviderConfigured` — задан ли адрес провайдера PO token;
- `poTokenPluginPresent` — найден ли установленный плагин в `yt-dlp-plugins`;
- `cookiesConfigured` — задан ли файл cookies.

Если скачивание завершилось ошибкой 403, `YtDlpRunner` один раз повторяет попытку с новой экстракцией после удаления временного каталога. Повторный 403 возвращается клиенту как ошибка процесса; проверьте статус выше, доступность `bgutil-provider` и актуальность cookies.
