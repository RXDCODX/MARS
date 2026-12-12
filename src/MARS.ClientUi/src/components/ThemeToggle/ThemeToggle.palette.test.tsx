/* eslint-disable unicorn/filename-case -- директории компонентов названы в PascalCase */
import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it } from "vitest";

import {
  readThemeDom,
  renderWithTheme,
  resetThemeEnvironment,
} from "@/tests/themeColors";

import ThemeToggle from "./ThemeToggle";

/**
 * Переключатель как часть контракта палитры.
 *
 * Проверяется не только подпись кнопки (она уже покрыта `ThemeToggle.test.tsx`),
 * а то, что нажатие меняет оба атрибута, на которые смотрят Bootstrap и
 * `global.scss`, и что «Системная» тема разрешается в реальный цвет.
 */

afterEach(() => {
  resetThemeEnvironment();
});

describe("ThemeToggle и атрибуты темы", () => {
  it("стартует в светлой теме и держит html и body согласованными", () => {
    renderWithTheme(<ThemeToggle />, { mode: "light" });

    expect(readThemeDom()).toEqual({
      documentTheme: "light",
      bodyTheme: "light",
      storedPreference: "light",
    });
  });

  it("переключает оба атрибута при переходе в тёмную тему", async () => {
    const user = userEvent.setup();
    renderWithTheme(<ThemeToggle />, { mode: "light" });

    await user.click(screen.getByTestId("button-theme-toggle"));

    expect(readThemeDom()).toEqual({
      documentTheme: "dark",
      bodyTheme: "dark",
      storedPreference: "dark",
    });
  });

  it("из тёмной уходит в системную, сохраняя тёмный цвет при тёмной ОС", async () => {
    const user = userEvent.setup();
    renderWithTheme(<ThemeToggle />, { mode: "dark", isSystemDark: true });

    await user.click(screen.getByTestId("button-theme-toggle"));

    expect(screen.getByText("Светлая")).toBeTruthy();
    expect(readThemeDom()).toEqual({
      documentTheme: "dark",
      bodyTheme: "dark",
      storedPreference: "system",
    });
  });

  it("показывает разрешённый тёмный цвет при системной теме и тёмной ОС", async () => {
    const user = userEvent.setup();
    renderWithTheme(<ThemeToggle />, {
      preference: "system",
      isSystemDark: true,
    });

    expect(readThemeDom().bodyTheme).toBe("dark");

    await user.click(screen.getByTestId("button-theme-toggle"));

    expect(readThemeDom()).toEqual({
      documentTheme: "light",
      bodyTheme: "light",
      storedPreference: "light",
    });
  });
});
