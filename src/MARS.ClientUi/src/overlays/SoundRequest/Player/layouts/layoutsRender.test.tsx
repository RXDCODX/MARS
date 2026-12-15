import "@testing-library/jest-dom/vitest";

import { screen, waitFor } from "@testing-library/react";
import { Suspense } from "react";
import { beforeEach, describe, expect, test, vi } from "vitest";

const hubMocks = vi.hoisted(() => {
  const fakeAdapter = {
    status: "connected",
    subscribeStatus: vi.fn(() => () => {}),
    connect: vi.fn().mockResolvedValue(undefined),
    send: vi.fn().mockResolvedValue(undefined),
    invoke: vi.fn().mockResolvedValue(undefined),
    disconnect: vi.fn().mockResolvedValue(undefined),
    on: vi.fn(() => () => {}),
    off: vi.fn(),
  };
  const connection = {
    acquire: vi.fn(() => () => {}),
    start: vi.fn().mockResolvedValue(fakeAdapter),
    stop: vi.fn().mockResolvedValue(undefined),
    current: vi.fn(() => fakeAdapter),
  };

  return { fakeAdapter, connection };
});

vi.mock("@/shared/api/realtime/hubConnections", () => ({
  soundRequestConnection: hubMocks.connection,
  scoreboardConnection: hubMocks.connection,
  steamConnection: hubMocks.connection,
}));

import { renderWithProviders } from "@/tests/renderWithProviders";

import {
  seedEmptyPlayerStore,
  seedPlayerStore,
} from "../Variants/__fixtures__";

import { LAYOUT_ORDER, LAYOUT_REGISTRY } from "./layouts";

/**
 * Раскладки грузятся лениво (кроме classic): тест рендерит каждую запись
 * реестра, чтобы стрелки `lazy(() => import(...).then(...))` в `layouts.ts`
 * выполнились, а компонент реально появился в DOM. Хаб не открывается:
 * `hubConnections` замокирован выше так же, как в
 * `useSoundRequestPlayer.test.ts`.
 */
const expectedTestIdByLayout: Record<string, string> = {
  classic: "obs-sr-player-desktop",
  rail: "sr-layout-rail",
  tabbed: "sr-layout-tabbed",
  deck: "sr-layout-deck",
  bento: "sr-layout-bento",
  fanzine: "sr-layout-fanzine",
  hud: "sr-layout-hud",
};

beforeEach(() => {
  vi.spyOn(console, "error").mockImplementation(() => {});
  vi.spyOn(console, "warn").mockImplementation(() => {});
  vi.spyOn(console, "log").mockImplementation(() => {});
  seedPlayerStore();
});

describe("раскладки пульта SoundRequest (LAYOUT_REGISTRY)", () => {
  test.each([...LAYOUT_ORDER])("рендерит раскладку %s", async layoutId => {
    const ActiveLayout = LAYOUT_REGISTRY[layoutId].component;
    const { container } = renderWithProviders(
      <Suspense
        fallback={<div data-testid="sr-layout-fallback">Загрузка…</div>}
      >
        <ActiveLayout />
      </Suspense>
    );

    await waitFor(
      () =>
        expect(
          screen.queryByTestId("sr-layout-fallback")
        ).not.toBeInTheDocument(),
      { timeout: 10000, interval: 50 }
    );

    expect(
      screen.getByTestId(expectedTestIdByLayout[layoutId]!)
    ).toBeInTheDocument();
    expect(container.textContent?.trim().length).toBeGreaterThan(0);
  });

  test("рендерит классическую раскладку с пустой очередью", async () => {
    seedEmptyPlayerStore();
    const ActiveLayout = LAYOUT_REGISTRY.classic.component;
    const { container } = renderWithProviders(
      <Suspense
        fallback={<div data-testid="sr-layout-fallback">Загрузка…</div>}
      >
        <ActiveLayout />
      </Suspense>
    );

    await waitFor(
      () =>
        expect(
          screen.queryByTestId("sr-layout-fallback")
        ).not.toBeInTheDocument(),
      { timeout: 10000, interval: 50 }
    );

    expect(screen.getByTestId("obs-sr-player-desktop")).toBeInTheDocument();
    expect(container.textContent?.trim().length).toBeGreaterThan(0);
  });
});
