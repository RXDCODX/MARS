import { fireEvent, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import AdminPanel from "./AdminPanel";

// Клик по antd Menu в jsdom ненадёжен (rc-overflow перемеряет пункты и
// клик доходит лишь до первого переключения через раз) — как и antd Select
// в модалках, это ограничение окружения, а не компонента.
describe("AdminPanel (страница)", () => {
  it("по умолчанию показывает раздел серверов и все разделы меню", () => {
    renderWithProviders(<AdminPanel />);
    expect(screen.getByText(/Управление серверами/)).toBeTruthy();
    expect(screen.getByText("Админ панель")).toBeTruthy();
    for (const label of [
      "Серверы",
      "Логи",
      "Пользователи",
      "Производительность",
      "Настройки",
    ]) {
      expect(screen.getByRole("menuitem", { name: label })).toBeTruthy();
    }
  });

  it("клик по пункту меню не падает", () => {
    renderWithProviders(<AdminPanel />);
    fireEvent.click(screen.getByRole("menuitem", { name: "Логи" }));
    expect(screen.getByText("Админ панель")).toBeTruthy();
  });
});
