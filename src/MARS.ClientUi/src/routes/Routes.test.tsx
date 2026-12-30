import { act, cleanup, render, waitFor } from "@testing-library/react";
import {
  afterAll,
  afterEach,
  beforeAll,
  describe,
  expect,
  it,
  vi,
} from "vitest";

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
  const makeConnection = () => ({
    acquire: vi.fn(() => () => {}),
    start: vi.fn().mockResolvedValue(fakeAdapter),
    stop: vi.fn().mockResolvedValue(undefined),
    current: vi.fn(() => fakeAdapter),
  });

  return { fakeAdapter, makeConnection };
});

// Нейтрализация как в routesRender.test.tsx: хабы не открываются
// (иначе SignalR ретраится по 5 с), tgs-player не пишет в canvas.
vi.mock("@/shared/api/realtime/SignalRHubAdapter", () => ({
  createSignalRHubAdapter: () => hubMocks.fakeAdapter,
  createOverlayHubAdapter: () => hubMocks.fakeAdapter,
  createScoreboardHubAdapter: () => hubMocks.fakeAdapter,
  createSoundRequestHubAdapter: () => hubMocks.fakeAdapter,
  createSteamHubAdapter: () => hubMocks.fakeAdapter,
}));

vi.mock("@/shared/api/realtime/hubConnections", () => ({
  soundRequestConnection: hubMocks.makeConnection(),
  scoreboardConnection: hubMocks.makeConnection(),
  steamConnection: hubMocks.makeConnection(),
}));

vi.mock("@lottiefiles/lottie-player/dist/tgs-player", () => ({
  TGSPlayer: class {
    constructor() {}
  },
}));

import { useOverlayHubStore } from "@/shared/stores/overlayHubStore";
import { Providers } from "@/tests/renderWithProviders";
import {
  installRootStateTransport,
  type RootStateTransport,
} from "@/tests/root-state-transport";

import PrivateRoutes from "./Routes";

/**
 * Настоящий экспортируемый компонент из Routes.tsx. У него собственный
 * BrowserRouter, поэтому MemoryRouter снаружи не сработает: путь кладём
 * в window.history ДО рендера. Рендер всех четырёх .map по конфигам
 * маршрутов выполняется на любом пути.
 */
let transport: RootStateTransport;

beforeAll(() => {
  transport = installRootStateTransport();
  transport.request.mockImplementation(async () => ({
    data: { success: true, result: [], data: [] },
  }));
  useOverlayHubStore.setState({
    invoke: (() => Promise.resolve()) as never,
  });
  vi.spyOn(console, "error").mockImplementation(() => {});
  vi.spyOn(console, "warn").mockImplementation(() => {});
  vi.spyOn(console, "log").mockImplementation(() => {});
  vi.spyOn(console, "info").mockImplementation(() => {});
  vi.spyOn(console, "debug").mockImplementation(() => {});
});

afterAll(() => {
  transport.restore();
});

afterEach(() => {
  cleanup();
});

describe("Routes PrivateRoutes", () => {
  it.each([
    "/",
    "/commands",
    "/pyroalerts",
    "/scoreboard-admin",
    "/tekken",
    "/tekken-overlay",
    "/media-cookies",
    "/voice-clips",
    "/speech-recognition",
    "/media-info/voice",
    "/discord",
  ])("рендерит путь %s без падения", async path => {
    window.history.pushState({}, "", path);
    const { container } = render(
      <Providers>
        <PrivateRoutes />
      </Providers>
    );

    expect(window.location.pathname).toBe(path);
    // Lazy-страница или её спиннер: дерево маршрутов смонтировано.
    expect(container.innerHTML.length).toBeGreaterThan(0);

    await act(async () => {
      await Promise.resolve();
    });
    await waitFor(() => expect(container.querySelector("div")).not.toBeNull(), {
      timeout: 3000,
    });
  });

  it("неизвестный путь уводит на главную (Navigate to /)", async () => {
    window.history.pushState({}, "", "/точно-не-существует-404");
    const { container } = render(
      <Providers>
        <PrivateRoutes />
      </Providers>
    );
    await waitFor(() => expect(window.location.pathname).toBe("/"), {
      timeout: 3000,
    });
    expect(container.innerHTML.length).toBeGreaterThan(0);
  });
});
