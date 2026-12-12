/* eslint-disable unicorn/filename-case, unicorn/no-null -- имя файла повторяет компонент; opener у окна типизирован null */
import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router-dom";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

const api = vi.hoisted(() => ({
  status: vi.fn(),
  reconnect: vi.fn(),
}));

vi.mock("@/shared/api/http-clients/TwitchAuth", () => ({
  TwitchAuth: class {
    twitchAuthStatusList = api.status;
    twitchAuthReconnectCreate = api.reconnect;
  },
}));

import TwitchAuthCallbackPage from "./TwitchAuthCallbackPage";

const renderPage = (search = "") =>
  render(
    <Providers>
      <MemoryRouter initialEntries={[`/twitch-auth/callback${search}`]}>
        <TwitchAuthCallbackPage />
      </MemoryRouter>
    </Providers>
  );

describe("TwitchAuthCallbackPage", () => {
  beforeEach(() => {
    api.status.mockReset();
    api.status.mockResolvedValue({
      data: { result: { hasToken: true, isTokenExpired: false } },
    });
    api.reconnect.mockReset();
    api.reconnect.mockResolvedValue({ data: { success: true } });
    Object.defineProperty(globalThis, "opener", {
      configurable: true,
      value: null,
    });
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("без параметра status сообщает, что результат неизвестен", async () => {
    renderPage();

    expect(
      screen.getByRole("heading", { name: "Авторизация Twitch", level: 1 })
    ).toBeTruthy();
    expect(screen.getByTestId("twitch-auth-callback-unknown")).toBeTruthy();
    expect(
      await screen.findByTestId("twitch-auth-callback-has-token-tag")
    ).toHaveTextContent("Получен");
    expect(api.reconnect).not.toHaveBeenCalled();
  });

  it("показывает сообщение об успешной авторизации и переподключает чат", async () => {
    renderPage("?status=success");

    expect(
      await screen.findByTestId("twitch-auth-callback-success")
    ).toBeTruthy();
    expect(
      screen.getByText(
        "Токен получен. Эту вкладку можно закрыть, статус обновится автоматически."
      )
    ).toBeTruthy();
    await waitFor(() => {
      expect(api.reconnect).toHaveBeenCalledTimes(1);
    });
  });

  it("берёт текст сообщения из параметра message", async () => {
    renderPage("?status=success&message=Готово");

    expect(await screen.findByText("Готово")).toBeTruthy();
  });

  it("показывает ошибку авторизации с текстом от сервиса", async () => {
    renderPage("?status=error&message=Доступ запрещён");

    expect(
      await screen.findByTestId("twitch-auth-callback-error")
    ).toBeTruthy();
    expect(screen.getByText("Доступ запрещён")).toBeTruthy();
  });

  it("показывает истёкший токен отдельной меткой", async () => {
    api.status.mockResolvedValue({
      data: { result: { hasToken: true, isTokenExpired: true } },
    });

    renderPage("?status=error");

    expect(
      await screen.findByTestId("twitch-auth-callback-expired-tag")
    ).toHaveTextContent("Истёк");
  });

  it("показывает кнопку закрытия вкладки, если страницу открыл скрипт", async () => {
    Object.defineProperty(globalThis, "opener", {
      configurable: true,
      value: {},
    });
    const close = vi.spyOn(globalThis, "close").mockImplementation(() => {});
    const user = userEvent.setup();

    renderPage("?status=success");

    const closeButton = await screen.findByRole("button", {
      name: "Закрыть вкладку",
    });
    await user.click(closeButton);

    expect(close).toHaveBeenCalledTimes(1);
  });

  it("ведёт на страницу Twitch Auth ссылкой", async () => {
    renderPage("?status=error");

    const link = screen.getByRole("link", {
      name: "К странице Twitch Auth",
    });

    expect(link).toHaveAttribute("href", "/twitch-auth");
  });
});
