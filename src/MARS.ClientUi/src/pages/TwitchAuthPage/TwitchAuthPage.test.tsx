/* eslint-disable unicorn/filename-case, unicorn/no-null -- имя файла повторяет компонент; поля статуса типизированы null */
import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

/**
 * Состояние подключения Twitch опрашивается раз в 3 секунды. В тесте
 * проверяется отрисовка ответа и действия пользователя; интервал не
 * прокручивается, поэтому сеть не нужна.
 */
const api = vi.hoisted(() => ({
  status: vi.fn(),
  reconnect: vi.fn(),
  authorizeUrl: vi.fn(),
}));

vi.mock("@/shared/api/http-clients/TwitchAuth", () => ({
  TwitchAuth: class {
    twitchAuthStatusList = api.status;
    twitchAuthReconnectCreate = api.reconnect;
    twitchAuthAuthorizeUrlList = api.authorizeUrl;
  },
}));

import TwitchAuthPage from "./TwitchAuthPage";

const connectedStatus = {
  isChatConnected: true,
  isEventSubConnected: false,
  joinedChannels: "mychannel",
  lastConnectedAt: "2026-01-02T10:00:00.000Z",
  lastDisconnectedAt: null,
  lastDisconnectReason: "Сокет закрыт",
  reconnectAttempts: 2,
  isReconnecting: true,
  hasToken: true,
  tokenWhenCreated: "2026-01-01T10:00:00.000Z",
  tokenExpiresIn: "59 дней",
  isTokenExpired: false,
};

const renderPage = () =>
  render(
    <Providers>
      <TwitchAuthPage />
    </Providers>
  );

describe("TwitchAuthPage", () => {
  beforeEach(() => {
    api.status.mockReset();
    api.status.mockResolvedValue({ data: { result: connectedStatus } });
    api.reconnect.mockReset();
    api.reconnect.mockResolvedValue({
      data: { success: true, message: "Переподключение запущено" },
    });
    api.authorizeUrl.mockReset();
    api.authorizeUrl.mockResolvedValue({
      data: { result: "https://id.twitch.tv/oauth2/authorize?x=1" },
    });
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("показывает спиннер до первого ответа и затем состояние подключения", async () => {
    renderPage();

    expect(
      screen.getByRole("heading", { name: "Twitch", level: 1 })
    ).toBeTruthy();
    expect(screen.getByTestId("twitch-auth-loading")).toBeTruthy();

    expect(
      await screen.findByTestId("twitch-chat-connected-tag")
    ).toHaveTextContent("Подключён");
    expect(
      screen.getByTestId("twitch-eventsub-connected-tag")
    ).toHaveTextContent("Отключён");
    expect(screen.getByTestId("twitch-joined-channels")).toHaveTextContent(
      "mychannel"
    );
    expect(screen.getByTestId("twitch-disconnect-reason")).toHaveTextContent(
      "Сокет закрыт"
    );
    expect(screen.getByTestId("twitch-reconnect-attempts")).toHaveTextContent(
      "2"
    );
    expect(screen.getByTestId("twitch-reconnecting-tag")).toHaveTextContent(
      "Переподключение"
    );
    expect(api.status).toHaveBeenCalled();
  });

  it("отражает состояние токена", async () => {
    renderPage();

    expect(await screen.findByTestId("twitch-token-has-tag")).toHaveTextContent(
      "Получен"
    );
    expect(screen.getByTestId("twitch-token-expires")).toHaveTextContent(
      "59 дней"
    );
    expect(screen.getByTestId("twitch-token-expired-tag")).toHaveTextContent(
      "Действителен"
    );
  });

  it("переподключает и повторно запрашивает статус", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByTestId("twitch-chat-connected-tag");

    const callsBefore = api.status.mock.calls.length;
    await user.click(screen.getByRole("button", { name: "Переподключить" }));

    await waitFor(() => {
      expect(api.reconnect).toHaveBeenCalledTimes(1);
    });
    await waitFor(() => {
      expect(api.status.mock.calls.length).toBeGreaterThan(callsBefore);
    });
  });

  it("показывает ошибку переподключения", async () => {
    api.reconnect.mockRejectedValue(new Error("Twitch недоступен"));
    const user = userEvent.setup();
    renderPage();
    await screen.findByTestId("twitch-chat-connected-tag");

    await user.click(screen.getByRole("button", { name: "Переподключить" }));

    // Текст ошибки виден и в тосте, и в Alert страницы.
    const alerts = await screen.findAllByRole("alert");
    expect(
      alerts.some(alert => alert.textContent?.includes("Twitch недоступен"))
    ).toBe(true);
    expect(screen.getAllByText("Twitch недоступен").length).toBeGreaterThan(1);
    expect(screen.getByText("Управление")).toBeTruthy();
  });

  it("открывает окно авторизации по URL из API", async () => {
    const open = vi.spyOn(globalThis, "open").mockImplementation(() => null);
    const user = userEvent.setup();
    renderPage();
    await screen.findByTestId("twitch-chat-connected-tag");

    await user.click(screen.getByRole("button", { name: "Авторизовать" }));

    await waitFor(() => {
      expect(open).toHaveBeenCalledWith(
        "https://id.twitch.tv/oauth2/authorize?x=1",
        "_blank",
        "noopener,noreferrer"
      );
    });
  });

  it("показывает ошибку, если URL авторизации не пришёл", async () => {
    api.authorizeUrl.mockResolvedValue({ data: { result: undefined } });
    const user = userEvent.setup();
    renderPage();
    await screen.findByTestId("twitch-chat-connected-tag");

    await user.click(screen.getByRole("button", { name: "Авторизовать" }));

    const alerts = await screen.findAllByRole("alert");
    expect(
      alerts.some(alert =>
        alert.textContent?.includes("Не удалось получить URL авторизации")
      )
    ).toBe(true);
    expect(
      screen.getAllByText("Не удалось получить URL авторизации").length
    ).toBeGreaterThan(1);
  });
});
