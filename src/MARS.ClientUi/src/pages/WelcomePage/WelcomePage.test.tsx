import { fireEvent, screen, waitFor } from "@testing-library/react";
import { createElement } from "react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import { activityApi } from "@/shared/api/activity";
import { dashboardApi } from "@/shared/api/dashboard";
import { homeCardsApi } from "@/shared/api/homeCards";

import { loadServerStats } from "./welcomeApi";

vi.mock("react-router-dom", () => ({
  Link: ({ children, to, ...properties }: any) =>
    createElement("a", { href: to, ...properties }, children),
}));

vi.mock("@/components/ReactBitsBackgroundsLegacy/registry", () => ({
  reactBitsBackgroundComponentRegistry: {
    Particles: () => null,
  },
}));

vi.mock("@/shared/api/dashboard", () => ({
  dashboardApi: { overview: vi.fn() },
}));

vi.mock("@/shared/api/activity", () => ({
  activityApi: { preview: vi.fn(), list: vi.fn() },
}));

vi.mock("@/shared/api/homeCards", () => ({
  homeCardsApi: {
    waifuCount: vi.fn(),
    soundRequest: vi.fn(),
    randomMemCount: vi.fn(),
    randomMemTypes: vi.fn(),
  },
}));

vi.mock("./welcomeApi", () => ({
  loadServerStats: vi.fn(),
}));

const overview = {
  services: [
    {
      name: "twitch-core",
      displayName: "Twitch Core",
      status: "running",
      cpuPercent: 10,
      memoryBytes: 1024,
      gcHeapBytes: 512,
      threadsCount: 20,
      uptimeSeconds: 3600,
    },
    {
      name: "tts",
      displayName: "TTS",
      status: "error",
      cpuPercent: 5,
      memoryBytes: 2048,
      gcHeapBytes: 1024,
      threadsCount: 20,
      uptimeSeconds: 1800,
    },
  ],
  infrastructure: [{ name: "postgres", status: "online" }],
  activeAlerts: 1,
  metricsAvailable: true,
  connections: {},
  generatedAtUtc: "2026-12-09T00:00:00Z",
};

const stats = {
  cpuUsagePercent: 0,
  memoryWorkingSetBytes: 0,
  memoryPrivateBytes: 0,
  memoryGcHeapBytes: 0,
  memoryTotalBytes: 4096,
  uptimeSeconds: 0,
  threadCount: 0,
  osVersion: "Windows",
  runtimeVersion: ".NET 11",
  version: "1.0.0",
  machineName: "MARS-PC",
  processorCount: 8,
  isEventSubConnected: true,
  isTwitchChatConnected: true,
  isOwnerTokenValid: true,
  isBotTokenValid: true,
  activeChatAccount: "bot",
  isChatFallback: false,
  isAudioControllerConnected: true,
  isTtsServiceAvailable: true,
  isTtsConnected: false,
  isPuntoSwitcherEnabled: true,
  isTtsFilterEnabled: false,
  isDiscordTtsRelayEnabled: false,
  discordGatewayConnected: true,
  lavalinkConnected: true,
  ttsHubConnected: true,
  discordRelayState: "target-not-in-channel",
};

describe("WelcomePage", () => {
  beforeEach(() => {
    globalThis.localStorage.clear();
    vi.mocked(loadServerStats).mockResolvedValue(stats);
    vi.mocked(dashboardApi.overview).mockResolvedValue(overview);
    vi.mocked(activityApi.preview).mockResolvedValue([]);
    vi.mocked(homeCardsApi.waifuCount).mockResolvedValue(42);
    vi.mocked(homeCardsApi.soundRequest).mockResolvedValue({
      queueCount: 3,
      currentTrack: "Track",
    });
    vi.mocked(homeCardsApi.randomMemCount).mockResolvedValue(10);
    vi.mocked(homeCardsApi.randomMemTypes).mockResolvedValue([
      { id: 1, name: "Memes", count: 10 },
    ]);
  });

  it("renders the main page container and heading", async () => {
    const { default: WelcomePage } = await import("./WelcomePage");

    renderWithProviders(createElement(WelcomePage));

    expect(
      await screen.findByRole("heading", {
        name: "MARS Server Dashboard",
        level: 1,
      })
    ).toBeTruthy();
    expect(screen.getByTestId("page-welcome")).toBeTruthy();
  });

  it("shows the release git tag in the header", async () => {
    const { default: WelcomePage } = await import("./WelcomePage");

    renderWithProviders(createElement(WelcomePage));

    expect(
      await screen.findByTestId("dashboard-version-tag")
    ).toHaveTextContent("v1.0.0");
  });

  it("hides the version tag for a local dev build", async () => {
    vi.mocked(loadServerStats).mockResolvedValue({
      ...stats,
      version: "0.0.0-dev",
    });
    const { default: WelcomePage } = await import("./WelcomePage");

    renderWithProviders(createElement(WelcomePage));

    await screen.findByTestId("stat-cpu");
    expect(screen.queryByTestId("dashboard-version-tag")).toBeNull();
  });

  it("shows aggregated metrics across containers", async () => {
    const { default: WelcomePage } = await import("./WelcomePage");

    renderWithProviders(createElement(WelcomePage));

    await waitFor(() => {
      expect(screen.getByTestId("stat-cpu")).toBeTruthy();
    });

    expect(screen.getByText("15.0%")).toBeTruthy();
    expect(screen.getByText("40")).toBeTruthy();
    expect(screen.getByText("1/2")).toBeTruthy();
  });

  it("opens the per-service modal from a KPI card", async () => {
    const { default: WelcomePage } = await import("./WelcomePage");

    renderWithProviders(createElement(WelcomePage));

    await screen.findByTestId("service-tile-twitch-core");

    fireEvent.click(screen.getByTestId("stat-cpu"));

    expect(await screen.findByText("CPU: по сервисам")).toBeTruthy();
    expect(screen.getByText("Открыть в Grafana")).toBeTruthy();
  });

  it("shows real connection states and relay description", async () => {
    const { default: WelcomePage } = await import("./WelcomePage");

    renderWithProviders(createElement(WelcomePage));

    await waitFor(() => {
      expect(screen.getByTestId("stat-discord-tts-relay")).toBeTruthy();
    });

    expect(screen.getByText("Плеер не подключён")).toBeTruthy();
    expect(screen.getByText("цель не в голосовом канале")).toBeTruthy();
    expect(screen.getByTestId("stat-eventsub")).toHaveTextContent(
      "Токен владельца действителен"
    );
    expect(screen.getByTestId("stat-twitch-chat")).toHaveTextContent(
      "Токен бота действителен"
    );
    expect(screen.getByTestId("stat-twitch-chat")).toHaveTextContent(
      "Активный аккаунт: bot"
    );
  });

  it("показывает недействительные токены и fallback чата", async () => {
    vi.mocked(loadServerStats).mockResolvedValue({
      ...stats,
      isOwnerTokenValid: false,
      isBotTokenValid: false,
      isChatFallback: true,
      activeChatAccount: "owner",
    });
    const { default: WelcomePage } = await import("./WelcomePage");

    renderWithProviders(createElement(WelcomePage));

    await waitFor(() => {
      expect(screen.getByTestId("stat-twitch-chat")).toBeTruthy();
    });
    expect(screen.getByTestId("stat-eventsub")).toHaveTextContent(
      "Токен владельца недействителен"
    );
    expect(screen.getByTestId("stat-twitch-chat")).toHaveTextContent(
      "Токен бота недействителен"
    );
    expect(screen.getByTestId("stat-twitch-chat")).toHaveTextContent(
      "Бот не авторизован или токен недействителен — чат работает под владельцем"
    );
  });

  it("links service tiles to the Grafana dashboard", async () => {
    const { default: WelcomePage } = await import("./WelcomePage");

    renderWithProviders(createElement(WelcomePage));

    const tile = await screen.findByTestId("service-tile-twitch-core");

    expect(tile.getAttribute("href")).toContain("/grafana/d/mars-services");
    expect(tile.getAttribute("href")).toContain("var-instance=twitch-core");
  });

  it("links the activity preview to the full page", async () => {
    const { default: WelcomePage } = await import("./WelcomePage");

    renderWithProviders(createElement(WelcomePage));

    const link = await screen.findByText("Открыть полностью");

    expect(link.getAttribute("href")).toBe("/activity");
  });

  it("opens and closes the modal from every remaining metric card", async () => {
    const { default: WelcomePage } = await import("./WelcomePage");

    renderWithProviders(createElement(WelcomePage));
    await screen.findByTestId("stat-cpu");

    const cards: Array<[string, string]> = [
      ["stat-memory-working", "Память (Working Set): по сервисам"],
      ["stat-gc-heap", "GC Heap: по сервисам"],
      ["stat-uptime", "Аптайм: по сервисам"],
      ["stat-threads", "Потоки: по сервисам"],
    ];

    for (const [testId, title] of cards) {
      fireEvent.click(screen.getByTestId(testId));
      expect(await screen.findByText(title)).toBeTruthy();

      fireEvent.click(screen.getByRole("button", { name: "Close" }));
      await waitFor(() => {
        expect(screen.queryByText(title)).toBeNull();
      });
    }
  });

  it("показывает описания relay в состояниях routing-active и lavalink-down", async () => {
    const { default: WelcomePage } = await import("./WelcomePage");

    vi.mocked(loadServerStats)
      .mockResolvedValueOnce({
        ...stats,
        discordRelayState: "routing-active",
      })
      .mockResolvedValueOnce({
        ...stats,
        discordRelayState: "lavalink-down",
      });

    const first = renderWithProviders(createElement(WelcomePage));
    await waitFor(() => {
      expect(screen.getByTestId("stat-discord-tts-relay")).toBeTruthy();
    });
    expect(screen.getByText("маршрутизирует в голосовой канал")).toBeTruthy();
    first.unmount();

    renderWithProviders(createElement(WelcomePage));
    await waitFor(() => {
      expect(screen.getByTestId("stat-discord-tts-relay")).toBeTruthy();
    });
    expect(screen.getByText("Lavalink недоступен")).toBeTruthy();
  });
});
