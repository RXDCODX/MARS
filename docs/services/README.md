# Сервисы и интеграции

Руководства по конкретным сервисам MARS и внешним интеграциям: устройство, настройка, эксплуатация и диагностика. Источник истины — код соответствующего сервиса, `docker-compose*.yml`, `.env.*.example` и тесты.

| Документ | Назначение |
|---|---|
| [Discord Gateway: переподключение и диагностика](discord-gateway.md) | Супервизор подключения бота к Discord, watchdog, переподключение, статус в API и панели |
| [MARS.AudioController: управление звуком на Windows-хосте](audio-controller.md) | Запуск, REST API, координация mute, настройки и откат сервиса вне Docker |
| [Lavalink — аудио-узел Discord](lavalink.md) | Релей TTS от хаба до канала, зачем нужен, порт, пароль, диагностика и проверка |
| [MARS.OBS: OBS WebSocket v5, пауза и восстановление browser sources](obs.md) | Прямое управление OBS WebSocket v5, сцена и источник паузы, скриншоты и восстановление зависших browser sources через CDP |
| [Slash-команды Discord и ответы в interaction](discord-commands.md) | Публикация меню по гильдиям, вызов команд, корреляция и доставка ответа в interaction с fallback в канал |
| [Как получить токен для синхронизации хранилища](media-storage-git-token.md) | Git-токен для `MARS.MediaStorage`, права, проверка и отзыв |
| [Локальный каталог MediaStorage: путь, URL и Git](media-storage-local-path.md) | Настройка локального расположения файлов, проверка при старте и Git-синхронизация |
| [UI хранилища Media Storage](media-storage-ui.md) | Razor-страница хранилища: хостинг, взаимодействие, безопасность, контейнеры и API |
| [Подключение бота к Telegram](telegram-bot-connection.md) | Цикл входа и проб живости, таймауты, повтор отправки, метрика `mars_telegram_bot_connected`, алерт и диагностика инцидентов |
| [Правила логов и алерты в Telegram](telegram-log-alerts.md) | Настройка правил Grafana Alerting по логам Loki: чёрный/белый списки, встроенные правила, Alertmanager, проверка и ограничения |
| [Twitch Chat: живость подключения и диагностика](twitch-chat-reliability.md) | PING-watchdog, активная проверка, принудительное восстановление, каналы, диагностика в API и на WelcomePage |
| [Оверлей предсказаний Twitch](twitch-predictions-overlay.md) | Оверлей предсказаний Channel Points для OBS: поток EventSub → Alerts → хаб, снимок, состояния, звуки и проверка |
| [Голосовые клипы Twitch](voice-clips.md) | Локальное распознавание речи и фразы, API настроек/кулдауна/истории, создание нативного клипа Twitch и ассеты tinyasr |
| [Голосовая активация медиа-алертов](media-voice-activation.md) | Распознанная речь из OBS-оверлея через RabbitMQ, показ медиа-алертов по триггерным словам, окно слов, кулдауны, пауза, настройки и подстановки стримера |
| [Страница медиа-алертов /media-info](media-info-page.md) | Список и редактирование медиа-алертов: превью в таблице, запуск алерта в `/pyroalerts`, `POST /api/Alerts/media-alerts` и проверка |
| [Управляемые cookies YouTube и Яндекс.Музыки](youtube-cookies-management.md) | API загрузки/удаления/проверки cookies, шифрование, tmpfs, live-проверка, fallback и userscript |
| [YouTube: yt-dlp, JS-рантайм и cookies](youtube-yt-dlp.md) | JS-рантайм Deno и EJS, плагин Яндекс.Музыки, cookies, SoundCloud и Яндекс.Музыка по URL, диагностика статуса и повтор при 403 |
