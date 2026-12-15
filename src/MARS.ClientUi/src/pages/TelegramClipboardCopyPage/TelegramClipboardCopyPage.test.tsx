import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router-dom";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

/**
 * Страница копирования изображений Telegram. Сетевой клиент и `fetch` за
 * файлами мокаются: тест проверяет разметку и действия, а не загрузку по HTTP.
 */
const detail = vi.hoisted(() => vi.fn());

vi.mock("@/shared/api/http-clients/TelegramClipboardCopy", () => ({
  TelegramClipboardCopy: class {
    telegramClipboardCopyDetail = detail;
  },
}));

import TelegramClipboardCopyPage from "./TelegramClipboardCopyPage";

const renderPage = (search = "") =>
  render(
    <Providers>
      <MemoryRouter initialEntries={[`/telegram-copy${search}`]}>
        <TelegramClipboardCopyPage />
      </MemoryRouter>
    </Providers>
  );

const okResponse = (result: string[]) => ({
  data: { success: true, result },
});

describe("TelegramClipboardCopyPage", () => {
  beforeEach(() => {
    detail.mockReset();
    detail.mockResolvedValue(okResponse([]));

    Object.defineProperties(URL, {
      createObjectURL: {
        configurable: true,
        value: vi.fn(() => "blob:preview-1"),
      },
      revokeObjectURL: { configurable: true, value: vi.fn() },
    });
    vi.stubGlobal(
      "fetch",
      vi.fn(async () => ({
        ok: true,
        blob: async () => new Blob(["image"], { type: "image/png" }),
      }))
    );
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it("без id показывает пустую страницу и отключённые действия", async () => {
    renderPage();

    expect(
      screen.getByRole("heading", { name: "Telegram Copy", level: 1 })
    ).toBeTruthy();
    expect(await screen.findByText("Изображения не найдены.")).toBeTruthy();
    expect(
      screen.getByRole("button", { name: "Скопировать все" })
    ).toBeDisabled();
    expect(
      screen.getByRole("button", { name: "Скопировать ссылки" })
    ).toBeDisabled();
  });

  it("показывает загруженные изображения и их ссылки", async () => {
    detail.mockResolvedValue(okResponse(["/telegram-copy/req-1/a.png"]));

    renderPage("?id=req-1");

    expect(
      await screen.findByAltText("/telegram-copy/req-1/a.png")
    ).toBeTruthy();
    expect(screen.getByText("/telegram-copy/req-1/a.png")).toBeTruthy();
    expect(screen.getByText("Получено файлов: 1")).toBeTruthy();
    expect(
      screen.getByRole("button", { name: "Скопировать все" })
    ).toBeEnabled();
    expect(detail).toHaveBeenCalledWith("req-1");
    expect(URL.createObjectURL).toHaveBeenCalled();
  });

  it("показывает ошибку загрузки списка файлов", async () => {
    detail.mockRejectedValue(new Error("Gateway недоступен"));

    renderPage("?id=req-2");

    expect(await screen.findByText("Не удалось загрузить файлы")).toBeTruthy();
    expect(screen.getByText("Gateway недоступен")).toBeTruthy();
  });

  it("копирует абсолютные ссылки в буфер обмена", async () => {
    detail.mockResolvedValue(okResponse(["/telegram-copy/req-3/a.png"]));
    // userEvent.setup() подменяет navigator.clipboard своим стендом, поэтому
    // собственный мок ставится уже после setup.
    const user = userEvent.setup();
    const writeText = vi.fn(async () => {});
    Object.defineProperty(navigator, "clipboard", {
      configurable: true,
      value: { writeText, write: vi.fn() },
    });

    renderPage("?id=req-3");
    await screen.findByAltText("/telegram-copy/req-3/a.png");

    await user.click(
      screen.getByRole("button", { name: "Скопировать ссылки" })
    );

    await waitFor(() => {
      expect(writeText).toHaveBeenCalledWith(
        new URL("/telegram-copy/req-3/a.png", location.href).href
      );
    });
  });

  it("перезапрашивает список по кнопке «Обновить»", async () => {
    const user = userEvent.setup();
    renderPage("?id=req-4");
    await screen.findByText("Изображения не найдены.");

    const callsBefore = detail.mock.calls.length;
    await user.click(screen.getByRole("button", { name: "Обновить" }));

    await waitFor(() => {
      expect(detail.mock.calls.length).toBeGreaterThan(callsBefore);
    });
  });

  it("файл не загрузился — ошибка загрузки списка", async () => {
    detail.mockResolvedValue(okResponse(["/telegram-copy/req-5/a.png"]));
    vi.stubGlobal(
      "fetch",
      vi.fn(async () => ({ ok: false, blob: async () => new Blob([]) }))
    );

    renderPage("?id=req-5");

    expect(await screen.findByText("Не удалось загрузить файлы")).toBeTruthy();
    expect(
      screen.getByText("Не удалось загрузить файл: /telegram-copy/req-5/a.png")
    ).toBeTruthy();
  });

  it("копирует изображения в буфер и шлёт complete", async () => {
    detail.mockResolvedValue(okResponse(["/telegram-copy/req-6/a.png"]));
    const user = userEvent.setup();
    vi.stubGlobal(
      "ClipboardItem",
      class ClipboardItemStub {
        constructor(public data: Record<string, Blob>) {}
      }
    );
    const write = vi.fn(async () => {});
    Object.defineProperty(navigator, "clipboard", {
      configurable: true,
      value: { write, writeText: vi.fn() },
    });

    renderPage("?id=req-6");
    await screen.findByAltText("/telegram-copy/req-6/a.png");

    await user.click(screen.getByRole("button", { name: "Скопировать все" }));

    await waitFor(() => expect(write).toHaveBeenCalled());
    expect(
      await screen.findByText("Скопировано изображений: 1 из 1")
    ).toBeTruthy();
    expect(vi.mocked(fetch)).toHaveBeenCalledWith(
      "/api/TelegramClipboardCopy/complete/req-6",
      { method: "POST" }
    );
  });

  it("частичный отказ записи считает успешные", async () => {
    detail.mockResolvedValue(
      okResponse(["/telegram-copy/req-7/a.png", "/telegram-copy/req-7/b.png"])
    );
    const user = userEvent.setup();
    vi.stubGlobal(
      "ClipboardItem",
      class ClipboardItemStub {
        constructor(public data: Record<string, Blob>) {}
      }
    );
    const write = vi
      .fn()
      .mockRejectedValueOnce(new Error("no"))
      .mockResolvedValue(undefined);
    Object.defineProperty(navigator, "clipboard", {
      configurable: true,
      value: { write, writeText: vi.fn() },
    });
    vi.spyOn(console, "warn").mockImplementation(() => {});

    renderPage("?id=req-7");
    await screen.findByAltText("/telegram-copy/req-7/a.png");

    await user.click(screen.getByRole("button", { name: "Скопировать все" }));

    expect(
      await screen.findByText("Скопировано изображений: 1 из 2")
    ).toBeTruthy();
  });

  it("без поддержки буфера показывает ошибку копирования", async () => {
    detail.mockResolvedValue(okResponse(["/telegram-copy/req-8/a.png"]));
    const user = userEvent.setup();
    Object.defineProperty(navigator, "clipboard", {
      configurable: true,
      value: undefined,
    });

    renderPage("?id=req-8");
    await screen.findByAltText("/telegram-copy/req-8/a.png");

    await user.click(screen.getByRole("button", { name: "Скопировать все" }));

    expect(
      await screen.findByText(/Браузер не поддерживает запись изображений/)
    ).toBeTruthy();
  });

  it("ошибка записи ссылок показывает тост с причиной", async () => {
    detail.mockResolvedValue(okResponse(["/telegram-copy/req-9/a.png"]));
    const user = userEvent.setup();
    Object.defineProperty(navigator, "clipboard", {
      configurable: true,
      value: {
        writeText: vi.fn().mockRejectedValue(new Error("denied")),
        write: vi.fn(),
      },
    });

    renderPage("?id=req-9");
    await screen.findByAltText("/telegram-copy/req-9/a.png");

    await user.click(
      screen.getByRole("button", { name: "Скопировать ссылки" })
    );

    expect(
      await screen.findByText(/Не удалось скопировать ссылки: denied/)
    ).toBeTruthy();
  });
});
