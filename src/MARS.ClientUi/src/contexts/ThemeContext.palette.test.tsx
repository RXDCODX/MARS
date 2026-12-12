import { act, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it } from "vitest";

import { useTheme } from "@/contexts/Theme";
import { Providers } from "@/tests/renderWithProviders";
import {
  installMatchMediaMock,
  readThemeDom,
  renderWithTheme,
  resetThemeEnvironment,
} from "@/tests/themeColors";

/**
 * Контракт темы на уровне DOM и localStorage.
 *
 * Дополняет базовый `ThemeContext.test.tsx` (цикл, чтение сохранённого
 * значения, реакция на смену темы ОС) тем, что здесь важно для цвета:
 * `html[data-bs-theme]` и `body[data-theme]` обязаны совпадать с разрешённой
 * темой, а в `localStorage` остаётся предпочтение пользователя, включая
 * `system`, — иначе после перезагрузки «Системная» превратилась бы в жёстко
 * выбранную.
 */

function ThemeReport() {
  const { theme, resolvedTheme, toggleTheme } = useTheme();

  return (
    <div>
      <span data-testid="preference">{theme}</span>
      <span data-testid="resolved">{resolvedTheme}</span>
      <button type="button" onClick={toggleTheme}>
        Переключить
      </button>
    </div>
  );
}

const renderReport = (options: Parameters<typeof renderWithTheme>[1] = {}) =>
  renderWithTheme(<ThemeReport />, options);

afterEach(() => {
  resetThemeEnvironment();
});

describe("тема доезжает до документа", () => {
  it("применяет сохранённую светлую тему к документу", () => {
    renderReport({ mode: "light" });

    expect(readThemeDom()).toEqual({
      documentTheme: "light",
      bodyTheme: "light",
      storedPreference: "light",
    });
    expect(screen.getByTestId("resolved").textContent).toBe("light");
  });

  it("без сохранённого предпочтения выбирает светлую тему по умолчанию", () => {
    localStorage.removeItem("theme");
    installMatchMediaMock(false);

    render(<ThemeReport />, { wrapper: Providers });

    expect(screen.getByTestId("preference").textContent).toBe("light");
    expect(screen.getByTestId("resolved").textContent).toBe("light");
    expect(readThemeDom()).toEqual({
      documentTheme: "light",
      bodyTheme: "light",
      storedPreference: "light",
    });
  });

  it("ставит тёмную тему и в html, и в body", () => {
    renderReport({ mode: "dark" });

    expect(readThemeDom()).toEqual({
      documentTheme: "dark",
      bodyTheme: "dark",
      storedPreference: "dark",
    });
    expect(screen.getByTestId("preference").textContent).toBe("dark");
    expect(screen.getByTestId("resolved").textContent).toBe("dark");
  });
});

describe("системная тема разрешается в конкретную", () => {
  it("при тёмной ОС даёт тёмный DOM, но хранит system", () => {
    renderReport({ preference: "system", isSystemDark: true });

    expect(screen.getByTestId("preference").textContent).toBe("system");
    expect(screen.getByTestId("resolved").textContent).toBe("dark");
    expect(readThemeDom()).toEqual({
      documentTheme: "dark",
      bodyTheme: "dark",
      storedPreference: "system",
    });
  });

  it("при светлой ОС даёт светлый DOM", () => {
    renderReport({ preference: "system", isSystemDark: false });

    expect(screen.getByTestId("resolved").textContent).toBe("light");
    expect(readThemeDom()).toEqual({
      documentTheme: "light",
      bodyTheme: "light",
      storedPreference: "system",
    });
  });

  it("следит за сменой системной темы и не теряет предпочтение", async () => {
    const { matchMedia } = renderReport({
      preference: "system",
      isSystemDark: false,
    });

    expect(screen.getByTestId("resolved").textContent).toBe("light");

    act(() => matchMedia.setPreference(true));

    expect(screen.getByTestId("resolved").textContent).toBe("dark");
    expect(readThemeDom()).toEqual({
      documentTheme: "dark",
      bodyTheme: "dark",
      storedPreference: "system",
    });
  });
});

describe("переключение темы пользователем", () => {
  it("из тёмной уходит в системную и оставляет тёмный цвет при тёмной ОС", async () => {
    const user = userEvent.setup();
    renderReport({ mode: "dark" });

    await user.click(screen.getByRole("button", { name: "Переключить" }));

    expect(screen.getByTestId("preference").textContent).toBe("system");
    expect(screen.getByTestId("resolved").textContent).toBe("dark");
    expect(readThemeDom()).toEqual({
      documentTheme: "dark",
      bodyTheme: "dark",
      storedPreference: "system",
    });
  });

  it("из светлой уходит в тёмную и меняет оба атрибута", async () => {
    const user = userEvent.setup();
    renderReport({ mode: "light" });

    await user.click(screen.getByRole("button", { name: "Переключить" }));

    expect(readThemeDom()).toEqual({
      documentTheme: "dark",
      bodyTheme: "dark",
      storedPreference: "dark",
    });
  });
});
