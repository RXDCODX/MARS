import { fireEvent, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import type { YouTubeCookiesApi } from "@/shared/api/manual/youtubeCookies";
import { renderWithProviders } from "@/tests/renderWithProviders";

import MediaCookieUserscriptLoaderCard from "./MediaCookieUserscriptLoaderCard";

const originalClipboard = Object.getOwnPropertyDescriptor(
  navigator,
  "clipboard"
);
const originalExecCommand = Object.getOwnPropertyDescriptor(
  document,
  "execCommand"
);
const originalCreateObjectURL = Object.getOwnPropertyDescriptor(
  URL,
  "createObjectURL"
);
const originalRevokeObjectURL = Object.getOwnPropertyDescriptor(
  URL,
  "revokeObjectURL"
);
const originalAnchorClick = Object.getOwnPropertyDescriptor(
  HTMLAnchorElement.prototype,
  "click"
);

const setClipboard = (writeText: (value: string) => Promise<void>) => {
  Object.defineProperty(navigator, "clipboard", {
    configurable: true,
    value: { writeText },
  });
};

const restoreProperty = (
  target: object,
  key: string,
  descriptor: PropertyDescriptor | undefined
) => {
  if (descriptor) {
    Object.defineProperty(target, key, descriptor);
  } else {
    Reflect.deleteProperty(target, key);
  }
};

afterEach(() => {
  restoreProperty(navigator, "clipboard", originalClipboard);
  restoreProperty(document, "execCommand", originalExecCommand);
  restoreProperty(URL, "createObjectURL", originalCreateObjectURL);
  restoreProperty(URL, "revokeObjectURL", originalRevokeObjectURL);
  restoreProperty(HTMLAnchorElement.prototype, "click", originalAnchorClick);
});

const createApi = (loader: () => Promise<string>) =>
  ({ getUserscriptLoader: vi.fn(loader) }) as unknown as YouTubeCookiesApi;

describe("MediaCookieUserscriptLoaderCard", () => {
  it("показывает инструкцию, ссылку установки и не грузит предпросмотр до раскрытия", () => {
    const api = createApi(async () => "// loader\n");

    renderWithProviders(<MediaCookieUserscriptLoaderCard api={api} />);

    expect(
      screen.getByRole("heading", {
        name: "Userscript сбора cookies",
        level: 2,
      })
    ).toBeTruthy();
    expect(screen.getAllByText(/Tampermonkey/).length).toBeGreaterThan(0);
    expect(screen.getAllByText(/Violentmonkey/).length).toBeGreaterThan(0);
    expect(screen.getByText(/активное тело скрипта/)).toBeTruthy();
    expect(screen.getAllByText(/@updateURL/).length).toBeGreaterThan(0);
    expect(screen.getByText(/не применяются автоматически/)).toBeTruthy();
    expect(screen.getByText(/GM_cookie/)).toBeTruthy();
    expect(screen.getByText(/Allow User/)).toBeTruthy();
    expect(screen.getByText(/ServiceApiKey/)).toBeTruthy();
    expect(
      screen
        .getByRole("link", { name: "Установить userscript" })
        .getAttribute("href")
    ).toBe("/api/YouTube/cookies/userscript.user.js");
    expect(api.getUserscriptLoader).not.toHaveBeenCalled();
  });

  it("загружает исходный код userscript при раскрытии details с loading и ошибкой", async () => {
    const pending = Promise.withResolvers<string>();
    const api = createApi(
      vi
        .fn<() => Promise<string>>()
        .mockReturnValueOnce(pending.promise)
        .mockResolvedValueOnce("// ==UserScript==\n// loader\n")
    );

    renderWithProviders(<MediaCookieUserscriptLoaderCard api={api} />);

    const details = screen.getByTestId(
      "media-cookie-userscript-loader-preview"
    ) as HTMLDetailsElement;
    details.open = true;
    fireEvent(details, new Event("toggle"));

    expect(
      await screen.findByText("Загрузка исходного кода userscript...")
    ).toBeTruthy();

    pending.reject(new Error("Источник недоступен"));

    expect(
      await screen.findByText("Не удалось загрузить исходный код userscript")
    ).toBeTruthy();
    expect(screen.getByText("Источник недоступен")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Повторить" }));

    expect(
      await screen.findByLabelText("Исходный код userscript")
    ).toHaveTextContent("// ==UserScript== // loader");
    expect(api.getUserscriptLoader).toHaveBeenCalledTimes(2);
  });

  it("скачивает userscript через API и сообщает об успехе", async () => {
    const api = createApi(async () => "// ==UserScript==\n// loader\n");
    const createObjectURL = vi.fn(() => "blob:loader");
    const revokeObjectURL = vi.fn();
    const click = vi.fn();

    Object.defineProperties(URL, {
      createObjectURL: { configurable: true, value: createObjectURL },
      revokeObjectURL: { configurable: true, value: revokeObjectURL },
    });
    Object.defineProperty(HTMLAnchorElement.prototype, "click", {
      configurable: true,
      value: click,
    });

    renderWithProviders(<MediaCookieUserscriptLoaderCard api={api} />);
    fireEvent.click(screen.getByRole("button", { name: "Скачать userscript" }));

    expect(
      await screen.findByText("Файл mars-cookies-userscript.user.js скачан.")
    ).toBeTruthy();
    expect(api.getUserscriptLoader).toHaveBeenCalledTimes(1);
    expect(createObjectURL).toHaveBeenCalledTimes(1);
    expect(click).toHaveBeenCalledTimes(1);
  });

  it("копирует userscript и показывает статус в aria-live", async () => {
    const writeText = vi.fn().mockResolvedValue(undefined);
    const api = createApi(async () => "// ==UserScript==\n// loader\n");

    setClipboard(writeText);
    renderWithProviders(<MediaCookieUserscriptLoaderCard api={api} />);
    fireEvent.click(
      screen.getByRole("button", { name: "Скопировать userscript" })
    );

    expect(
      await screen.findByText("Userscript скопирован в буфер обмена.")
    ).toBeTruthy();
    expect(writeText).toHaveBeenCalledWith("// ==UserScript==\n// loader\n");
    expect(
      screen
        .getByTestId("media-cookie-userscript-loader-status")
        .getAttribute("aria-live")
    ).toBe("polite");
  });

  it("показывает запасное сообщение, если скопировать не удалось", async () => {
    setClipboard(vi.fn().mockRejectedValue(new Error("denied")));
    Object.defineProperty(document, "execCommand", {
      configurable: true,
      value: vi.fn(() => false),
    });
    const api = createApi(async () => "// loader\n");

    renderWithProviders(<MediaCookieUserscriptLoaderCard api={api} />);
    fireEvent.click(
      screen.getByRole("button", { name: "Скопировать userscript" })
    );

    expect(
      await screen.findByText(/Не удалось скопировать автоматически/)
    ).toBeTruthy();
    expect(screen.getByText(/исходный код userscript/)).toBeTruthy();
    expect(document.execCommand).toHaveBeenCalledWith("copy");
  });

  it("показывает ошибку получения userscript", async () => {
    const api = createApi(async () => {
      throw new Error("Сеть недоступна");
    });

    renderWithProviders(<MediaCookieUserscriptLoaderCard api={api} />);
    fireEvent.click(screen.getByRole("button", { name: "Скачать userscript" }));

    expect(
      await screen.findByText("Не удалось получить userscript")
    ).toBeTruthy();
    expect(screen.getByText("Сеть недоступна")).toBeTruthy();
  });
});
