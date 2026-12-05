import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router-dom";
import { describe, expect, it } from "vitest";

import DocsPage from "./DocsPage";

const renderPage = () =>
  render(
    <MemoryRouter>
      <DocsPage />
    </MemoryRouter>
  );

describe("DocsPage", () => {
  it("renders every documentation section as an accessible tab", () => {
    renderPage();

    const tablist = screen.getByRole("tablist");
    expect(tablist.getAttribute("aria-orientation")).toBe("vertical");

    const tabs = screen.getAllByRole("tab");
    expect(tabs).toHaveLength(4);
    expect(tabs.map(tab => tab.textContent)).toEqual([
      "Начало работы",
      "OBS Компоненты",
      "Панель управления",
      "API Документация",
    ]);
  });

  it("marks the first tab selected and shows its panel", () => {
    renderPage();

    const firstTab = screen.getByRole("tab", { name: "Начало работы" });
    expect(firstTab.getAttribute("aria-selected")).toBe("true");

    expect(screen.getByRole("heading", { name: "Быстрый старт" })).toBeTruthy();
    expect(
      screen.getByRole("tabpanel", { name: "Начало работы" })
    ).toBeTruthy();
  });

  it("switches the panel when another tab is clicked", async () => {
    const user = userEvent.setup();
    renderPage();

    const obsTab = screen.getByRole("tab", { name: "OBS Компоненты" });
    await user.click(obsTab);

    expect(obsTab.getAttribute("aria-selected")).toBe("true");
    expect(
      screen
        .getByRole("tab", { name: "Начало работы" })
        .getAttribute("aria-selected")
    ).toBe("false");
    expect(
      screen.getByRole("heading", { name: "OBS Компоненты" })
    ).toBeTruthy();
    expect(
      screen.getByRole("tabpanel", { name: "OBS Компоненты" })
    ).toBeTruthy();
  });

  it("moves focus and activates tabs with arrow keys", async () => {
    const user = userEvent.setup();
    renderPage();

    const firstTab = screen.getByRole("tab", { name: "Начало работы" });
    const obsTab = screen.getByRole("tab", { name: "OBS Компоненты" });
    const apiTab = screen.getByRole("tab", { name: "API Документация" });

    firstTab.focus();
    await user.keyboard("{ArrowDown}");

    expect(obsTab.getAttribute("aria-selected")).toBe("true");
    expect(document.activeElement).toBe(obsTab);
    expect(
      screen.getByRole("heading", { name: "OBS Компоненты" })
    ).toBeTruthy();

    await user.keyboard("{ArrowUp}");

    expect(firstTab.getAttribute("aria-selected")).toBe("true");
    expect(document.activeElement).toBe(firstTab);

    await user.keyboard("{ArrowUp}");

    expect(apiTab.getAttribute("aria-selected")).toBe("true");
    expect(document.activeElement).toBe(apiTab);
  });

  it("supports Home and End keys in the tablist", async () => {
    const user = userEvent.setup();
    renderPage();

    const firstTab = screen.getByRole("tab", { name: "Начало работы" });
    const apiTab = screen.getByRole("tab", { name: "API Документация" });

    firstTab.focus();
    await user.keyboard("{End}");

    expect(apiTab.getAttribute("aria-selected")).toBe("true");
    expect(document.activeElement).toBe(apiTab);

    await user.keyboard("{Home}");

    expect(firstTab.getAttribute("aria-selected")).toBe("true");
    expect(document.activeElement).toBe(firstTab);
  });
});
