# Test Plan

## Surface area

### State primitives (`src/MARS.ClientUi/src/components/ui/StateBlock`, `DataTable`)

- Type: reusable UI components (no route).
- StateBlock: compound component `StateBlock.Loading/Empty/Error` with ARIA roles/live regions.
- DataTable: generic wrapper around antd Table with loading/empty handling.
- No UI flow change; consumed by pages in later waves.
- Covered by: `src/MARS.ClientUi/src/components/ui/StateBlock/StateBlock.test.tsx` and `src/MARS.ClientUi/src/components/ui/DataTable/DataTable.test.tsx` (Vitest unit, jsdom, Testing Library).
- Scenarios: StateBlock renders a polite `status` region for loading and empty states, an assertive `alert` region for errors, and forwards wrapper children/class; DataTable renders headers and row cells, explicit and default empty text, and a loading spinner.
- No network access; components are rendered directly.

### Code splitting / lazy routes (`src/MARS.ClientUi/src/routes/config/*`)

- Type: routing (no path changes).
- Converted `TelegramClipboardCopyPage` and `ScoreboardAdminPanel` to React.lazy with Suspense.
- Added missing prefetch loaders; LazyLoader fallback now uses Spinner.
- No new routes; existing paths/guards preserved.

### `useAsyncResource` hook (`src/MARS.ClientUi/src/shared/hooks/useAsyncResource.ts`)

- Type: reusable React hook (not a route, no UI flow).
- Covered by: `src/MARS.ClientUi/src/shared/hooks/useAsyncResource.test.ts` (Vitest unit, jsdom).
- Scenarios: initial loading state, successful data resolution, rejection/error normalization, retry re-execution, abort on unmount, dependency change re-run, manual abort, race-condition handling.
- No network access; fetcher is mocked in tests.

### Pages group G4 (`src/MARS.ClientUi/src/pages/TwitchUsersPage`, `TwitchRewardsPage`, `WaifuRollPage`)

- Type: admin/main pages (routes preserved).
- TwitchUsersPage: list refactored to DataTable with CRUD actions (edit/delete), StateBlock for error, useAsyncResource for initial fetch; store fetch patterns retained.
- TwitchRewardsPage: reward cards composed into memoized `RewardCard`; StateBlock loading/empty/error; useAsyncResource for initial fetch; drafts/effective logic preserved.
- WaifuRollPage: page initial loads via useAsyncResource; WaifuList/HusbandList use StateBlock loading/empty; memoized list components.
- Covered by: `src/MARS.ClientUi/src/pages/WaifuRollPage/WaifuRollPage.test.tsx` (Vitest unit, jsdom, store mocked) and `src/MARS.ClientUi/src/pages/TwitchRewardsPage/rewardsResponse.test.ts`.
- Scenarios: page title/testids present, default waifu list empty state, no audio manager on page, rewards response parsing levels (Helix wrapper, bare list, empty list, `data` fallback, service `message` fallback).
- TwitchUsersPage smoke coverage: `src/MARS.ClientUi/src/pages/TwitchUsersPage/TwitchUsersPage.test.tsx` (Vitest unit, jsdom, Testing Library, store mocked). Scenarios: heading/toolbar render, user row with role tag and edit action, empty-table text, error state with retry.
- No network access; store/API mocked in tests.

### Main page, ActivityPage and EnvironmentVariablesPage (`src/MARS.ClientUi/src/pages/WelcomePage`, `ActivityPage`, `EnvironmentVariablesPage`)

- Type: admin/main pages (routes preserved).
- Главная: KPI по контейнерам из `/api/Dashboard/overview`, флаги подключений из `/api/ServerStats`, карточки WaifuAlerts/SoundRequest/RandomMem, мини-лента активностей и ссылки на Grafana. Кеш последнего снимка — `useCachedResource` (localStorage + stale-while-revalidate).
- ActivityPage: полный журнал из `/api/Dashboard/activities` с фильтрами периода/сервиса/категории/исхода/поиска; сырой лог скрыт за спойлером.
- EnvironmentVariablesPage: page shell composed of header/toolbar/error alert/table/form/delete modal; zustand store owns loading, search/sort, form and mutation state.
- Covered by: `WelcomePage.test.tsx`, `ActivityPage.test.tsx`, `useCachedResource.test.ts`, `grafanaLinks.test.ts` и `EnvironmentVariablesPage.test.tsx` (Vitest unit, jsdom, Testing Library, API/store mocked).
- Scenarios: агрегат метрик, модалка по сервисам, реальные состояния подключений и причина релея, ссылки Grafana, переход в `/activity`, кеш переживает ошибку сети; EnvironmentVariablesPage page shell and empty state, loaded variable row/count, store error alert.
- No network access; API modules and the zustand store are mocked with `vi.mock`.

### Pages group G8 (`src/MARS.ClientUi/src/pages/ContactsPage`, `DocsPage`, `AboutPage`, `ServerViewer`, `OverlayTestPanel`)

- Type: public site pages + service manager drawer pages (routes preserved: `/contacts`, `/docs`, `/about`, `/services|/admin|/activity|/main`, overlay test route).
- ContactsPage: SCSS module replaced with Tailwind utility classes; contact channels and FAQ hoisted to module constants and rendered by memoized `ContactCard`/`FaqItem`; form keeps simulated submit, timers are cleared on unmount, status shown via antd `Alert` inside an `aria-live="polite"` region; inputs have explicit labels and autocomplete.
- DocsPage: Tailwind layout with sticky sidebar; accessibility `tablist`/`tab`/`tabpanel` wiring with roving `tabIndex` and Arrow/Home/End keyboard navigation; OBS/admin cards extracted as memoized components; tab data hoisted to module scope.
- AboutPage: Tailwind layout; team/stats/timeline data hoisted and rendered by memoized `TeamCard`/`TimelineItem`; timeline is a semantic `<ol>`, stats use `<dl>`.
- ServerViewer: `DataTable` for the service list (built-in loading/empty) with memoized columns and memoized `StatusBadge`; `StateBlock.Error` with retry for load failures; `useAsyncResource` drives the initial fetch while store auto-refresh (5s) is preserved; filter buttons expose `aria-pressed`; drawer content unchanged.
- LogViewer: memoized `LogRow`, `role="log"`/`aria-live` container, `StateBlock.Loading`/`StateBlock.Empty` for loading and empty states, retained auto-scroll/search/level filters.
- ServiceDetails: commands+configuration loaded via `useAsyncResource` (retry supported), `StateBlock.Loading/Error/Empty` for the page states, `DataTable` for config/commands with memoized columns, memoized `ServiceHeader`/`LogLine`, memoized log filtering; `ErrorAlert` retained for log-load errors.
- OverlayTestPanel: memoized `TemplateCard`/`CoverageTag`, payload generated once per card (registration), `aria-label`s on payload textarea and send button; all overlay templates and payload logic unchanged.
- Covered by: `src/MARS.ClientUi/src/pages/OverlayTestPanel/templates.test.ts` (unchanged; verifies template/event coverage and payload serializability), plus new render smoke tests `src/MARS.ClientUi/src/pages/DocsPage/DocsPage.test.tsx` and `src/MARS.ClientUi/src/pages/ContactsPage/ContactsPage.test.tsx` (Vitest unit, jsdom/SSR markup).
- Scenarios: template event set matches overlay hub manifest, unique event names, payload JSON round-trip, parameterless events return null payload; DocsPage renders four accessible tabs with the first panel active; ContactsPage renders labelled form controls, a polite live region, all contact channels and four FAQ entries.
- No network access in unit tests; API/store calls are not exercised by the existing template test. Manual verification: `yarn type-check` passes; eslint on changed files reports only pre-existing legacy unicorn rules (directory kebab-case, `no-null`, `name-replacements`).

### Pages group G7 (`src/MARS.ClientUi/src/pages/TelegramDiscordBridgePage`, `AutoMessageBillboardPage`, `WTelegramPage`)

- Type: admin/main and demo pages (routes preserved: `/telegram-discord-bridge`, `/wtelegram`; `AutoMessageBillboardPage` is a demo page exported from `src/pages/index.ts`, not a routed entry).
- TelegramDiscordBridgePage: initial bindings/states and channel options loaded through `useAsyncResource` with the `AbortSignal` passed into the generated HTTP client; tables use `DataTable` + `StateBlock` loading/empty/error; mutation errors surface in a closable `Alert`; success feedback stays on `showToast(OperationResult)`. Pickers and create form extracted into memoized `ChannelPickerModal` / `BindingFormModal`; picker cards are real buttons with `aria-pressed`, filter inputs have `aria-label`. Existing `data-testid`s (`button-open-*-picker`, `modal-*-picker`, `*-channel-grid`, `*-channel-card-*`) preserved. Page SCSS module replaced with Tailwind utilities.
- AutoMessageBillboardPage: message sending extracted into `useBillboardDemo` (series timers are cleared on unmount); controls extracted into memoized `DemoControls`; empty input now reports an error and successful sends render feedback in a `role="status" aria-live="polite"` region; form submit works from the keyboard; info list is a semantic `<ul>`. Page SCSS module replaced with Tailwind utilities.
- WTelegramPage: status polling via `useAsyncResource` re-run by a 3s tick, with `AbortSignal` passed to the client and no spinner flicker once status is known; status and verification-code cards extracted into memoized components; relogin/code submit keep toasts and page-level error `Alert`. Existing testids (`page-wtelegram`, `wtelegram-status-card`, `wtelegram-loading`, `wtelegram-auth-tag`, `wtelegram-code-card`, `input-verification-code`, `button-submit-code`, `button-relogin`) preserved. Page SCSS module replaced with Tailwind utilities.
- Covered by: no dedicated page tests existed for this group before the refactor, and none were added (the pages are exercised manually). Verification: `yarn type-check` (passes) and ESLint on the changed files.
- Scenarios to check manually: bridge initial load/empty/error, create binding through both pickers, enable/disable and delete binding, billboard test/series/emote feedback, WTelegram polling continues, verification-code submit, relogin.
- No new network access in tests; all calls still go through the existing generated HTTP clients.

### Pages group G6 (`src/MARS.ClientUi/src/pages/Layout`, `WelcomePage`)

- Type: app shell + main page (routes preserved: `/` and every `Layout`-wrapped route unchanged).
- Layout: skip link `#main-content`, landmark structure (header/nav/main/footer), reduced-motion handling; theme colors come from CSS variables instead of per-render inline styles.
- Header: navigation data extracted to `headerNavigation.ts`; desktop dropdowns built once and open on hover plus click/Enter; mobile accordion exposes `aria-expanded`/`aria-controls`/`aria-current`, closes on Escape with focus returned to the toggle; `navbar`/`nav-logo`/dropdown/link testids preserved.
- Footer: link sections and social links split into memoized components with `nav` landmarks; brand and legal copy use Tailwind spacing/typography; hover transitions respect reduced motion.
- WelcomePage: initial load via `useAsyncResource`, 3s polling paused while the tab is hidden; `StateBlock.Loading`/`StateBlock.Error` for load states; stat/connection/quick-link/wedding cards extracted and memoized; accessible status tag and section labels; particle background only under `motion-safe`.
- Covered by: `src/MARS.ClientUi/src/pages/Layout/Header/Header.test.tsx` and `src/MARS.ClientUi/src/pages/WelcomePage/WelcomePage.test.tsx` (Vitest unit, jsdom, fetch and router mocked).
- Scenarios: header testids and MARS brand, WelcomePage loading text, dashboard title, quick-link testids after stats load, page testid.
- No network access; fetch returns a mocked `{ success, result }` envelope.

### Routes catalogue now lists external (non-React) Gateway pages (`src/MARS.ClientUi/src/pages/RoutesPage`, `src/MARS.ClientUi/src/routes/config/externalRoutes.ts`, `src/MARS.Gateway/appsettings.json`)

- Entry point: `/routes`.
- Surface: `RoutesPage` merges `allRoutes` with a new `externalRoutes` array (`{ path, name, href, type: "external" }`). External entries are shown in their own "Внешние страницы" group with filter tab, icon, colour and counts, and render as plain `<a href target="_blank" rel="noopener noreferrer">` cards (marker `↗`) instead of react-router `<Link>`. `allRoutes`/`Routes.tsx` are untouched, so the SPA router and YARP catch-all behaviour do not change.
- External entries added: `/storage-ui/index.html` (MediaStorage Razor UI), `/egress-proxy/ui` (mihomo dashboard, new YARP alias `egress-proxy-ui` → cluster `egress-proxy`, `PathRemovePrefix: /egress-proxy`; existing `/egress/ui` kept), `/tts-player/Player` (TTS Razor player; `/tts-player` prefix + `Pages/Player.cshtml`), `/swagger` (Gateway Swagger aggregator UI).
- Covered by: `src/MARS.ClientUi/src/pages/RoutesPage/RoutesPage.test.tsx` (SSR markup, `RoutesPage` module mocked) and `tests/MARS.Gateway.Tests/OverlayHubRouteTests.cs` (`Egress_proxy_ui_alias_points_to_egress_cluster`, `Egress_ui_route_is_preserved_next_to_the_alias`, plus `/egress-proxy` added to `YarpRoutedPrefixes`).
- Scenarios: external group label/filter tab present, external card renders `href` + `target="_blank"` + `rel="noopener noreferrer"`, `↗` marker rendered, internal routes still render router links; Gateway config keeps the old `/egress/ui` route and points the alias at the existing `egress-proxy` cluster.

### Follow-up: MediaStorage Git status, auto-commit and Discord relay docs

- `src/MARS.MediaStorage/MARS.MediaStorage.Infrastructure.Git/CachedMediaGitStatusService.cs`: post-`SyncAsync` invalidation defers the walk (`MarkStaleLocked`, generation guard); explicit `Invalidate()` still starts it. `PushAsync`/`HasPendingPush` forwarding is covered by `CachedMediaGitStatusServiceTests.PushAndPendingPushAreForwardedToInnerService`.
- `src/MARS.MediaStorage/MARS.MediaStorage.Infrastructure.Git/MediaGitAutoCommitter.cs`: skips silently while the status cache is loading, so startup no longer logs ERROR/sends Telegram.
- `src/MARS.MediaStorage/MARS.MediaStorage.Infrastructure.Git/MediaGitService.cs`: removed unreachable rename-details branch; rename is documented and tested as delete + untracked add.
- `docs/media-storage-git-token.md`, `.env.production.example`: real auto-commit latency (cache TTL + tick) and in-process-only push retry.
- `README.md`, `docs/SERVICE_MIGRATION_CHECKLIST.md`, `.qa/test-plan.md`: Discord TTS relay requires a client on `/hubs/tts`.
- `tests/MARS.Discord.Tests/Live/DiscordTtsVoiceRelayLiveTests.cs`: live tests now go through one `ReadSettings()` helper that calls `Assert.Skip`; without keys or off Windows they are reported as skipped.

## UI Flows

### Header service links — removed leftover `/static` button (`src/MARS.ClientUi/src/pages/Layout/Header/Header.tsx`)

- Entry point: global app header on every `Layout`-wrapped route (e.g. `/`), desktop service-link cluster.
- Change: deleted the second service `Button` that pointed to `/static` (`data-testid="nav-link-static"`, `AppstoreOutlined` icon) and its orphaned icon import/assertion. No route, link, or behavior was added.
- Steps: open any page rendered inside `Layout` at desktop width; inspect the right-hand service links next to the theme/style/swagger controls.
- Expected outcome: only the "MediaStorage" button (`data-testid="nav-link-mediastorage"`, `href="/storage-ui/index.html"`, opens in a new tab) is present; there is no button or icon linking to `/static` (`data-testid="nav-link-static"` must be absent). MediaStorage still opens the storage UI.
- Covered by: `src/MARS.ClientUi/src/pages/Layout/Header/Header.test.tsx` (Vitest unit, `renderToStaticMarkupWithProviders`); asserts `nav-link-mediastorage`/`href="/storage-ui/index.html"` and no static-link assertion remains.
- No network access; router/theme are mocked in tests.

### `/routes` — external Gateway pages are listed and open in a new tab

- Entry point: open `/routes` (main site, `Layout`-wrapped), then use the "Внешние страницы" filter tab (`data-testid="filter-tab-external"`) or search.
- Steps:
  1. Open `/routes` and confirm the total counter includes the four external entries.
  2. Click the `Внешние страницы` filter tab; only the four external cards remain.
  3. Hover/click each card: `MediaStorage UI`, `Egress Proxy (mihomo)`, `TTS Player`, `Swagger UI`.
  4. Search for `swagger` or `storage` and confirm the matching external card stays visible.
- Expected outcome: each external card is an `<a>` with `target="_blank"` and `rel="noopener noreferrer"` (opens in a new tab, marker `↗`) and lands on a real page served through the Gateway: `/storage-ui/index.html` renders the storage UI, `/egress-proxy/ui` renders the mihomo dashboard, `/tts-player/Player` renders the TTS player, `/swagger` renders the Swagger UI. Internal cards still navigate inside the SPA without a full page load.
- Covered by: `src/MARS.ClientUi/src/pages/RoutesPage/RoutesPage.test.tsx`; Gateway routing by `tests/MARS.Gateway.Tests/OverlayHubRouteTests.cs`.
- No network access in unit tests; external `href`s are asserted from SSR markup only.

### MediaStorage storage UI — page renders without waiting for Git status (`/storage-ui/index.html`)

- Entry point: `GET /storage-ui/index.html` (MARS.MediaStorage Razor Pages; also linked from the ClientUi header/routes page and reachable through the Gateway).
- Change: `IndexModel.OnGetAsync` no longer awaits `IMediaGitService.GetStatusAsync`. Git status is served from a TTL cache (`IMediaGitStatusCache` / `CachedMediaGitStatusService`) refreshed in the background; the header shows `Git: Состояние Git обновляется…` until the first snapshot is ready.
- Steps:
  1. Open `/storage-ui/index.html` on a stack with `MEDIA_GIT_ENABLED=true` and the large media working copy.
  2. Measure time to first byte/full HTML: expected well under ~2 s (previously 6–135 s).
  3. Watch the header `Git:` line: during the first background refresh it may read `Состояние Git обновляется…`; the page script then polls `/api/MediaStorage/git/status` and replaces it with `Git: <branch> · ожидают синхронизации: <count>` without a reload.
  4. Navigate directories, search, open a preview and trash; these flows are unchanged.
- Expected outcome: page HTML returns promptly; directory tree, file panel and preview work as before; Git badge eventually shows branch and pending count; no console errors.
- Covered by: `tests/MARS.MediaStorage.Tests/MediaStorageRazorPagesTests.GetRequest_RendersWithoutWaitingForSlowGitStatus` (fake Git status delays 30 s, page renders in < 5 s and shows the loading placeholder) and `CachedMediaGitStatusServiceTests` (non-blocking snapshot, TTL background refresh, sync invalidation).

### MediaStorage "Обновить" button — Git refresh stays non-blocking

- Entry point: `POST /storage-ui/index.html?handler=Refresh` (header "Обновить" and tree "↻" buttons).
- Change: the handler invalidates the cached Git status and redirects immediately instead of awaiting the full `RetrieveStatus` walk.
- Steps: click `Обновить`; confirm the redirect returns immediately; the header may briefly show the loading text, then the polled status updates.
- Expected outcome: browse cache/tree invalidation still works; Git badge updates after the background refresh; the POST does not hang for tens of seconds.

## API Endpoints

### GET /api/MediaStorage/git/status

- Auth: same as the other MediaStorage REST endpoints (no additional auth added; Gateway/proxy policy unchanged).
- Change: still returns `OperationResult<GitStatusResult>` with the same payload shape (`success`, `result.isRepositoryReady`, `result.pendingPaths`, `result.currentBranch`, `result.error`), but now serves the cached Git snapshot instead of running a full `RetrieveStatus` on every request. Adds response header `X-Git-Status-Refreshing: true|false`.
- Request: no body, no query parameters.
- Response: `200 OK`. On a cold start `result.isRepositoryReady=false` and `result.error` carries the loading message; once the background refresh completes, `X-Git-Status-Refreshing` is `false` and the result carries the branch and pending paths. Repeated calls while `X-Git-Status-Refreshing: true` are cheap and return the last snapshot.
- Covered by: `tests/MARS.MediaStorage.Tests/CachedMediaGitStatusServiceTests` and `MediaStorageUploadTests.GitStatusReturnsRepositoryState` (controller contract unchanged).

### MediaStorage Git status cache — «Обновить»/Sync во время идущего обхода

- Entry point: `POST /storage-ui/index.html?handler=Refresh`, `POST /api/storage/sync` (успешный `SyncAsync`), любая операция хранилища, вызывающая `IMediaGitService.SyncAsync`.
- Change: явный `Invalidate()` («Обновить») больше не теряется, если фоновый обход рабочей копии уже идёт: выставляется `_refreshRequested`, и обход повторяется сразу после завершения текущего, не дожидаясь TTL в 5 минут. Успешный `SyncAsync` больше не запускает обход: он только помечает снимок устаревшим через приватный `MarkStaleLocked()`, а обход начнёт следующее чтение статуса. `IsRefreshing` отражает состояние под тем же lock, что и запуск обхода.
- Steps:
  1. Открыть `/storage-ui/index.html` на стенде с `MEDIA_GIT_ENABLED=true` и большой рабочей копией, дождаться, пока `RetrieveStatus` идёт в фоне (в заголовке `Git: Состояние Git обновляется…`).
  2. Не дожидаясь конца обхода нажать «Обновить».
  3. Дождаться, пока `X-Git-Status-Refreshing` станет `false`.
- Expected outcome: счётчик «ожидают синхронизации» отражает состояние после нажатия (обход выполнен повторно), а не снимок, снятый до него; HTTP-ответ на «Обновить» по-прежнему мгновенный.
- Covered by: `tests/MARS.MediaStorage.Tests/CachedMediaGitStatusServiceTests.Invalidate_DuringRefresh_RepeatsWalkInsteadOfWaitingForTtl`.

### MediaStorage `SyncAsync` — обход статуса откладывается

- Entry point: любой успешный `IMediaGitService.SyncAsync` (загрузка, выборочная синхронизация, автофиксация FileWatcher).
- Change: после успешного коммита/пуша кэш помечается устаревшим без немедленного `RetrieveStatus`. Серия загрузок перестаёт выстраиваться в очередь за повторными полными обходами рабочей копии, которые держат `MediaGitService._gate` десятки секунд.
- Steps: выполнить подряд несколько операций записи на большой рабочей копии; следующий рендер `/storage-ui/index.html` или `GET /api/MediaStorage/git/status` запускает фоновый обход, не блокируя ответ.
- Expected outcome: между операциями нет запущенного обхода (`IsRefreshing=false`, inner `GetStatusAsync` не вызван), первый же следующий запрос статуса его запускает и отдаёт прежний снимок до завершения.
- Covered by: `tests/MARS.MediaStorage.Tests/CachedMediaGitStatusServiceTests.SyncAsync_SuccessMarksSnapshotStaleWithoutStartingWalk`.

### MediaStorage автофиксация — прогревающийся кэш не логируется как ошибка

- Entry point: первая периодическая сверка `MediaStorageFileWatcher` после старта сервиса.
- Change: `MediaGitAutoCommitter` получает `IMediaGitStatusCache` и молча пропускает проход, если снимок ещё не готов и кэш сообщает `IsRefreshing`. Заглушка «Состояние Git обновляется…» больше не пишет ERROR и не уходит в Telegram, в том числе при `MEDIA_GIT_ENABLED=false`. Настоящие ошибки (сломанный репозиторий, отказ push) логируются как раньше.
- Expected outcome: старт MediaStorage не даёт ERROR/Telegram-алертов; после публикации первого снимка автофиксация работает штатно.
- Covered by: `tests/MARS.MediaStorage.Tests/MediaGitAutoCommitterTests.CommitPendingChangesAsync_SkipsSilently_WhileStatusCacheIsLoading`.

### MediaStorage git status — переименование приходит как удаление + добавление

- Entry point: `GET /api/MediaStorage/git/status`, автофиксация FileWatcher.
- Change: удалена недостижимая ветка `RenamedInIndex`/`RenamedInWorkdir` в `MediaGitService.GetStatusAsync`: обнаружение переименований по-прежнему выключено. Переименование приходит парой «удалён старый путь» + «новый путь не отслеживается», оба пути попадают в pending через `entry.FilePath` и коммитятся явным списком.
- Expected outcome: после переименования файла в рабочей копии коммит содержит удаление старого и добавление нового пути (Git видит это как move).
- Covered by: `tests/MARS.MediaStorage.Tests/MediaGitServiceTests.SyncAsync_WithPathFilter_CommitsRenameAsMove` и `MediaGitAutoCommitterIntegrationTests.CommitPendingChangesAsync_PublishesRenameAsMove`.

### Discord TTS relay (`MARS.TTS` → `MARS.Discord`, gRPC `DiscordMessageService.PlaySpeech`)

- Type: inter-service gRPC call with a Discord voice side effect; no external route (`discord:8081`, gRPC policy `ServiceAuth`/`X-Api-Key`).
- Entry point: after synthesis, `TtsQueueService.RenderAndPushAsync` fire-and-forgets `ITtsDiscordRelay.RelayAsync`; `DiscordTtsRelay` calls `PlaySpeech` with `{ bytes wav; string text; }`, a 5 s timeout, and logs delivery failures instead of failing browser TTS playback.
- Discord side: `PlaySpeech` rejects empty/oversized (>50 MB) or malformed WAV with `InvalidArgument`, acks and drops the phrase when routing is off, else converts PCM16 mono WAV to 48 kHz stereo s16le (`WavToPcmConverter`, NAudio.Core, managed) and enqueues `HandleRelayedAudioAsync`.
- Routing gate: the bot joins `DiscordConfig:TtsRelayTargetVoiceChannelId` only while `DiscordConfig:TtsRelayTargetUserId` is in that channel; voice-state events plus a 5 s poll refresh the gate. The target leaving cancels the current phrase, clears the queue and disconnects.
- Listener requirement: the relay only receives audio while at least one client is connected to `/hubs/tts`. `TtsQueueService.EnqueueAsync`/`ProcessAsync` drop messages when `hubPresence.ConnectedClients == 0`, before synthesis, so with no player connected nothing reaches gRPC or Discord. This is a product gate, not a relay defect: open the TTS player before checking relay playback.
- Playback: sequential queue with an emergency 1 GB cap that drops the oldest chunks; a playback failure resets the voice connection and the next chunk reconnects.
- Expected outcome: with `DISCORD_BOT_TOKEN`, `DISCORD_TTS_RELAY_TARGET_USER_ID` and `DISCORD_TTS_RELAY_TARGET_VOICE_CHANNEL_ID` set and the target user in the channel, each synthesized phrase is audible in the channel; with an empty token or zero IDs the container stays healthy and the phrase is acked and dropped.
- Transport limit: client `ConfigureChannel` and server `GrpcServiceOptions<DiscordMessageGrpcService>` both allow 50 MB; the server option must stay on the implementation type registered in `MapGrpcService`, otherwise long phrases fall back to the 4 MB default.
- Covered by: `tests/MARS.Discord.Tests/Services/DiscordMessageGrpcServiceTests.cs`, `DiscordTtsVoiceRelayServiceTests.cs`, `WavToPcmConverterTests.cs`, `tests/MARS.TTS.Tests/DiscordTtsRelayTests.cs` (unit, MTP). Real Discord verification lives in `tests/MARS.Discord.Tests/Live` (Windows + `MARS_DISCORD_TTS_RELAY_*`, skipped elsewhere).
- Docker: the final image installs `libsodium23`/`libopus0` and unversioned `libsodium.so`/`libopus.so` symlinks on Ubuntu 24.04 (`aspnet:11.0`), which VoiceNext's native imports require.
