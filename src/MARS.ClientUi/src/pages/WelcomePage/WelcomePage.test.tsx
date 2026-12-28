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
  twitchChatLastProbeAtUtc: "2026-12-09T00:00:00Z",
  twitchChatLastProbeSucceeded: true,
  twitchChatLastProbeError: undefined,
  twitchChatLastProbeLatencyMs: 42,
  twitchChatLastPingAtUtc: "2026-12-09T00:00:00Z",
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
    expect(screen.getByTestId("stat-twitch-chat")).toHaveTextContent(
      "Зонд: не выполняется (fallback владельца)"
    );
    expect(screen.getByTestId("stat-twitch-chat")).toHaveTextContent("PING:");
    expect(screen.getByTestId("stat-twitch-chat")).not.toHaveTextContent("OK");
    expect(screen.getByTestId("stat-twitch-chat")).not.toHaveTextContent(
      "42 мс"
    );
  });

  it("показывает успешный зонд Twitch Chat с задержкой и PING", async () => {
    const now = new Date().toISOString();
    vi.mocked(loadServerStats).mockResolvedValue({
      ...stats,
      twitchChatLastProbeAtUtc: now,
      twitchChatLastProbeSucceeded: true,
      twitchChatLastProbeLatencyMs: 42,
      twitchChatLastPingAtUtc: now,
    });
    const { default: WelcomePage } = await import("./WelcomePage");

    renderWithProviders(createElement(WelcomePage));

    const card = await screen.findByTestId("stat-twitch-chat");
    expect(card).toHaveTextContent("Зонд:");
    expect(card).toHaveTextContent("OK");
    expect(card).toHaveTextContent("42 мс");
    expect(card).toHaveTextContent("PING:");
    expect(card).toHaveTextContent("назад");
    expect(card).not.toHaveTextContent("Зонд: —");
  });

  it("показывает ошибку зонда Twitch Chat и обрезает длинный текст", async () => {
    const longError = `401 Unauthorized: ${"x".repeat(120)}`;
    vi.mocked(loadServerStats).mockResolvedValue({
      ...stats,
      twitchChatLastProbeAtUtc: new Date().toISOString(),
      twitchChatLastProbeSucceeded: false,
      twitchChatLastProbeError: longError,
      twitchChatLastProbeLatencyMs: 120,
      twitchChatLastPingAtUtc: undefined,
    });
    const { default: WelcomePage } = await import("./WelcomePage");

    renderWithProviders(createElement(WelcomePage));

    const card = await screen.findByTestId("stat-twitch-chat");
    expect(card).toHaveTextContent("Зонд:");
    expect(card).toHaveTextContent("Ошибка: 401 Unauthorized");
    expect(card).toHaveTextContent("…");
    expect(card).not.toHaveTextContent("x".repeat(100));
    expect(card).not.toHaveTextContent("OK");
    expect(card).not.toHaveTextContent("120 мс");
    expect(card).toHaveTextContent("PING: —");
  });

  it("показывает заглушку при ошибке зонда Twitch Chat без текста", async () => {
    vi.mocked(loadServerStats).mockResolvedValue({
      ...stats,
      twitchChatLastProbeSucceeded: false,
      twitchChatLastProbeError: undefined,
    });
    const { default: WelcomePage } = await import("./WelcomePage");

    renderWithProviders(createElement(WelcomePage));

    const card = await screen.findByTestId("stat-twitch-chat");
    expect(card).toHaveTextContent("Ошибка: неизвестная ошибка");
    expect(card).not.toHaveTextContent("null");
  });

  it("показывает отсутствие данных зонда и PING Twitch Chat", async () => {
    vi.mocked(loadServerStats).mockResolvedValue({
      ...stats,
      twitchChatLastProbeAtUtc: undefined,
      twitchChatLastProbeSucceeded: undefined,
      twitchChatLastProbeError: undefined,
      twitchChatLastProbeLatencyMs: undefined,
      twitchChatLastPingAtUtc: undefined,
    });
    const { default: WelcomePage } = await import("./WelcomePage");

    renderWithProviders(createElement(WelcomePage));

    const card = await screen.findByTestId("stat-twitch-chat");
    expect(card).toHaveTextContent("Зонд: —");
    expect(card).toHaveTextContent("PING: —");
    expect(card).not.toHaveTextContent("OK");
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

  it("показывает диагностику Discord Gateway при подключении", async () => {
    vi.mocked(loadServerStats).mockResolvedValue({
      ...stats,
      discordGatewayState: "Connected",
      discordGatewayLastHeartbeatAtUtc: new Date().toISOString(),
      discordGatewayLastHeartbeatLatencyMs: 37,
      discordGatewayReconnectAttempts: 0,
    });
    const { default: WelcomePage } = await import("./WelcomePage");

    renderWithProviders(createElement(WelcomePage));

    const card = await screen.findByTestId("stat-discord-gateway");
    expect(card).toHaveTextContent("Discord Gateway");
    expect(card).toHaveTextContent("Подключено");
    expect(card).toHaveTextContent("Heartbeat:");
    expect(card).toHaveTextContent("37 мс");
    expect(card).not.toHaveTextContent("Попыток переподключения");
  });

  it("показывает переподключение Discord Gateway с причиной, ошибкой и попытками", async () => {
    vi.mocked(loadServerStats).mockResolvedValue({
      ...stats,
      discordGatewayConnected: false,
      discordGatewayState: "Reconnecting",
      discordGatewayDisconnectReason: "heartbeat-timeout",
      discordGatewayLastError: "heartbeat не приходил 120с",
      discordGatewayReconnectAttempts: 3,
    });
    const { default: WelcomePage } = await import("./WelcomePage");

    renderWithProviders(createElement(WelcomePage));

    const card = await screen.findByTestId("stat-discord-gateway");
    expect(card).toHaveTextContent("Переподключение");
    expect(card).toHaveTextContent("Причина: heartbeat не приходил");
    expect(card).toHaveTextContent("Ошибка: heartbeat не приходил 120с");
    expect(card).toHaveTextContent("Попыток переподключения: 3");
  });

  it("показывает ошибку невалидного токена Discord Gateway", async () => {
    vi.mocked(loadServerStats).mockResolvedValue({
      ...stats,
      discordGatewayConnected: false,
      discordGatewayState: "Faulted",
      discordGatewayDisconnectReason: "token-unauthorized",
      discordGatewayLastError: "401 Unauthorized",
      discordGatewayReconnectAttempts: 2,
    });
    const { default: WelcomePage } = await import("./WelcomePage");

    renderWithProviders(createElement(WelcomePage));

    const card = await screen.findByTestId("stat-discord-gateway");
    expect(card).toHaveTextContent("Ошибка");
    expect(card).toHaveTextContent("Причина: токен Discord отклонён");
    expect(card).toHaveTextContent("Ошибка: 401 Unauthorized");
    expect(card).toHaveTextContent("Попыток переподключения: 2");
  });

  it("показывает отключённый Discord Gateway по старому флагу без состояния", async () => {
    vi.mocked(loadServerStats).mockResolvedValue({
      ...stats,
      discordGatewayConnected: false,
    });
    const { default: WelcomePage } = await import("./WelcomePage");

    renderWithProviders(createElement(WelcomePage));

    const card = await screen.findByTestId("stat-discord-gateway");
    expect(card).toHaveTextContent("Отключено");
    expect(card).toHaveTextContent("Нет соединения с Discord");
  });

  it("делает карточку Discord Gateway ссылкой на /discord", async () => {
    vi.mocked(loadServerStats).mockResolvedValue({
      ...stats,
      discordGatewayState: "Connected",
      discordHealthCheckConfigured: true,
      discordHealthCheckState: "Succeeded",
      discordHealthCheckLastLatencyMs: 55,
    });
    const { default: WelcomePage } = await import("./WelcomePage");

    renderWithProviders(createElement(WelcomePage));

    const link = await screen.findByRole("link", {
      name: /Discord Gateway: Подключено/,
    });
    expect(link).toHaveAttribute("href", "/discord");
    expect(link).toContainElement(screen.getByTestId("stat-discord-gateway"));
    expect(link).toHaveTextContent("Проба: OK");
    expect(link).toHaveTextContent("RTT 55 мс");
  });

  it("показывает ошибку пробы Discord кратко и с обрезкой", async () => {
    vi.mocked(loadServerStats).mockResolvedValue({
      ...stats,
      discordHealthCheckConfigured: true,
      discordHealthCheckState: "Failed",
      discordHealthCheckLastError: `Техканал недоступен: ${"x".repeat(120)}`,
    });
    const { default: WelcomePage } = await import("./WelcomePage");

    renderWithProviders(createElement(WelcomePage));

    const card = await screen.findByTestId("stat-discord-gateway");
    expect(card).toHaveTextContent("Проба: ошибка: Техканал недоступен");
    expect(card).toHaveTextContent("…");
    expect(card).not.toHaveTextContent("x".repeat(100));
  });

  it("показывает ненастроенную, выключенную и идущую пробу Discord", async () => {
    const { default: WelcomePage } = await import("./WelcomePage");

    vi.mocked(loadServerStats).mockResolvedValue({
      ...stats,
      discordHealthCheckConfigured: false,
      discordHealthCheckState: "Disabled",
    });
    const manual = renderWithProviders(createElement(WelcomePage));
    expect(await screen.findByTestId("stat-discord-gateway")).toHaveTextContent(
      "Проба: не настроена"
    );
    manual.unmount();

    vi.mocked(loadServerStats).mockResolvedValue({
      ...stats,
      discordHealthCheckConfigured: true,
      discordHealthCheckState: "Checking",
    });
    const checking = renderWithProviders(createElement(WelcomePage));
    expect(await screen.findByTestId("stat-discord-gateway")).toHaveTextContent(
      "Проба: проверка идёт"
    );
    checking.unmount();

    vi.mocked(loadServerStats).mockResolvedValue({
      ...stats,
      discordHealthCheckConfigured: true,
      discordHealthCheckState: "Idle",
    });
    renderWithProviders(createElement(WelcomePage));
    expect(await screen.findByTestId("stat-discord-gateway")).toHaveTextContent(
      "Проба: ожидает подключения"
    );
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
