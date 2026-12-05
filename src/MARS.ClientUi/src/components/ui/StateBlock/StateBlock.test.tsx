import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import StateBlock from "./StateBlock";

/**
 * Состояния загрузки/пустоты/ошибки не должны различаться только цветом:
 * у каждого обязана быть роль, по которой его находит скринридер.
 */
describe("StateBlock", () => {
  it("renders a polite status region for loading", () => {
    render(<StateBlock.Loading message="Загрузка данных..." />);

    const status = screen.getByRole("status");
    expect(status.getAttribute("aria-live")).toBe("polite");
    expect(screen.getByText("Загрузка данных...")).toBeTruthy();
  });

  it("renders a polite status region for the empty state", () => {
    render(<StateBlock.Empty description="Нет данных" />);

    const status = screen.getByRole("status");
    expect(status.getAttribute("aria-live")).toBe("polite");
    expect(screen.getByText("Нет данных")).toBeTruthy();
  });

  it("renders an assertive alert region for errors", () => {
    render(<StateBlock.Error title="Ошибка" subTitle="Не удалось загрузить" />);

    const alert = screen.getByRole("alert");
    expect(alert.getAttribute("aria-live")).toBe("assertive");
    expect(screen.getByText("Ошибка")).toBeTruthy();
    expect(screen.getByText("Не удалось загрузить")).toBeTruthy();
  });

  it("renders children and forwards the wrapper class name", () => {
    const { container } = render(
      <StateBlock className="custom-state">
        <span>Содержимое</span>
      </StateBlock>
    );

    expect(container.querySelector(".custom-state")).toBeTruthy();
    expect(screen.getByText("Содержимое")).toBeTruthy();
  });
});
