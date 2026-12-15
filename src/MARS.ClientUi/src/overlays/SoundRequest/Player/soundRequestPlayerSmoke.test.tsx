import "@testing-library/jest-dom/vitest";

import { screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => ({
  send: vi.fn(),
  release: vi.fn(),
  acquire: vi.fn(),
  start: vi.fn(),
  stateList: vi.fn(),
  queueList: vi.fn(),
  historyList: vi.fn(),
}));

vi.mock("@/shared/api/realtime/hubConnections", () => ({
  soundRequestConnection: {
    acquire: mocks.acquire,
    start: mocks.start,
  },
}));

vi.mock("@/shared/api", async importOriginal => {
  const actual = await importOriginal<typeof import("@/shared/api")>();
  class SoundRequestStub {
    soundRequestStateList = mocks.stateList;
    soundRequestQueueList = mocks.queueList;
    soundRequestHistoryQueueItemsList = mocks.historyList;
  }
  return { ...actual, SoundRequest: SoundRequestStub };
});

vi.mock("./Background", async () => {
  const React = await import("react");
  return {
    LiquidChrome: () =>
      React.createElement("div", { "data-testid": "liquid-chrome-stub" }),
  };
});

import { installRootStateTransport } from "@/tests/root-state-transport";
import type { RootStateTransport } from "@/tests/root-state-transport";
import { renderWithProviders } from "@/tests/renderWithProviders";

import { StreamerConsole } from "../Console/StreamerConsole";
import { SoundRequestPlayerMobile } from "./Mobile/SoundRequestPlayerMobile";
import { SoundRequestPlayer } from "./SoundRequestPlayer";
import { SoundRequestLayoutHost } from "./layouts/SoundRequestLayoutHost";
import { seedPlayerStore } from "./Variants/__fixtures__";
import { playingPlayerStateFixture } from "./Variants/__fixtures__/playerFixtures";

let transport: RootStateTransport;

const ok = (data: unknown) => ({ data: { success: true, message: "", data } });

beforeEach(() => {
  transport = installRootStateTransport();
  history.replaceState(null, "", "/");
  localStorage.clear();
  vi.spyOn(console, "log").mockImplementation(() => {});
  vi.spyOn(console, "warn").mockImplementation(() => {});
  vi.spyOn(console, "error").mockImplementation(() => {});

  mocks.send.mockResolvedValue(undefined);
  mocks.acquire.mockReturnValue(mocks.release);
  mocks.start.mockResolvedValue({ send: mocks.send });
  mocks.stateList.mockResolvedValue(ok(playingPlayerStateFixture));
  mocks.queueList.mockResolvedValue(ok([]));
  mocks.historyList.mockResolvedValue(ok([]));

  seedPlayerStore();
});

afterEach(() => {
  transport.restore();
  vi.restoreAllMocks();
});

describe("SoundRequestPlayer (smoke)", () => {
  it("десктоп: рендерит хост раскладок и классику внутри инициализатора", async () => {
    renderWithProviders(<SoundRequestPlayer />);

    expect(await screen.findByTestId("sr-layout-host")).toBeInTheDocument();
    expect(screen.getByTestId("liquid-chrome-stub")).toBeInTheDocument();
    await waitFor(
      () =>
        expect(screen.getByTestId("obs-sr-player-desktop")).toBeInTheDocument(),
      { timeout: 10000, interval: 50 }
    );
  });

  it("StreamerConsole оборачивает плеер в obs-tracklist", async () => {
    renderWithProviders(<StreamerConsole />);

    expect(screen.getByTestId("obs-tracklist")).toBeInTheDocument();
    expect(await screen.findByTestId("sr-layout-host")).toBeInTheDocument();
  });
});

describe("SoundRequestLayoutHost (smoke)", () => {
  it("рендерит переключатель темы и активную (classic) раскладку", async () => {
    renderWithProviders(<SoundRequestLayoutHost />);

    const host = await screen.findByTestId("sr-layout-host");
    expect(host.getAttribute("data-layout")).toBe("classic");
    expect(screen.getByTestId("sr-layout-switcher")).toBeInTheDocument();

    await waitFor(
      () =>
        expect(screen.getByTestId("obs-sr-player-desktop")).toBeInTheDocument(),
      { timeout: 10000, interval: 50 }
    );
  });
});

describe("SoundRequestPlayerMobile (smoke)", () => {
  it("рендерит текущий трек, управление и очереди", () => {
    renderWithProviders(<SoundRequestPlayerMobile />);

    expect(screen.getByTestId("obs-sr-player-mobile")).toBeInTheDocument();
    expect(screen.getByText("Управление")).toBeTruthy();
    expect(screen.getByText(/Очередь \(\d+\)/)).toBeTruthy();
    expect(screen.getByText(/Ближайшие 5 заказов \(\d+\)/)).toBeTruthy();
  });
});
