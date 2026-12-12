---
name: mars-coverage
description: Measure and improve MARS .NET method coverage; use the canonical local coverage pipeline, inspect gaps, and diagnose MTP/Coverlet issues.
---

# MARS coverage

## Canonical pipeline

Use `.github/scripts/coverage-local.ps1` as the source of truth. `scripts/windows/coverage.ps1` delegates to it; `scripts/unix/coverage.sh` mirrors its steps. Restore local tools from `.config/dotnet-tools.json` before running ReportGenerator.

```powershell
# Full CI-equivalent measurement and gate
.\.github\scripts\coverage-local.ps1

# One project, diagnostic only; not comparable to the merged CI result
.\.github\scripts\coverage-local.ps1 -Project MARS.OBS.Tests -NoGate

# Rebuild merged report and gate from existing per-project reports
.\.github\scripts\coverage-local.ps1 -SkipTests
python .\.github\scripts\coverage-gaps.py --merged coverage-local/coverage-report/Cobertura.xml --top 40
```

Important parameters: `-Project`, `-MaxParallel`, `-ThresholdMethods`, `-NoGate`, `-SkipBuild`, `-SkipTests`. Reports are written to ignored `coverage-local/`.

The script compares `tests/*.Tests` with the `tests` matrix in `.github/workflows/ci.yml`; a mismatch is an error. `MARS.ClientUi.Tests` is an intentional E2E-only exclusion, not a coverage project.

## Rules that keep the number honest

- CI coverage runs only after the complete test matrix succeeds. Do not run or interpret coverage from a partial test set as the CI result.
- Merge Cobertura reports with ReportGenerator; never add per-project percentages or method counts. Shared assemblies are instrumented by multiple test projects.
- The gate measures **methods**, not Cobertura line-rate/branch-rate. See `.github/scripts/coverage-gate.py` for the authoritative implementation.
- `--coverlet-include "[MARS.*]*"` is required to exclude third-party assemblies. Exclude test assemblies and migrations as configured by the canonical script.
- `coverlet.MTP` is used with Microsoft.Testing.Platform. VSTest collectors are not interchangeable. Test-app options go after `--`.
- An empty report set is an error, not zero percent.
- Do not hardcode current coverage percentages or project counts in guidance; they change as code and CI evolve.

## Frontend coverage

Frontend coverage is measured separately from the .NET pipeline: another tool (vitest + v8), another set of files, and no method-based gate. Do not merge it with the backend number.

- Config: `test.coverage` in `src/MARS.ClientUi/vitest.config.ts` (provider `v8`, `include: ["src/**/*.{ts,tsx}"]`, test/story/`.d.ts` files and the generated `src/api/**` excluded, `reportsDirectory: "coverage"`).
- Command: `cd src/MARS.ClientUi && npx vitest run --coverage --testTimeout=60000`, or the wrapper `.\scripts\windows\coverage.ps1 -Frontend` / `./scripts/unix/coverage.sh --frontend`.
- `--testTimeout=60000` is required: coverage instrumentation pushes several existing test files past the 15 s `testTimeout` in the config. Do not raise the shared timeout instead — it still has to catch a hung test.
- `SKIP_STORYBOOK_VITEST=1` keeps the Storybook browser project out of the run; otherwise vitest installs Playwright and Chromium for nothing.
- Reports: `src/MARS.ClientUi/coverage/` — `coverage-summary.json`, `lcov.info`, `index.html`.
- Thresholds in the config are lines 60 / branches 60 / functions 95 / statements 95. They are a **target**, not the current state; the measured baseline is recorded in the `test.coverage` comment in `src/MARS.ClientUi/vitest.config.ts`; the CI job comment in `.github/workflows/ci.yml` repeats the same figures — keep them in sync. Raise them as tests arrive; never lower them.
- CI job `tests / MARS.ClientUI coverage` in `.github/workflows/ci.yml` runs this measurement. It is **non-blocking**: the coverage step is marked `continue-on-error`, the report is uploaded as `frontend-coverage-report`, a target-vs-current table goes to the step summary, and `ci-summary` lists the job as report-only, so a failed run never turns the workflow red or blocks a merge.

## Prioritizing gaps

Use `coverage-gaps.py --merged <Cobertura.xml> --top 0 --format json` to rank classes by uncovered methods, then group by package.

1. Pure logic (validators, filters, mappers) usually yields the most coverage per test.
2. Services depending on interfaces can be exercised with Moq or `DependencyStubFactory`.
3. If construction starts network/IRC/websocket clients, introduce an interface/factory seam in production code. Do not make tests depend on live services.
4. `Program.Main` calling `app.Run()` is blocking; extract app construction if it must be tested.

## Known testing traps

- `YtDlpYouTubeApi` talks to `MARS.YouTube` over HTTP. Keep `IYouTubeApi` as the seam: resolver tests use a fake API, and client tests use a fake `HttpMessageHandler`. The concrete wrapper is intentionally excluded from public-contract reflection tests.
- EF tests must use real PostgreSQL via Testcontainers and service migrations. InMemory/SQLite do not reproduce PostgreSQL semantics.
- Npgsql `timestamptz` requires UTC. `MarsUtcDates` normalizes writes; values read from PostgreSQL have `DateTimeKind.Utc`. Convert to local time only at presentation boundaries.
- `SaveChangesAsync` reports changed rows, not necessarily the number of input records.
- TwitchLib response DTOs with internal setters cannot reliably be fabricated through a mocked `ITwitchAPI`; test failure paths or isolate response parsing behind a seam.
- `RabbitMqConsumerBase.Deserialize<T>` lets malformed JSON escape to retry/DLQ. A JSON `null` is a separate case.
- A pre-cancelled `BackgroundService` token prevents the loop body from running. To test the body, trigger an observable signal or call the extracted worker step.
- For fire-and-forget work, wait for an observable condition with a bounded timeout, not an arbitrary fixed `Task.Delay`.
- Moq cannot use `It.IsAnyType` as a generic `Callback` parameter. Use a small custom logger implementation when capturing `ILogger.Log`.
- A mocked `ILogger<T>` may require an accessible public `T` for Castle proxy generation.
- Twitch reward IDs parsed as GUIDs must be valid GUID strings in fixtures.

For test fixtures, PostgreSQL factories, and cancellation tokens, also read `backend-test-helpers`. For MTP command syntax and output parsing, read `dotnet-test-run`.
