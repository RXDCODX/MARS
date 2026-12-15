/* eslint-disable unicorn/no-null -- errorMessage в контракте — null */
import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

/**
 * Страница WTelegram опрашивает статус через `useAsyncResource`. Мокается
 * только клиент, хуки и состояния остаются настоящими.
 */
const api = vi.hoisted(() => ({
  status: vi.fn(),
  relogin: vi.fn(),
  submitCode: vi.fn(),
}));

vi.mock("@/shared/api/http-clients/WTelegram", () => ({
  WTelegram: class {
    wTelegramStatusList = api.status;
    wTelegramReloginCreate = api.relogin;
    wTelegramVerificationCodeCreate = api.submitCode;
  },
}));

import WTelegramPage from "./WTelegramPage";

const authenticatedStatus = {
  isAuthenticated: true,
  userId: 42,
  username: "mars_bot",
  phone: "+7 900 000-00-00",
  isAwaitingCode: false,
  errorMessage: null,
};

const renderPage = () =>
  render(
    <Providers>
      <WTelegramPage />
    </Providers>
  );

describe("WTelegramPage", () => {
  beforeEach(() => {
    api.status.mockReset();
    api.status.mockResolvedValue({ data: authenticatedStatus });
    api.relogin.mockReset();
    api.relogin.mockResolvedValue({
      data: { success: true, message: "Переавторизация запущена" },
    });
    api.submitCode.mockReset();
    api.submitCode.mockResolvedValue({
      data: { success: true, message: "Код принят" },
    });
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("показывает загрузку и затем авторизованный статус", async () => {
    renderPage();

    expect(
      screen.getByRole("heading", { name: "Telegram клиент", level: 1 })
    ).toBeTruthy();
    expect(screen.getByTestId("wtelegram-loading")).toBeTruthy();

    expect(await screen.findByTestId("wtelegram-auth-tag")).toHaveTextContent(
      "Да"
    );
    expect(screen.getByTestId("wtelegram-user-id")).toHaveTextContent("42");
    expect(screen.getByTestId("wtelegram-username")).toHaveTextContent(
      "@mars_bot"
    );
    expect(screen.getByTestId("wtelegram-phone")).toHaveTextContent(
      "+7 900 000-00-00"
    );
    // Код запрашивается только когда клиент его ждёт.
    expect(screen.queryByTestId("wtelegram-code-card")).toBeNull();
  });

  it("показывает ошибку статуса и повторяет запрос", async () => {
    api.status.mockRejectedValueOnce(new Error("WTelegram офлайн"));
    const user = userEvent.setup();

    renderPage();

    expect(await screen.findByText("Не удалось получить статус")).toBeTruthy();
    expect(screen.getByText("WTelegram офлайн")).toBeTruthy();

    api.status.mockResolvedValue({ data: authenticatedStatus });
    await user.click(screen.getByRole("button", { name: "Повторить" }));

    expect(await screen.findByTestId("wtelegram-auth-tag")).toBeTruthy();
  });

  it("показывает форму кода и отправляет введённый код", async () => {
    api.status.mockResolvedValue({
      data: {
        isAuthenticated: false,
        isAwaitingCode: true,
        errorMessage: null,
      },
    });
    const user = userEvent.setup();

    renderPage();

    const input = await screen.findByTestId("input-verification-code");
    const submit = screen.getByRole("button", { name: "Отправить" });
    expect(submit).toBeDisabled();

    await user.type(input, "  12345  ");
    expect(submit).toBeEnabled();
    await user.click(submit);

    await waitFor(() => {
      expect(api.submitCode).toHaveBeenCalledWith({ code: "12345" });
    });
    await waitFor(() => {
      expect(input).toHaveValue("");
    });
  });

  it("не отправляет пустой код", async () => {
    api.status.mockResolvedValue({
      data: {
        isAuthenticated: false,
        isAwaitingCode: true,
        errorMessage: null,
      },
    });
    const user = userEvent.setup();

    renderPage();

    await screen.findByTestId("input-verification-code");
    expect(screen.getByRole("button", { name: "Отправить" })).toBeDisabled();
    await user.click(screen.getByRole("button", { name: "Отправить" }));

    expect(api.submitCode).not.toHaveBeenCalled();
  });

  it("запускает переавторизацию", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByTestId("wtelegram-auth-tag");

    await user.click(screen.getByRole("button", { name: "Переавторизация" }));

    await waitFor(() => {
      expect(api.relogin).toHaveBeenCalledTimes(1);
    });
  });

  it("показывает ошибку отправки кода", async () => {
    api.status.mockResolvedValue({
      data: {
        isAuthenticated: false,
        isAwaitingCode: true,
        errorMessage: null,
      },
    });
    api.submitCode.mockRejectedValue(new Error("Код устарел"));
    const user = userEvent.setup();

    renderPage();

    const input = await screen.findByTestId("input-verification-code");
    await user.type(input, "999");
    await user.click(screen.getByRole("button", { name: "Отправить" }));

    const alerts = await screen.findAllByRole("alert");
    expect(
      alerts.some(alert => alert.textContent?.includes("Код устарел"))
    ).toBe(true);
    expect(screen.getAllByText("Код устарел").length).toBeGreaterThan(1);
  });

  it("poll interval обновляет pollTick и перезапрашивает статус", async () => {
    let intervalCb: (() => void) | null = null;
    const realSI = globalThis.setInterval.bind(globalThis);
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
    try {
      renderPage();
      await screen.findByTestId("wtelegram-auth-tag");
      expect(intervalCb).toBeTruthy();
      const before = api.status.mock.calls.length;
      intervalCb!();
      await waitFor(() => {
        expect(api.status.mock.calls.length).toBeGreaterThan(before);
      });
    } finally {
      vi.restoreAllMocks();
    }
  });

  it("ошибка переавторизации показывает alert и закрывается onClose", async () => {
    api.relogin.mockRejectedValue(new Error("rel fail"));
    const user = userEvent.setup();
    renderPage();
    await screen.findByTestId("wtelegram-auth-tag");
    await user.click(screen.getByRole("button", { name: "Переавторизация" }));
    const alertEl = await screen.findByTestId("wtelegram-error-alert");
    expect(alertEl).toHaveTextContent("rel fail");
    const closeBtn = alertEl.querySelector("button");
    if (closeBtn) await user.click(closeBtn);
    await waitFor(() =>
      expect(screen.queryByTestId("wtelegram-error-alert")).toBeNull()
    );
  });
});
