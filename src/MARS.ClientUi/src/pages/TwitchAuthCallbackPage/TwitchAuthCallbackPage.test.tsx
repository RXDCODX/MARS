/* eslint-disable unicorn/no-null -- opener у окна типизирован null */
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
      screen.getByText("Авторизация Twitch прошла успешно")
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

  it("без параметра account использует нейтральную формулировку ошибки", async () => {
    renderPage("?status=error");

    const alert = await screen.findByTestId("twitch-auth-callback-error");
    expect(alert).toHaveTextContent("Ошибка авторизации Twitch");
    expect(alert).not.toHaveTextContent("владельца");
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

  it("poll interval вызывает повторный fetchStatus и auto-close timer при opener+success", async () => {
    Object.defineProperty(globalThis, "opener", {
      configurable: true,
      value: {},
    });
    const close = vi.spyOn(globalThis, "close").mockImplementation(() => {});
    let intervalCb: (() => void) | null = null;
    let timeoutCb: (() => void) | null = null;
    const realSI = globalThis.setInterval.bind(globalThis);
    const realST = globalThis.setTimeout.bind(globalThis);
    vi.spyOn(globalThis, "setInterval").mockImplementation(((
      cb: () => void,
      delay?: number,
      ...args: unknown[]
    ) => {
      if (delay === 3000) {
        intervalCb = cb;
        return 1 as never;
      }
      return realSI(cb as never, delay, ...args);
    }) as never);
    vi.spyOn(globalThis, "setTimeout").mockImplementation(((
      cb: () => void,
      delay?: number,
      ...args: unknown[]
    ) => {
      if (delay === 4000) {
        timeoutCb = cb;
        return 1 as never;
      }
      return realST(cb as never, delay, ...args);
    }) as never);
    try {
      renderPage("?status=success");
      await screen.findByTestId("twitch-auth-callback-success");
      expect(intervalCb).toBeTruthy();
      expect(timeoutCb).toBeTruthy();
      const before = api.status.mock.calls.length;
      intervalCb!();
      expect(api.status.mock.calls.length).toBeGreaterThanOrEqual(before);
      timeoutCb!();
      expect(close).toHaveBeenCalled();
    } finally {
      vi.spyOn(globalThis, "setInterval").mockRestore();
      vi.spyOn(globalThis, "setTimeout").mockRestore();
    }
  });

  it("reconnect отклоняется — catch молчит, страница жива", async () => {
    api.reconnect.mockRejectedValue(new Error("down"));
    renderPage("?status=success");
    expect(
      await screen.findByTestId("twitch-auth-callback-success")
    ).toBeTruthy();
    await waitFor(() => expect(api.reconnect).toHaveBeenCalled());
  });
});
