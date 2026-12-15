import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import { LayoutSwitcher } from "./LayoutSwitcher";

describe("LayoutSwitcher", () => {
  it("открывает панель, выбирает тему и закрывается", () => {
    const onSelect = vi.fn();
    render(<LayoutSwitcher currentLayout="classic" onSelect={onSelect} />);

    fireEvent.click(screen.getByLabelText(/Тема пульта/));
    expect(screen.getByTestId("layout-option-rail")).toBeTruthy();

    fireEvent.click(screen.getByTestId("layout-option-rail"));
    expect(onSelect).toHaveBeenCalledWith("rail");
    expect(screen.queryByTestId("layout-option-rail")).toBeNull();
  });

  it("закрывается по кнопке закрытия и Escape", () => {
    render(<LayoutSwitcher currentLayout="classic" onSelect={vi.fn()} />);

    fireEvent.click(screen.getByLabelText(/Тема пульта/));
    fireEvent.click(screen.getByLabelText("Закрыть выбор темы"));
    expect(screen.queryByTestId("layout-option-hud")).toBeNull();

    fireEvent.click(screen.getByLabelText(/Тема пульта/));
    fireEvent.keyDown(document, { key: "Escape" });
    expect(screen.queryByTestId("layout-option-hud")).toBeNull();
  });

  it("закрывается по клику снаружи", () => {
    render(<LayoutSwitcher currentLayout="classic" onSelect={vi.fn()} />);
    fireEvent.click(screen.getByLabelText(/Тема пульта/));
    expect(screen.getByTestId("layout-option-deck")).toBeTruthy();
    fireEvent.pointerDown(document.body);
    expect(screen.queryByTestId("layout-option-deck")).toBeNull();
  });
});
