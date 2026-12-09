import { screen, waitFor } from "@testing-library/react";
import { createElement } from "react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import { activityApi } from "@/shared/api/activity";
import { dashboardApi } from "@/shared/api/dashboard";

import ActivityPage from "./ActivityPage";

vi.mock("react-router-dom", () => ({
  Link: ({ children, to, ...properties }: any) =>
    createElement("a", { href: to, ...properties }, children),
}));

vi.mock("@/shared/api/activity", () => ({
  activityApi: { list: vi.fn(), preview: vi.fn() },
}));

vi.mock("@/shared/api/dashboard", () => ({
  dashboardApi: { overview: vi.fn() },
}));

const activity = {
  occurredAtUtc: "2026-12-09T10:00:00Z",
  level: "Information",
  service: "MARS.Twitch",
  activityType: "message-sent",
  category: "chat",
  outcome: "succeeded",
  actorDisplayName: "Nick",
  message: "отправил сообщение",
  rawMessage: "[MARS.Twitch][Nick] отправил сообщение",
};

describe("ActivityPage", () => {
  beforeEach(() => {
    globalThis.localStorage.clear();
    vi.mocked(activityApi.list).mockResolvedValue([activity]);
    vi.mocked(dashboardApi.overview).mockResolvedValue({
      services: [
        {
          name: "twitch-core",
          displayName: "Twitch Core",
          status: "running",
        },
      ],
      infrastructure: [],
      activeAlerts: 0,
      metricsAvailable: true,
      connections: {},
    });
  });

  it("renders activities with a hidden raw log spoiler", async () => {
    renderWithProviders(createElement(ActivityPage));

    await waitFor(() => {
      expect(screen.getByText("отправил сообщение")).toBeTruthy();
    });

    expect(screen.getByText("Чат")).toBeTruthy();
    expect(screen.getByText("Сообщение отправлено")).toBeTruthy();
    expect(screen.getByText("Сырой лог")).toBeTruthy();
  });

  it("shows the Grafana link and the page test id", async () => {
    renderWithProviders(createElement(ActivityPage));

    expect(screen.getByTestId("page-activity")).toBeTruthy();
    expect(screen.getByText("Открыть в Grafana").getAttribute("href")).toContain(
      "/grafana/d/mars-logs"
    );
  });
});
