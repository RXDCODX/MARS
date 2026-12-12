/* eslint-disable unicorn/filename-case -- директории компонентов названы в PascalCase */
import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import ThemeToggle from "./index";

const resetTheme = () => {
  localStorage.clear();
  delete document.documentElement.dataset.bsTheme;
  delete document.body.dataset.theme;
};

beforeEach(() => {
  resetTheme();
  localStorage.setItem("theme", "light");
});

afterEach(() => {
  resetTheme();
});

describe("ThemeToggle", () => {
  it("describes the theme it will switch to", () => {
    renderWithProviders(<ThemeToggle />);

    const button = screen.getByTestId("button-theme-toggle");

    expect(button.title).toBe("Переключить на темную тему");
    expect(screen.getByText("Тёмная")).toBeTruthy();
  });

  it("cycles light -> dark and applies the dark theme", async () => {
    const user = userEvent.setup();

    renderWithProviders(<ThemeToggle />);

    await user.click(screen.getByTestId("button-theme-toggle"));

    expect(screen.getByText("Системная")).toBeTruthy();
    expect(document.body.dataset.theme).toBe("dark");
    expect(localStorage.getItem("theme")).toBe("dark");
  });

  it("cycles on to system and resolves back to light", async () => {
    const user = userEvent.setup();
    localStorage.setItem("theme", "dark");

    renderWithProviders(<ThemeToggle />);

    expect(screen.getByText("Системная")).toBeTruthy();

    await user.click(screen.getByTestId("button-theme-toggle"));

    expect(screen.getByText("Светлая")).toBeTruthy();
    expect(localStorage.getItem("theme")).toBe("system");
    // Заглушка matchMedia в общем setup сообщает о светлой системной теме.
    expect(document.body.dataset.theme).toBe("light");
  });
});
