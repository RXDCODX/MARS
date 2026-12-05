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

### Dashboard and EnvironmentVariablesPage (`src/MARS.ClientUi/src/pages/Dashboard`, `EnvironmentVariablesPage`)

- Type: admin/main pages (routes preserved).
- Dashboard: overview/activities/stats/metrics loaded from `dashboardApi` (axios), polled with interval timers; loading and partial-data states via StateBlock/antd Tag.
- EnvironmentVariablesPage: page shell composed of header/toolbar/error alert/table/form/delete modal; zustand store owns loading, search/sort, form and mutation state.
- Covered by: `src/MARS.ClientUi/src/pages/Dashboard/Dashboard.test.tsx` and `src/MARS.ClientUi/src/pages/EnvironmentVariablesPage/EnvironmentVariablesPage.test.tsx` (Vitest unit, jsdom, Testing Library, API/store mocked).
- Scenarios: Dashboard loading state before overview, overview metrics and service row, activity feed row, partial-data header on overview failure; EnvironmentVariablesPage page shell and empty state, loaded variable row/count, store error alert; helper parsing tests also cover `data` fallback for media writes and Telegram clipboard links.
- No network access; `dashboardApi` and the zustand store are mocked with `vi.mock`.

### Pages group G8 (`src/MARS.ClientUi/src/pages/ContactsPage`, `DocsPage`, `AboutPage`, `ServerViewer`, `OverlayTestPanel`)

- Type: public site pages + service manager drawer pages (routes preserved: `/contacts`, `/docs`, `/about`, `/services|/admin|/dashboard|/main`, overlay test route).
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
