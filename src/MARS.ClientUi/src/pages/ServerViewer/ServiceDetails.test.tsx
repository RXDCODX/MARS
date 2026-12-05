import { render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

const axiosMock = vi.hoisted(() => ({
  get: vi.fn(),
  post: vi.fn(),
}));

vi.mock("axios", () => ({ default: axiosMock }));

const store = vi.hoisted(() => ({
  selectedService: "MARS.Test",
  services: [
    {
      name: "MARS.Test",
      displayName: "Тестовый сервис",
      description: "Сервис для теста",
      status: "Running",
      isEnabled: true,
      startTime: null,
      lastActivity: null,
    },
  ],
  setSelectedService: vi.fn(),
  fetchServices: vi.fn().mockResolvedValue(undefined),
}));

vi.mock("@/shared/stores/serviceStore", () => ({
  useServiceStore: () => store,
}));

import ServiceDetails from "./ServiceDetails";

const renderDetails = () =>
  render(
    <Providers>
      <MemoryRouter>
        <ServiceDetails onClose={vi.fn()} />
      </MemoryRouter>
    </Providers>
  );

describe("ServiceDetails", () => {
  beforeEach(() => {
    axiosMock.get.mockImplementation(async (url: string) => {
      if (url.includes("/commands")) {
        return { data: [{ name: "restart", description: "Перезапуск" }] };
      }
      if (url.includes("/configuration")) {
        return { data: { enabled: true } };
      }
      return { data: { success: true, message: "", data: [] } };
    });
    axiosMock.post.mockResolvedValue({
      data: { success: true, message: "ok" },
    });
  });

  it("renders the service heading once details are loaded", async () => {
    renderDetails();

    expect(
      await screen.findByRole("heading", {
        name: "Тестовый сервис",
        level: 2,
      })
    ).toBeTruthy();

    expect(screen.getByText("Сервис для теста")).toBeTruthy();
    expect(screen.getByRole("button", { name: "✕ Закрыть" })).toBeTruthy();
  });

  it("renders commands and configuration from the service endpoints", async () => {
    renderDetails();

    expect(await screen.findByText("restart")).toBeTruthy();
    expect(screen.getByText("Перезапуск")).toBeTruthy();
    expect(screen.getByText("enabled:")).toBeTruthy();
    expect(screen.getByText("true")).toBeTruthy();
  });
});
