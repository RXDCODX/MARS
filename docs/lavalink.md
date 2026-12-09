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
Поэтому у службы в compose стоит дефолт `${LAVALINK_PASSWORD:-mars}`, а боевой
шаблон `.env.production.example` требует заполнить ключ на стенде.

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

## Ресурсы

`_JAVA_OPTIONS: -Xmx384m -XX:+UseSerialGC` — узлу хватает 384 МБ кучи на голос
одного канала, SerialGC на таком объёме не тратит потоки на сборщик. Если
появятся параллельные плееры, первым делом поднимается `-Xmx`, а не число
воркеров.

## Откат

Узел не хранит состояния: тома у службы нет, конфиг читается с диска. Чтобы
вернуть прежнее поведение, достаточно убрать `lavalink` из `docker-compose.yml` и
переменные `Lavalink__*` у `discord`; данные и миграции не затрагиваются.
