# Test Plan

## Surface area

### State primitives (`src/MARS.ClientUi/src/components/ui/StateBlock`, `DataTable`)

- Type: reusable UI components (no route).
- StateBlock: compound component `StateBlock.Loading/Empty/Error` with ARIA roles/live regions.
- DataTable: generic wrapper around antd Table with loading/empty handling.
- No UI flow change; consumed by pages in later waves.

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
- Scenarios: page title/testids present, default waifu list empty state, no audio manager on page, rewards response parsing levels.
- No network access; store/API mocked in tests.
EOF
echo done