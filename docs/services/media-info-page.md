# Страница медиа-алертов /media-info

Страницы списка и редактирования медиа-алертов `/media-info` и `/media-info/edit/:id`, включая превью в таблице, ручной запуск алерта в оверлей `/pyroalerts` и backend-эндпоинт `POST /api/Alerts/media-alerts`. Источник истины — `src/MARS.ClientUi/src/pages/MediaInfoPage/MediaInfoListPage.tsx`, `src/MARS.ClientUi/src/pages/MediaInfoPage/MediaInfoEditPage.tsx`, `src/MARS.ClientUi/src/pages/MediaInfoPage/components/MediaInfoThumbnail.tsx`, `src/MARS.ClientUi/src/pages/MediaInfoPage/mediaInfoPageHelpers.ts`, `src/MARS.ClientUi/src/shared/api/http-clients/MediaAlerts.ts`, `src/MARS.Alerts/MARS.Alerts.Api/Controllers/MediaAlertsController.cs`, `src/MARS.Gateway/appsettings.json`, `src/MARS.ClientUi/api/swagger_api.json`, `src/MARS.ClientUi/api/swagger_alerts_v1.json` и тесты из раздела [Исходники и тесты](#исходники-и-тесты). Голосовая активация медиа-алертов (пауза, настройки и флаг записи) описана отдельно в [Голосовая активация медиа-алертов](media-voice-activation.md).

## Страница `/media-info`

Маршрут объявлен в `mainSiteRoutes` (`src/MARS.ClientUi/src/routes/config/mainSiteRoutes.tsx`), страница — `MediaInfoListPage`.

### Фильтры

Таблица фильтруется локально по `MediaInfoFilters`: поиск (`metaInfo.displayName`, `fileInfo.fileName`, `fileInfo.filePath`, `textInfo.triggerWord`, `metaInfo.twitchGuid`), тип, приоритет, локальный файл, состояние награды и наличие ключевых слов. Селект «Ключевые слова» (`data-testid="select-keywords-filter"`, значения `present` / `absent`) считает ключевым словом непустой после `trim()` `textInfo.triggerWord`: «Есть» оставляет записи с ключевым словом, «Нет» — с пустым или пробельным. «Сбросить фильтры» возвращает все значения к `defaultFilters`.

### Колонка «Превью»

Первая колонка таблицы — «Превью» (`key: "thumbnail"`, ширина `118`), без сортировки: в отличие от остальных колонок, её заголовок не является кнопкой `sort-button`. Ячейка содержит `MediaInfoThumbnail` (`components/MediaInfoThumbnail.tsx`) — блок `.media-thumbnail` размером `96×54` (16:9), который обрезает содержимое по границам.

| Тип `fileInfo.type` | Что рендерит `MediaInfoThumbnail` |
|---|---|
| `Image`, `Gif` | `<img loading="lazy">` с URL из `getThumbnailUrl`; при ошибке загрузки — иконка `FileImageOutlined` |
| `Video` | `<video muted playsInline preload="metadata">` с URL и фрагментом `#t=0.1`; до попадания строки в зону видимости ничего не рендерит; при ошибке — иконка `VideoCameraOutlined` |
| `Audio`, `Voice` | Иконка `SoundOutlined` без загрузки файла |
| Остальные/неизвестные | Иконка `FileOutlined` |

URL миниатюры: если `fileInfo.isLocalFile === false` и `filePath` после `trim()` начинается с `http://` или `https://` (без учёта регистра), используется сам `filePath`; иначе — `/api/MediaInfoApi/{id}/file`. Для видео `IntersectionObserver` наблюдает за контейнером с `rootMargin: "180px"` и после первого пересечения отписывается; если `IntersectionObserver` недоступен, видео монтируется сразу. `alt` изображения — результат `resolveMediaDisplayName`.

### Запуск алерта из строки

Кнопка «Запустить» в колонке действий (`data-testid="button-launch-{id}"`) вызывает `new MediaAlerts().alertsMediaAlertsCreate(record)` и отправляет `POST /api/Alerts/media-alerts` с полным `ApiMediaInfo` строки в JSON-теле. `MediaAlerts` — сгенерированный клиент `src/MARS.ClientUi/src/shared/api/http-clients/MediaAlerts.ts`, экспортируемый из `@/shared/api`; маршрут есть в OpenAPI-снимках `src/MARS.ClientUi/api/swagger_api.json` и `src/MARS.ClientUi/api/swagger_alerts_v1.json`, генерация — `scripts/windows/generate-contracts.ps1` (подробнее — [Дрейф OpenAPI-контрактов и API MARS.ClientUi](../development/contracts-drift.md)). Транспорт `HttpClient` разворачивает конверт `OperationResult` и превращает `success: false` в исключение с текстом сервера.

- Пустой или состоящий из пробелов `fileInfo.filePath` блокирует отправку: запрос не уходит, показывается inline `Alert` с ошибкой «У медиа не указан путь к файлу» (`data-testid="error-alert"`).
- Пока запрос выполняется, кнопка этой строки находится в состоянии `loading` и `disabled`; параллельное повторное нажатие для той же строки игнорируется.
- Успех показывает inline `Alert` «Алерт отправлен в /pyroalerts» (`data-testid="success-alert"`).
- Ошибка клиента или сервера показывает inline `Alert` с сообщением сервера (`messageOf`, запасной текст «Не удалось отправить алерт»).

### Переход по двойному клику

Двойной клик по неинтерактивной части строки таблицы переходит на `/media-info/edit/:id`. Двойной клик по интерактивным элементам не запускает переход: селектор `interactiveRowTargetSelector` в `MediaInfoListPage.tsx` исключает `a`, `button`, `input`, `select`, `textarea`, `label`, `option`, `[role='button']`, `[role='link']`, `[role='checkbox']`, `[role='combobox']`, `[role='switch']`, `[contenteditable='true']`, `.ant-switch` и `.ant-select` (проверка идёт через `target.closest(...)`).

### Отображаемое имя и вторая строка

`resolveMediaDisplayName` и `getMediaFileBaseName` из `mediaInfoPageHelpers.ts` задают единое отображаемое имя:

1. `metaInfo.displayName` после `trim()`, если строка непустая.
2. Иначе — последний сегмент пути из `fileInfo.fileName`, а при пустом или пробельном `fileName` — из `fileInfo.filePath` (после `trim()`, разбиение по `/` и `\`, расширение сохраняется). Например, `Alerts\dante\данте_ого.webm` даёт `данте_ого.webm`.
3. Если нет ни имени, ни пути — «Без названия».

Этот же helper используется в заголовках `MediaInfoPreviewCard` и `MediaInfoCreatePage` (а также в `alt` миниатюры, `aria-label` переключателя голосовой активации и тексте подтверждения удаления).

Вторая строка под названием в списке:

- при непустом `metaInfo.displayName` показывается `getMediaFileBaseName`, а при его отсутствии — «Без файла»;
- если имя было построено из имени файла или пути, вторая строка скрывается (дубля нет), а непустой `filePath` всё равно отображается в отдельной колонке «Путь»;
- если нет ни имени, ни файла, показывается «Без названия» и вторая строка «Без файла».

### Прокрутка таблицы

Вокруг таблицы нет внутреннего контейнера прокрутки: элемент `.table-scroll` удалён, а `.media-info-table-shell` в `MediaInfoPage.scss` задаёт только `overflow: hidden` для скругления углов карточки. Поэтому колесо мыши над таблицей прокручивает страницу целиком; пагинации у таблицы нет (`pagination={false}`).

## Страница `/media-info/edit/:id`

Страница `MediaInfoEditPage` (`MediaInfoEditPage.tsx`) — одностраничный скролл по шести секциям `MediaInfoFormSections` с якорным оглавлением (`mediaInfoSections.ts`), липким превью слева (`MediaInfoPreviewCard` без мета-чипов) и липкой нижней панелью действий: «К списку», «Удалить», «Запустить алерт», «Сохранить» (`data-testid="button-back"`, `button-delete`, `button-launch-alert`, `button-save`). Отдельных кнопок сохранения/возврата в шапке и форме нет; предпросмотр файла внутри секции «Файл» и поле «Формат preview» удалены.

- Форма отслеживает несохранённые изменения относительно загруженной или сохранённой записи (`dirty`). Пока они есть, в шапке показан индикатор «Есть несохранённые изменения» (`role="status"`), уход по «К списку» открывает модалку с выбором «Остаться» / «Выйти без сохранения», а закрытие или перезагрузка вкладки перехватываются через `beforeunload`.
- «Удалить» открывает модалку подтверждения (вместо `window.confirm`); удаление выполняется только после нажатия «Удалить» в модалке.
- Перед сохранением проверяются обязательные поля: `metaInfo.displayName`, `fileInfo.fileName`, `fileInfo.extension`, `fileInfo.filePath` (`validateMediaInfo`). Ошибки показываются inline у полей с `aria-invalid`/`aria-describedby`, фокус переводится на первое невалидное поле. Форматы цветов и UUID не проверяются.
- «Запустить алерт» без правок сразу отправляет через сгенерированный `MediaAlerts` (`new MediaAlerts().alertsMediaAlertsCreate(alert)`) текущее состояние формы. Если есть несохранённые правки или выбран новый файл, открывается модалка «Есть несохранённые изменения» с действиями «Отмена» и «Сохранить и запустить»: сначала вызывается `mediaInfoApiUpdate`, и только при успешном сохранении отправляется сохранённая запись; ошибка сохранения запуск отменяет. При невалидных полях модалка закрывается, показываются inline-ошибки и фокус возвращается на первое невалидное поле после закрытия.
- Если `fileInfo.filePath` пустой или пробельный, запуск блокируется inline-ошибкой «Укажи путь к файлу, чтобы запустить алерт» с фокусом на поле; запрос не отправляется.
- Успех показывается через Ant Design `message.success` (внутри `role="status"`), ошибки — через `notification.error` с `duration: 0` (`role="alert"`, закрывается вручную). Тексты: «Изменения сохранены», «Алерт отправлен в /pyroalerts», ошибки — сообщение сервера или «Не удалось сохранить изменения» / «Не удалось отправить алерт» / «Не удалось удалить медиа».
- Для запроса используется отдельное состояние `launchingAlert`, не связанное с `saving`: на время отправки кнопка «Запустить алерт» показывает загрузку и заблокирована.

## Backend: `POST /api/Alerts/media-alerts`

Контроллер — `MediaAlertsController` (`src/MARS.Alerts/MARS.Alerts.Api/Controllers/MediaAlertsController.cs`), маршрут `api/Alerts/media-alerts`, метод `Post([FromBody] MediaInfo? media, CancellationToken cancellationToken)`.

1. Если тело `null` — возвращается `Ok(OperationResult.Fail("Медиа не передано"))`.
2. Если `media.FileInfo` равен `null` или `media.FileInfo.FilePath` пустой/пробельный — `Ok(OperationResult.Fail("У медиа не указан путь к файлу"))`.
3. Иначе контроллер отправляет `AlertEvent { Media = new MediaDto(media) }` всем клиентам через `IHubContext<AlertsHub, IAlertsHub>.Clients.All.Alert(...)` и возвращает `Ok(OperationResult.Ok())`.
4. `OperationCanceledException` при отменённом `cancellationToken` пробрасывается; остальные исключения логируются сообщением `Failed to send media alert to overlay` и возвращают `Ok(OperationResult.Fail("Не удалось отправить алерт в оверлей"))`.

Конверт `OperationResult` возвращается с HTTP `200` и для успеха, и для бизнес-отказа. Хаб `AlertsHub` смонтирован по маршруту `/hubs/overlay` (`src/MARS.Alerts/MARS.Alerts.Api/Program.cs`) — это тот же SignalR-хаб, к которому подключается оверлей `/pyroalerts`. В отличие от dev-эндпоинта `POST /api/overlay-test/event` (`OverlayTestEventController`), запуск медиа-алерта не зависит от `OverlayDevTools:Enabled`.

Gateway уже проксирует `/api/Alerts/{**remainder}` на кластер `alerts` маршрутом `alerts-api` (`src/MARS.Gateway/appsettings.json`), поэтому отдельное правило YARP не требуется.

## Исходники и тесты

| Область | Код | Тесты |
|---|---|---|
| Alerts: запуск медиа-алерта | `src/MARS.Alerts/MARS.Alerts.Api/Controllers/MediaAlertsController.cs` | `tests/MARS.Alerts.Tests/Controllers/MediaAlertsControllerTests.cs` |
| ClientUi: список и миниатюры | `src/MARS.ClientUi/src/pages/MediaInfoPage/MediaInfoListPage.tsx`, `components/MediaInfoThumbnail.tsx`, `mediaInfoPageHelpers.ts`, `MediaInfoPage.scss` | `src/MARS.ClientUi/src/pages/MediaInfoPage/MediaInfoListPage.test.tsx`, `components/MediaInfoThumbnail.test.tsx`, `mediaInfoPageHelpers.test.ts` |
| ClientUi: редактирование и запуск из формы | `src/MARS.ClientUi/src/pages/MediaInfoPage/MediaInfoEditPage.tsx`, `MediaInfoFormSections.tsx`, `mediaInfoSections.ts`, `components/MediaInfoPreviewCard.tsx` | `src/MARS.ClientUi/src/pages/MediaInfoPage/MediaInfoEditPage.test.tsx`, `MediaInfoFormSections.test.tsx`, `mediaInfoPageHelpers.test.ts` |
| ClientUi: клиент запуска | `src/MARS.ClientUi/src/shared/api/http-clients/MediaAlerts.ts` | `src/MARS.ClientUi/src/pages/MediaInfoPage/MediaInfoListPage.test.tsx`, `MediaInfoEditPage.test.tsx`, `src/MARS.ClientUi/src/shared/api/http-clients/httpClients.test.ts` |
| OpenAPI-контракты | `src/MARS.ClientUi/api/swagger_api.json`, `src/MARS.ClientUi/api/swagger_alerts_v1.json`, `scripts/windows/generate-contracts.ps1` | `node scripts/contracts.js check` |

## Проверка

Backend (фильтры Microsoft.Testing.Platform передаются после `--`, из корня репозитория):

```powershell
dotnet test tests/MARS.Alerts.Tests/MARS.Alerts.Tests.csproj -c Release -- --filter-class "*MediaAlertsControllerTests*"
```

Frontend (из `src/MARS.ClientUi`):

```bash
cd src/MARS.ClientUi
npx tsc -b --noEmit
corepack yarn vitest run src/pages/MediaInfoPage src/shared/api/http-clients/httpClients.test.ts
node scripts/contracts.js check
yarn build
```

Полная проверка репозитория по правилам `AGENTS.md`:

```powershell
.\scripts\windows\verify.ps1
```

```bash
./scripts/unix/verify.sh
```

Тесты `MediaAlertsControllerTests` проверяют отправку `AlertEvent` с переданным медиа, отказ при `null`-теле и отказ при пустом или пробельном `filePath` без отправки события. Тесты `MediaInfoListPage.test.tsx` покрывают колонку «Превью» по типам, запуск строки (успех, пустой путь, ошибка, блокировка кнопки), переход по двойному клику и игнорирование кликов по интерактивным элементам, fallback отображаемого имени, а также фильтры-select, включая «Ключевые слова» (есть / нет с учётом пробельного триггера); `MediaInfoThumbnail.test.tsx` — внешний URL, ленивое монтирование видео через `IntersectionObserver`, отсутствие `IntersectionObserver`, иконки и fallback при ошибке; `MediaInfoEditPage.test.tsx` — загрузку карточки, сохранение и ошибки через тосты, dirty-индикатор, `beforeunload`, подтверждение ухода и удаления в модалках, запуск без правок и через «Сохранить и запустить» (включая ошибку сохранения, новый файл и невалидное поле), inline-валидацию, оглавление и skip-link, состав липкой панели; `MediaInfoFormSections.test.tsx` — якоря секций, связь подписей с полями, `aria-required`/`aria-invalid`/`aria-describedby` и отсутствие дублей предпросмотра; `httpClients.test.ts` — что сгенерированный `MediaAlerts` делегирует вызов `request` с маршрутом `POST /api/Alerts/media-alerts`. Сквозной показ алерта требует запущенного `MARS.Alerts`, Gateway и подключённого к `/hubs/overlay` оверлея `/pyroalerts`.

## Ограничения

- Прямой запуск без несохранённых правок не сохраняет запись; при правках запуск идёт только через «Сохранить и запустить». Запуск не проверяет существование файла на диске или доступность URL: контроллер проверяет только непустой `fileInfo.filePath`, а показ зависит от подключённого к `/hubs/overlay` оверлея `/pyroalerts`.
