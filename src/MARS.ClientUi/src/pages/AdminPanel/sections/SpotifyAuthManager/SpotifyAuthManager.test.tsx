import { act, fireEvent, screen, waitFor } from "@testing-library/react";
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

  it("повторная проверка статуса по кнопке «Повторить» поднимает форму", async () => {
    mocks.status
      .mockResolvedValueOnce({
        data: { success: false, message: "сервис недоступен" },
      })
      .mockResolvedValue(
        statusResponse({ isLinked: false, hasClientCredentials: false })
      );
    renderWithProviders(<SpotifyAuthManager />);

    fireEvent.click(await screen.findByText("Повторить"));

    expect(await screen.findByText("🎵 Spotify для SoundRequest")).toBeTruthy();
  });

  async function flushPromises() {
    for (let index = 0; index < 10; index += 1) {
      await act(async () => {
        await Promise.resolve();
      });
    }
  }

  it("стартует авторизацию: открывает authUrl и по таймеру перепроверяет статус", async () => {
    const openMock = vi.fn();
    vi.stubGlobal("open", openMock);
    mocks.start.mockResolvedValue({
      data: {
        success: true,
        data: { authUrl: "https://example.test/spotify-auth" },
      },
    });
    renderWithProviders(<SpotifyAuthManager />);
    await screen.findByText("🎵 Spotify для SoundRequest");

    fireEvent.change(screen.getByPlaceholderText("Введите Client ID"), {
      target: { value: " client-1 " },
    });
    fireEvent.change(screen.getByPlaceholderText("Введите Client Secret"), {
      target: { value: " secret-1 " },
    });

    const statusCallsBefore = mocks.status.mock.calls.length;
    vi.useFakeTimers();
    try {
      await act(async () => {
        fireEvent.click(
          screen.getByRole("button", { name: "Подключить Spotify" })
        );
        await Promise.resolve();
      });
      await flushPromises();

      expect(mocks.start).toHaveBeenCalledWith({
        clientId: "client-1",
        clientSecret: "secret-1",
        redirectUri: expect.stringContaining("/api/SpotifyAuth/callback"),
      });
      expect(openMock).toHaveBeenCalledWith(
        "https://example.test/spotify-auth",
        "_blank"
      );

      // Второй успешный старт снимает предыдущий refresh-таймер (ветка
      // clearTimeout перед повторной установкой) и ставит новый.
      await act(async () => {
        fireEvent.click(
          screen.getByRole("button", { name: "Подключить Spotify" })
        );
        await Promise.resolve();
      });
      await flushPromises();
      expect(openMock).toHaveBeenCalledTimes(2);

      await act(async () => {
        vi.advanceTimersByTime(2000);
      });
      await flushPromises();
      expect(mocks.status.mock.calls.length).toBeGreaterThan(statusCallsBefore);
    } finally {
      vi.useRealTimers();
      vi.unstubAllGlobals();
    }
  });

  it("отменяет таймер перепроверки статуса при размонтировании", async () => {
    const openMock = vi.fn();
    vi.stubGlobal("open", openMock);
    mocks.start.mockResolvedValue({
      data: {
        success: true,
        data: { authUrl: "https://example.test/spotify-auth" },
      },
    });
    const view = renderWithProviders(<SpotifyAuthManager />);
    await screen.findByText("🎵 Spotify для SoundRequest");
    fireEvent.change(screen.getByPlaceholderText("Введите Client ID"), {
      target: { value: "client-1" },
    });
    fireEvent.change(screen.getByPlaceholderText("Введите Client Secret"), {
      target: { value: "secret-1" },
    });

    vi.useFakeTimers();
    try {
      await act(async () => {
        fireEvent.click(
          screen.getByRole("button", { name: "Подключить Spotify" })
        );
        await Promise.resolve();
      });
      await flushPromises();
      expect(openMock).toHaveBeenCalled();

      const statusCallsBefore = mocks.status.mock.calls.length;
      view.unmount();
      await act(async () => {
        vi.advanceTimersByTime(2000);
      });
      await flushPromises();
      expect(mocks.status.mock.calls.length).toBe(statusCallsBefore);
    } finally {
      vi.useRealTimers();
      vi.unstubAllGlobals();
    }
  });

  it("не стартует авторизацию с маскированными сохранёнными учётными данными", async () => {
    mocks.status.mockResolvedValue(
      statusResponse({ isLinked: false, hasClientCredentials: true })
    );
    renderWithProviders(<SpotifyAuthManager />);
    await screen.findByText("🎵 Spotify для SoundRequest");

    fireEvent.click(screen.getByRole("button", { name: "Подключить Spotify" }));

    expect(mocks.start).not.toHaveBeenCalled();
  });

  it("показывает отказ старта авторизации и не открывает окно", async () => {
    const openMock = vi.fn();
    vi.stubGlobal("open", openMock);
    mocks.start.mockResolvedValue({
      data: { success: false, message: "bad creds" },
    });
    renderWithProviders(<SpotifyAuthManager />);
    await screen.findByText("🎵 Spotify для SoundRequest");
    fireEvent.change(screen.getByPlaceholderText("Введите Client ID"), {
      target: { value: "client-1" },
    });
    fireEvent.change(screen.getByPlaceholderText("Введите Client Secret"), {
      target: { value: "secret-1" },
    });

    fireEvent.click(screen.getByRole("button", { name: "Подключить Spotify" }));

    await waitFor(() => expect(mocks.start).toHaveBeenCalled());
    expect(openMock).not.toHaveBeenCalled();
    vi.unstubAllGlobals();
  });

  it("ловит исключение старта авторизации и не открывает окно", async () => {
    const openMock = vi.fn();
    vi.stubGlobal("open", openMock);
    mocks.start.mockRejectedValue(new Error("network"));
    renderWithProviders(<SpotifyAuthManager />);
    await screen.findByText("🎵 Spotify для SoundRequest");
    fireEvent.change(screen.getByPlaceholderText("Введите Client ID"), {
      target: { value: "client-1" },
    });
    fireEvent.change(screen.getByPlaceholderText("Введите Client Secret"), {
      target: { value: "secret-1" },
    });

    fireEvent.click(screen.getByRole("button", { name: "Подключить Spotify" }));

    await waitFor(() => expect(mocks.start).toHaveBeenCalled());
    expect(openMock).not.toHaveBeenCalled();
    vi.unstubAllGlobals();
  });

  it("отказ отключения (success=false) оставляет аккаунт подключённым", async () => {
    mocks.status.mockResolvedValue(
      statusResponse({ isLinked: true, hasClientCredentials: true })
    );
    mocks.disconnect.mockResolvedValue({
      data: { success: false, message: "can't disconnect" },
    });
    vi.stubGlobal(
      "confirm",
      vi.fn(() => true)
    );
    renderWithProviders(<SpotifyAuthManager />);

    fireEvent.click(await screen.findByText("Отключить"));

    await waitFor(() => expect(mocks.disconnect).toHaveBeenCalled());
    expect(screen.getByText("Отключить")).toBeTruthy();
    vi.unstubAllGlobals();
  });

  it("исключение отключения не роняет форму", async () => {
    mocks.status.mockResolvedValue(
      statusResponse({ isLinked: true, hasClientCredentials: true })
    );
    mocks.disconnect.mockRejectedValue(new Error("network"));
    vi.stubGlobal(
      "confirm",
      vi.fn(() => true)
    );
    renderWithProviders(<SpotifyAuthManager />);

    fireEvent.click(await screen.findByText("Отключить"));

    await waitFor(() => expect(mocks.disconnect).toHaveBeenCalled());
    expect(screen.getByText("Отключить")).toBeTruthy();
    vi.unstubAllGlobals();
  });

  it("размонтирование во время проверки статуса не падает после resolve", async () => {
    let resolveStatus: (value: unknown) => void = () => {};
    mocks.status.mockReturnValue(
      new Promise(resolve => {
        resolveStatus = resolve as (value: unknown) => void;
      })
    );
    const view = renderWithProviders(<SpotifyAuthManager />);
    expect(
      await screen.findByText("Проверяю статус Spotify...")
    ).toBeTruthy();

    view.unmount();
    resolveStatus(statusResponse({ isLinked: false }));
    await flushPromises();
  });
});
