/* eslint-disable unicorn/filename-case -- имя файла повторяет PascalCase-компонент */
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
});
