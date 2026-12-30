# MARS.OBS: OBS WebSocket v5, пауза и восстановление browser sources

`MARS.OBS` управляет OBS Studio напрямую через OBS WebSocket v5 и восстанавливает зависшие browser sources через Chrome DevTools Protocol (CDP). HTTP-мост OBS больше не используется. Источник истины — `src/MARS.OBS`, `src/MARS.Shared/MARS.Shared.Constants/OBS/ObsConfigurationConstants.cs`, `docker-compose.yml`, `.env.development.example`, `.env.production.example` и тесты `tests/MARS.OBS.Tests`.

## Устройство сервиса

`MARS.OBS` подключается к OBS WebSocket v5 по `ws://{Obs:Host}:{Obs:Port}` (по умолчанию `localhost:4455`). `ObsWebSocketClient` выполняет handshake, при получении challenge/salt считает аутентификацию по паролю `Obs:Password` и коррелирует запросы и ответы по `requestId`. Если OBS запущен без аутентификации (`auth_required=false`), пароль можно оставить пустым.

Сервис не подключается к OBS на старте: соединение устанавливается лениво первой командой или фоновым воркером, а `GET /api/Obs/status` показывает текущее состояние.

Фоновая служба `ObsBrowserRecoveryWorker` запускается вместе с хостом и работает даже при недоступном OBS: она восстанавливает зависшие страницы через CDP там, где не удаётся сопоставить их с browser source.

## API `/api/Obs/*`

Контроллер `ObsController` доступен через YARP по маршруту `/api/Obs/**`.

| Метод и путь | Поведение |
|---|---|
| `GET /api/Obs/status` | Возвращает `{ "isConnected": bool, "isPaused": bool }` без обращения к OBS |
| `POST /api/Obs/connect` | Устанавливает соединение с OBS; при ошибке возвращает ошибку |
| `POST /api/Obs/disconnect` | Закрывает соединение, сбрасывает состояние паузы; ошибки отключения логируются и не пробрасываются |
| `POST /api/Obs/screenshot?sourceName=...` | Сохраняет PNG через `SaveSourceScreenshot` в `PauseImageHostDirectory` и возвращает `{ "screenshotPath": "..." }`. Без `sourceName` снимает текущую программу (`GetCurrentProgramScene`) |
| `POST /api/Obs/freeze` | Снимает PNG текущей программы, переводит программу на сцену паузы `Obs:PauseSceneName` (по умолчанию `Pause`) и возвращает `ObsPauseResult` |
| `POST /api/Obs/unfreeze` | Возвращает сохранённую сцену программы, если программа всё ещё на сцене паузы, и сбрасывает состояние паузы; возвращает `ObsPauseResult` |
| `POST /api/Obs/pause-scene` | Показывает сцену паузы без скриншота, запоминая текущую сцену |
| `POST /api/Obs/unpause-scene` | То же действие, что `unfreeze` (возврат на сохранённую сцену) |
| `POST /api/Obs/toggle?mode=...` | Переключает паузу (`mode` — `FreezeFrame` или `PauseScene`, по умолчанию `FreezeFrame`): если пауза активна — снимает её, иначе запускает `freeze` или `pause-scene` |

Команды паузы возвращают `{ "success": bool, "isPaused": bool, "error": string?, "screenshotPath": string? }` со статусом 200 при успехе и 400 при `success=false`. Если пауза уже активна, повторный `freeze` не делает новый скриншот и возвращает прежний путь. Если пользователь вручную переключил программу с `Pause` на другую сцену, `unfreeze` не трогает текущую сцену, а только сбрасывает состояние паузы.

### Сцена и источник паузы

`freeze` автоматически создаёт недостающее:

- сцену `Obs:PauseSceneName` (по умолчанию `Pause`) через `CreateScene`;
- источник `Obs:PauseImageSourceName` (по умолчанию `__pause_image__`, тип `image_source`) через `CreateInput` и добавляет его в сцену `Pause`, если элемента ещё нет (`CreateSceneItem`), либо включает скрытый элемент (`SetSceneItemEnabled`);
- обновляет `file` источника (`SetInputSettings`) на только что сохранённый PNG.

Имена сцены и источника можно изменить ключами `Obs:PauseSceneName` и `Obs:PauseImageSourceName`. `pause-scene` создаёт только сцену `Pause`, не добавляя источник изображения.

### Путь скриншотов

Скриншоты пишутся в `Obs:PauseImageHostDirectory` (имя файла `screenshot-<guid>.png` или `pause-<guid>.png`, формат PNG, качество `Obs:ScreenshotQuality`, по умолчанию `80`). Если значение пустое, используется `<temp>/MARS.OBS/.obs` внутри процесса `MARS.OBS`, поэтому для OBS, запущенного на хосте, каталог нужно задать явно.

В compose `Obs__PauseImageHostDirectory` вычисляется в `${MEDIA_STORAGE_HOST_PATH}\.obs` (в YAML обратный слеш экранирован как `\\.`): например, при пути `D:\random-memes` получается `D:\random-memes\.obs`. Каталог одновременно смонтирован в контейнер как `/app/wwwroot` и создаётся при старте `Program.cs` как `/app/wwwroot/.obs`. Это тот же каталог, что видит OBS на Windows. `MediaStorage` игнорирует dot-сегменты (`.obs`), поэтому файлы паузы не индексируются, не раздаются и не коммитятся в Git.

В `.env.development.example` путь `MEDIA_STORAGE_HOST_PATH` относительный (`./data/local-wwwroot`): для сохранения скриншотов через OBS на хосте укажите в `.env.development` абсолютный Windows-путь. В `.env.production.example` путь абсолютный.

## Восстановление зависших browser sources

`ObsBrowserRecoveryWorker` раз в `Obs:ReloadIntervalSeconds` (по умолчанию `15` с, минимум `1`) читает список целей CDP из `{Obs:CdpBaseUrl}/json/list` (таймаут 5 с). Если CDP недоступен, цикл пишет предупреждение и пропускается.

Кандидатом считается цель со следующими признаками:

- `type == "page"`;
- пустой или пробельный `title`;
- абсолютный `http://` или `https://` URL;
- есть пригодный `webSocketDebuggerUrl`.

Для каждого кандидата воркер подключается к CDP по WebSocket (хост и порт берутся из `Obs:CdpBaseUrl`, поэтому адрес из `webSocketDebuggerUrl` вида `localhost` не ломает доступ из контейнера) и выполняет `Runtime.evaluate` для `document.location.href`. Цель считается зависшей, если адрес пустой или начинается с `about:blank`. Внешние страницы и iframe с непустым `title` или не-HTTP URL не затрагиваются.

Повторные попытки по одному URL ограничены `Obs:RetryCooldownSeconds` (по умолчанию `60` с). Запись cooldown снимается, если при следующей проверке страница уже не пустая или URL исчез из списка кандидатов.

Порядок восстановления:

1. Через OBS WebSocket v5 читаются входы (`GetInputList`) и их настройки (`GetInputSettings`). Для каждого входа, у которого `inputKind` содержит `browser` (без учёта регистра), берётся `url`.
2. Если `url` входа совпадает с URL зависшей цели, для каждого такого browser source вызывается `PressInputPropertiesButton` с `propertyName = "refreshnocache"`.
3. Если совпадений нет или ни один вызов OBS не удался (например, OBS недоступен), воркер подключается к CDP-цели и выполняет `Page.navigate` на её `url`.

Таким образом, воркер затрагивает **все** пустые page-таргеты, видимые в CDP OBS, включая внешние браузерные источники и страницы, не принадлежащие оверлеям MARS: совпадение ищется только по точному URL, а при отсутствии пары делается навигация через CDP.

## Настройка OBS на Windows

1. В OBS включите встроенный OBS WebSocket v5: **Сервис → WebSocket Server Settings** (в разных версиях — «Сервер WebSocket»), порт `4455`, сервер включён. Для локальной схемы MARS допускается выключенная аутентификация (`auth_required=false`); если она включена, задайте пароль в `OBS_WEBSOCKET_PASSWORD` в `.env.production` или `.env.development`.
2. Для восстановления browser sources запускайте OBS с включённым CDP на порту `9222`, доступным с других интерфейсов:

```powershell
& "C:\Program Files\obs-studio\bin\64bit\obs64.exe" --remote-debugging-port=9222 --remote-debugging-address=0.0.0.0
```

Без `--remote-debugging-address=0.0.0.0` CDP слушает только loopback Windows-хоста, и контейнер `MARS.OBS` не сможет получить `/json/list` через `host.docker.internal:9222`. Проверить доступность можно на хосте:

```powershell
Invoke-RestMethod http://localhost:9222/json/list
Test-NetConnection localhost -Port 4455
```

Флаг `--remote-debugging-address=0.0.0.0` открывает CDP всем сетевым интерфейсам. Порт `9222` не имеет аутентификации и даёт полный доступ к браузерным вкладкам OBS (выполнение JavaScript, навигация, чтение страниц, cookies и хранилищ browser sources). Ограничьте входящие подключения правилом Windows Firewall: разрешайте TCP `9222` только с Docker/WSL-интерфейса (или loopback) и блокируйте с остальных сетей. Аналогично, при выключенной аутентификации OBS WebSocket `4455` доступен с сети — ограничьте порт правилом firewall или включите аутентификацию и задайте `OBS_WEBSOCKET_PASSWORD`.

### Конфигурация и compose

Ключи секции `Obs` читаются из переменных окружения `Obs__*`:

| Ключ | По умолчанию | Назначение |
|---|---|---|
| `Obs:Host` | `localhost` | Хост OBS WebSocket |
| `Obs:Port` | `4455` | Порт OBS WebSocket v5 |
| `Obs:Password` | пусто | Пароль OBS WebSocket, если включена аутентификация |
| `Obs:PauseSceneName` | `Pause` | Имя сцены паузы |
| `Obs:PauseImageSourceName` | `__pause_image__` | Имя `image_source` со скриншотом паузы |
| `Obs:ScreenshotQuality` | `80` | Качество PNG-скриншота |
| `Obs:CdpBaseUrl` | `http://localhost:9222` | Базовый URL CDP OBS |
| `Obs:PauseImageHostDirectory` | пусто (`<temp>/MARS.OBS/.obs`) | Каталог скриншотов на хосте; должен быть виден OBS |
| `Obs:ReloadIntervalSeconds` | `15` | Интервал цикла восстановления |
| `Obs:RetryCooldownSeconds` | `60` | Cooldown повторных попыток по URL |

В `docker-compose.yml` сервис `obs` получает `extra_hosts: host.docker.internal:host-gateway`, `Obs__Host=host.docker.internal`, `Obs__Port=4455`, `Obs__CdpBaseUrl=http://host.docker.internal:9222`, `Obs__PauseImageHostDirectory=${MEDIA_STORAGE_HOST_PATH}\.obs` и `Obs__Password=${OBS_WEBSOCKET_PASSWORD:-}`. `host.docker.internal` уже входит в общий `NO_PROXY`, поэтому WebSocket OBS и HTTP CDP не уходят через `egress-proxy`. Dev- и release-конфигурации наследуют эти значения из базового compose; в dev-примере путь `MEDIA_STORAGE_HOST_PATH` относительный, поэтому для скриншотов нужен абсолютный путь.

При локальном запуске `MARS.OBS` на хосте (профиль `MARS.Local`) значения по умолчанию указывают на `localhost` (`Obs:Host=localhost`, `Obs:CdpBaseUrl=http://localhost:9222`), а `PauseImageHostDirectory` можно переопределить переменной `Obs__PauseImageHostDirectory`.

## Проверка

```powershell
dotnet test tests/MARS.OBS.Tests/MARS.OBS.Tests.csproj -c Release
dotnet test tests/MARS.Gateway.Tests/MARS.Gateway.Tests.csproj -c Release -- --filter-class "*EnvironmentFilesTests*" --filter-class "*ComposeDependencyTests*" --filter-class "*DevComposeTests*"
docker compose --env-file .env.production.example -f docker-compose.yml config --quiet
docker compose --env-file .env.development.example -f docker-compose.dev.yml config --quiet
```

Живая проверка без OBS: `GET /api/Obs/status` возвращает `isConnected=false`, `POST /api/Obs/freeze` — `success=false` с текстом ошибки подключения; в логах `ObsBrowserRecoveryWorker` предупреждение `Failed to read OBS CDP target list`. С запущенным OBS и браузерным источником: `freeze` создаёт сцену `Pause` и `__pause_image__`, переключает программу, второй `freeze` возвращает тот же `screenshotPath`, `unfreeze` возвращает прежнюю сцену. Для проверки восстановления откройте в browser source страницу и эмулируйте пустой тайтл/`about:blank`: воркер раз в 15 с либо нажимает `refreshnocache` у совпавшего browser source, либо делает `Page.navigate` через CDP; повтор по тому же URL не раньше чем через 60 с.
