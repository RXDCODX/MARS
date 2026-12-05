import { render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

import Dashboard from "./Dashboard";
import { dashboardApi } from "./dashboardApi";

vi.mock("./dashboardApi", () => ({
  dashboardApi: {
    overview: vi.fn(),
    activities: vi.fn(),
    activityStats: vi.fn(),
    metricsHistory: vi.fn(),
  },
}));

const mockedApi = vi.mocked(dashboardApi);

const overview = {
  services: [
    {
      name: "MARS.Test",
      displayName: "Тестовый сервис",
      status: "running",
      cpuPercent: 10,
      memoryBytes: 1_048_576,
      gcHeapBytes: 1024,
      uptimeSeconds: 3661,
    },
  ],
  infrastructure: [{ name: "PostgreSQL", status: "online", latencyMs: 5 }],
  activeAlerts: 0,
  metricsAvailable: true,
  connections: { Twitch: true },
  warnings: [],
};

const stats = {
  total: 1,
  warnings: 0,
  errors: 0,
  byAction: { "command-executed": 1 },
  byService: { "MARS.Test": 1 },
  byPlatform: {},
  timeline: [],
  topActors: [],
};

const activities = [
  {
    occurredAtUtc: "2026-12-06T00:00:00Z",
    level: "Information",
    service: "MARS.Test",
    activityType: "command-executed",
    message: "Команда выполнена",
  },
];

const renderDashboard = () =>
  render(
    <Providers>
      <Dashboard />
    </Providers>
  );

describe("Dashboard", () => {
  beforeEach(() => {
    mockedApi.overview.mockResolvedValue(overview);
    mockedApi.activities.mockResolvedValue(activities);
    mockedApi.activityStats.mockResolvedValue(stats);
    mockedApi.metricsHistory.mockResolvedValue({ points: [] });
  });

  it("shows the loading state before overview data arrives", () => {
    mockedApi.overview.mockReturnValue(new Promise(() => {}));

    renderDashboard();

    expect(screen.getByText("Загрузка мониторинга...")).toBeTruthy();
  });

  it("renders overview metrics and the service row after loading", async () => {
    renderDashboard();

    await waitFor(() => {
      expect(screen.getByText("Тестовый сервис")).toBeTruthy();
    });

    expect(screen.getByText("Сервисы online")).toBeTruthy();
    expect(screen.getAllByText("Инфраструктура").length).toBeGreaterThan(0);
    expect(screen.getAllByText("MARS.Test").length).toBeGreaterThan(0);
    expect(screen.getByText("Работает")).toBeTruthy();
  });

  it("renders business activity rows", async () => {
    renderDashboard();

    await waitFor(() => {
      expect(screen.getByText("Команда выполнена")).toBeTruthy();
    });

    expect(screen.getByText("Выполнение команды")).toBeTruthy();
  });

  it("marks the header as partial data when the overview request fails", async () => {
    mockedApi.overview.mockRejectedValue(new Error("Сервер недоступен"));

    renderDashboard();

    await waitFor(() => {
      expect(screen.getByText("Частичные данные")).toBeTruthy();
    });
    expect(screen.getByText("Сервер недоступен")).toBeTruthy();
  });
});
