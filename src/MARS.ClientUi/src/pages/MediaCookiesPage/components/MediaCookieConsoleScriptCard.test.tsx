import { fireEvent, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import { MEDIA_COOKIE_CONSOLE_SCRIPTS } from "../mediaCookieConsoleScripts";
import MediaCookieConsoleScriptCard from "./MediaCookieConsoleScriptCard";

const originalClipboard = Object.getOwnPropertyDescriptor(
  navigator,
  "clipboard"
);
const originalExecCommand = Object.getOwnPropertyDescriptor(
  document,
  "execCommand"
);

const setClipboard = (writeText: (value: string) => Promise<void>) => {
  Object.defineProperty(navigator, "clipboard", {
    configurable: true,
    value: { writeText },
  });
};

afterEach(() => {
  if (originalClipboard) {
    Object.defineProperty(navigator, "clipboard", originalClipboard);
  } else {
    Reflect.deleteProperty(navigator, "clipboard");
  }

  if (originalExecCommand) {
    Object.defineProperty(document, "execCommand", originalExecCommand);
  } else {
    Reflect.deleteProperty(document, "execCommand");
  }
});

describe("MediaCookieConsoleScriptCard", () => {
  it("показывает скрипт YouTube и переключает провайдера", () => {
    renderWithProviders(<MediaCookieConsoleScriptCard />);

    expect(
      screen.getByRole("heading", {
        name: "Скрипт для консоли браузера",
        level: 2,
      })
    ).toBeTruthy();
    expect(screen.getByText(/Cookies с флагом HttpOnly/)).toBeTruthy();

    const youtubeButton = screen.getByRole("button", { name: "YouTube" });
    const yandexButton = screen.getByRole("button", { name: "Яндекс.Музыка" });

    expect(youtubeButton.getAttribute("aria-pressed")).toBe("true");
    expect(
      screen.getByLabelText("Скрипт для консоли YouTube").textContent
    ).toBe(MEDIA_COOKIE_CONSOLE_SCRIPTS.youtube.code);
    expect(
      screen.getByLabelText("Скрипт для консоли YouTube")
    ).toHaveTextContent("cookies-youtube.txt");

    fireEvent.click(yandexButton);

    expect(yandexButton.getAttribute("aria-pressed")).toBe("true");
    expect(youtubeButton.getAttribute("aria-pressed")).toBe("false");
    expect(
      screen.getByLabelText("Скрипт для консоли Яндекс.Музыка")
    ).toHaveTextContent("cookies-yandex-music.txt");
    expect(screen.getByText("https://music.yandex.ru")).toBeTruthy();
    expect(screen.queryByLabelText("Скрипт для консоли YouTube")).toBeNull();
  });

  it("копирует выбранный скрипт в буфер обмена и сообщает об успехе", async () => {
    const writeText = vi.fn().mockResolvedValue(undefined);

    setClipboard(writeText);
    renderWithProviders(<MediaCookieConsoleScriptCard />);

    fireEvent.click(
      screen.getByRole("button", {
        name: "Скопировать скрипт для YouTube",
      })
    );

    expect(
      await screen.findByText("Скрипт скопирован в буфер обмена.")
    ).toBeTruthy();
    expect(writeText).toHaveBeenCalledWith(
      MEDIA_COOKIE_CONSOLE_SCRIPTS.youtube.code
    );

    fireEvent.click(screen.getByRole("button", { name: "Яндекс.Музыка" }));
    expect(
      screen.getByTestId("media-cookie-script-copy-status")
    ).toHaveTextContent("");
  });

  it("использует запасное копирование и сообщает, если буфер недоступен", async () => {
    setClipboard(vi.fn().mockRejectedValue(new Error("clipboard denied")));
    Object.defineProperty(document, "execCommand", {
      configurable: true,
      value: vi.fn(() => false),
    });

    renderWithProviders(<MediaCookieConsoleScriptCard />);
    fireEvent.click(
      screen.getByRole("button", {
        name: "Скопировать скрипт для YouTube",
      })
    );

    expect(
      await screen.findByText(
        "Не удалось скопировать автоматически — выделите текст скрипта вручную."
      )
    ).toBeTruthy();
    expect(document.execCommand).toHaveBeenCalledWith("copy");
    expect(document.querySelector("textarea")).toBeNull();
  });

  it("копирует через запасной способ, когда clipboard API отсутствует", async () => {
    Reflect.deleteProperty(navigator, "clipboard");
    Object.defineProperty(document, "execCommand", {
      configurable: true,
      value: vi.fn(() => true),
    });

    renderWithProviders(<MediaCookieConsoleScriptCard />);
    fireEvent.click(
      screen.getByRole("button", {
        name: "Скопировать скрипт для YouTube",
      })
    );

    expect(
      await screen.findByText("Скрипт скопирован в буфер обмена.")
    ).toBeTruthy();
    expect(document.execCommand).toHaveBeenCalledWith("copy");
  });
});
