# YouTube: yt-dlp, PO token и cookies

Как `MARS.YouTube` скачивает медиа с YouTube в Docker Compose: источник истины — `docker-compose.yml`, `src/MARS.YouTube` и `.env.*.example`.

## PO token provider

В `docker-compose.yml` рядом с сервисом `youtube` поднят `bgutil-provider` (`brainicism/bgutil-ytdlp-pot-provider`). Сервис `youtube` по умолчанию получает `YouTube__PoTokenProviderUrl=http://bgutil-provider:4416`; переопределить адрес можно переменной `YTDLP_PO_TOKEN_PROVIDER`. Прокси для провайдера задаётся через `HTTP_PROXY`/`HTTPS_PROXY` на сервисе.

Плагин `bgutil-ytdlp-pot-provider` устанавливается автоматически при старте `MARS.YouTube` в том `youtube_tool`:

- архив скачивается из `YouTube__PoTokenPluginUrl` (по умолчанию релиз `2.0.2`, совпадающий с образом провайдера) в `/app/yt-dlp/yt-dlp-plugins`;
- все вызовы `yt-dlp` получают `--plugin-dirs /app/yt-dlp/yt-dlp-plugins`, поэтому плагин находится независимо от расположения символической ссылки `current`;
- повторная установка не перекачивает уже существующий архив; ошибка установки пишется в лог, сервис продолжает работать без плагина.

## SoundCloud по ссылкам

Тот же контейнер `MARS.YouTube` обслуживает URL-эндпоинты `api/YouTube/media`, `api/YouTube/media/playlist` и `api/YouTube/media/file` (белый список хостов YouTube и SoundCloud: `soundcloud.com`, поддомены, `snd.sc`). `MARS.SoundRequest` кеширует через них `m4a`-аудио и обложку SoundCloud, а `MARS.MediaStorage` использует их для download job с перекодированием в `mp3`. Потоки с `preview` в идентификаторе формата и DRM-защищённые треки считаются недоступными.

## Cookies

Если YouTube отвечает 403 даже с PO token, можно добавить cookies в формате Netscape. Файл не коммитится, монтируется в контейнер только на чтение:

```yaml
volumes:
  - ./youtube-cookies.txt:/run/secrets/youtube-cookies.txt:ro
```

После монтирования задайте `YTDLP_COOKIES_FILE=/run/secrets/youtube-cookies.txt` в `.env` (переменная пробрасывается в `YouTube__CookiesFile`). Пустое значение отключает аргумент `--cookies`.

## Диагностика

`GET /api/YouTube/status` (через Gateway — `/api/YouTube/status`) возвращает кроме версии и канала обновления:

- `proxyConfigured` — задан ли прокси;
- `poTokenProviderConfigured` — задан ли адрес провайдера PO token;
- `poTokenPluginPresent` — найден ли установленный плагин в `yt-dlp-plugins`;
- `cookiesConfigured` — задан ли файл cookies.

Если скачивание завершилось ошибкой 403, `YtDlpRunner` один раз повторяет попытку с новой экстракцией после удаления временного каталога. Повторный 403 возвращается клиенту как ошибка процесса; проверьте статус выше, доступность `bgutil-provider` и актуальность cookies.
