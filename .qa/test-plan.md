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