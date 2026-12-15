import { fireEvent, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

const mocks = vi.hoisted(() => ({
  status: vi.fn(),
  start: vi.fn(),
  disconnect: vi.fn(),
}));

vi.mock("@/shared/api/http-clients/SpotifyAuth", () => ({
  SpotifyAuth: vi.fn(function () {
    return {
      spotifyAuthStatusList: mocks.status,
      spotifyAuthStartCreate: mocks.start,
      spotifyAuthDisconnectCreate: mocks.disconnect,
    };
  }),
}));

import SpotifyAuthManager from "./SpotifyAuthManager";

const statusResponse = (data: Record<string, unknown>) => ({
  data: { success: true, data },
});

describe("SpotifyAuthManager", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    mocks.status.mockResolvedValue(
      statusResponse({ isLinked: false, hasClientCredentials: false })
    );
  });

  it("показывает форму при неподключённом статусе", async () => {
    renderWithProviders(<SpotifyAuthManager />);
    expect(await screen.findByText("🎵 Spotify для SoundRequest")).toBeTruthy();
    expect(screen.getByPlaceholderText("Введите Client ID")).toBeTruthy();
  });

  it("показывает ошибку загрузки статуса и кнопку повтора", async () => {
    mocks.status.mockResolvedValue({
      data: { success: false, message: "сервис недоступен" },
    });
    renderWithProviders(<SpotifyAuthManager />);
    await waitFor(() => expect(screen.getByText("Повторить")).toBeTruthy());
  });

  it("показывает подключённый аккаунт и отключает по подтверждению", async () => {
    mocks.status.mockResolvedValue(
      statusResponse({
        isLinked: true,
        hasClientCredentials: true,
        displayName: "Pyro",
        userId: "pyro1",
        product: "premium",
      })
    );
    mocks.disconnect.mockResolvedValue({ data: { success: true } });
    vi.stubGlobal(
      "confirm",
      vi.fn(() => true)
    );
    renderWithProviders(<SpotifyAuthManager />);
    const button = await screen.findByText("Отключить");
    fireEvent.click(button);
    await waitFor(() => expect(mocks.disconnect).toHaveBeenCalled());
  });

  it("не отключает при отмене подтверждения", async () => {
    mocks.status.mockResolvedValue(
      statusResponse({ isLinked: true, hasClientCredentials: true })
    );
    vi.stubGlobal(
      "confirm",
      vi.fn(() => false)
    );
    renderWithProviders(<SpotifyAuthManager />);
    fireEvent.click(await screen.findByText("Отключить"));
    expect(mocks.disconnect).not.toHaveBeenCalled();
  });
});
