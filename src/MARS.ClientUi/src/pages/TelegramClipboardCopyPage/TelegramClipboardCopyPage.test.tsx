import { act, render, screen, waitFor } from "@testing-library/react";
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

const deferred = <T,>() => {
  let resolve!: (value: T) => void;
  const promise = new Promise<T>(resolvePromise => {
    resolve = resolvePromise;
  });
  return { promise, resolve };
};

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

  it("abort после ответа detail, но до чтения списка: превью не создаются", async () => {
    const pending = deferred<ReturnType<typeof okResponse>>();
    detail.mockReturnValue(pending.promise);

    const { unmount } = renderPage("?id=req-abort-1");
    await waitFor(() => expect(detail).toHaveBeenCalled());
    unmount();

    await act(async () => {
      pending.resolve(okResponse(["/telegram-copy/req-abort-1/a.png"]));
      await pending.promise;
      await Promise.resolve();
    });

    expect(URL.createObjectURL).not.toHaveBeenCalled();
  });

  it("abort во время загрузки файлов: object URL отзываются сразу после Promise.all", async () => {
    detail.mockResolvedValue(okResponse(["/telegram-copy/req-abort-2/a.png"]));
    const pendingFetch = deferred<{
      ok: boolean;
      blob: () => Promise<Blob>;
    }>();
    vi.stubGlobal(
      "fetch",
      vi.fn(() => pendingFetch.promise)
    );

    const { unmount } = renderPage("?id=req-abort-2");
    await waitFor(() => expect(vi.mocked(fetch)).toHaveBeenCalled());
    unmount();

    await act(async () => {
      pendingFetch.resolve({
        ok: true,
        blob: async () => new Blob(["image"], { type: "image/png" }),
      });
      await pendingFetch.promise;
      await Promise.resolve();
      await Promise.resolve();
    });

    await waitFor(() =>
      expect(URL.revokeObjectURL).toHaveBeenCalledWith("blob:preview-1")
    );
  });

  it("ответ не ok: пустой список без изображений", async () => {
    detail.mockResolvedValue({
      data: { success: false, errorMessage: "Файлы истекли" },
    });

    renderPage("?id=req-expired");

    expect(await screen.findByText("Изображения не найдены.")).toBeTruthy();
    expect(vi.mocked(fetch)).not.toHaveBeenCalled();
  });

  it("обновление списка отзывает object URL предыдущих элементов", async () => {
    const user = userEvent.setup();
    detail.mockResolvedValue(okResponse(["/telegram-copy/req-reload/b.png"]));
    detail.mockResolvedValueOnce(
      okResponse(["/telegram-copy/req-reload/a.png"])
    );

    renderPage("?id=req-reload");
    await screen.findByAltText("/telegram-copy/req-reload/a.png");
    vi.mocked(URL.revokeObjectURL).mockClear();

    await user.click(screen.getByRole("button", { name: "Обновить" }));
    await screen.findByAltText("/telegram-copy/req-reload/b.png");

    expect(URL.revokeObjectURL).toHaveBeenCalledWith("blob:preview-1");
  });

  // Guard-ветки пустого списка в copyAllImages/copyLinks недостижимы через UI:
  // кнопки disabled при items.length === 0, а antd не зовёт onClick при
  // disabled-пропе даже если снять DOM-атрибут. Фиксируем хотя бы disabled.
  it("при пустом списке обе кнопки копирования отключены", async () => {
    renderPage("?id=req-empty-all");
    await screen.findByText("Изображения не найдены.");

    expect(
      screen.getByRole("button", { name: "Скопировать все" })
    ).toBeDisabled();
    expect(
      screen.getByRole("button", { name: "Скопировать ссылки" })
    ).toBeDisabled();
  });

  it("все записи изображений отказали: тост, что не скопировалось ни одного", async () => {
    detail.mockResolvedValue(okResponse(["/telegram-copy/req-allfail/a.png"]));
    const user = userEvent.setup();
    vi.stubGlobal(
      "ClipboardItem",
      class ClipboardItemStub {
        constructor(public data: Record<string, Blob>) {}
      }
    );
    const write = vi.fn().mockRejectedValue(new Error("no"));
    Object.defineProperty(navigator, "clipboard", {
      configurable: true,
      value: { write, writeText: vi.fn() },
    });
    vi.spyOn(console, "warn").mockImplementation(() => {});

    renderPage("?id=req-allfail");
    await screen.findByAltText("/telegram-copy/req-allfail/a.png");

    await user.click(screen.getByRole("button", { name: "Скопировать все" }));

    expect(
      await screen.findByText("Не удалось скопировать ни одного изображения")
    ).toBeTruthy();
  });

  it("complete POST отказал: внешний catch копирования всех показывает причину", async () => {
    detail.mockResolvedValue(okResponse(["/telegram-copy/req-complete/a.png"]));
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
    vi.stubGlobal(
      "fetch",
      vi.fn(async (url: unknown) => {
        if (String(url).includes("/complete/")) {
          throw new Error("complete недоступен");
        }
        return {
          ok: true,
          blob: async () => new Blob(["image"], { type: "image/png" }),
        };
      })
    );

    renderPage("?id=req-complete");
    await screen.findByAltText("/telegram-copy/req-complete/a.png");

    await user.click(screen.getByRole("button", { name: "Скопировать все" }));

    expect(
      await screen.findByText(
        "Не удалось скопировать изображения: complete недоступен"
      )
    ).toBeTruthy();
  });

  it("отказ записи ссылок не-Error значением: тост без причины", async () => {
    detail.mockResolvedValue(okResponse(["/telegram-copy/req-strerr/a.png"]));
    const user = userEvent.setup();
    Object.defineProperty(navigator, "clipboard", {
      configurable: true,
      value: {
        writeText: vi.fn().mockRejectedValue("denied-string"),
        write: vi.fn(),
      },
    });

    renderPage("?id=req-strerr");
    await screen.findByAltText("/telegram-copy/req-strerr/a.png");

    await user.click(
      screen.getByRole("button", { name: "Скопировать ссылки" })
    );

    // exact: тост предыдущего теста (`...: denied`) остаётся в DOM.
    expect(
      await screen.findByText("Не удалось скопировать ссылки")
    ).toBeTruthy();
  });
});
