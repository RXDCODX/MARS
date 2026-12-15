import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import ColorPickerWithTransparency from "./ColorPickerWithTransparency";

describe("ColorPickerWithTransparency", () => {
  it("меняет цвет через текст и color-input", () => {
    const onChange = vi.fn();
    const { container } = render(
      <ColorPickerWithTransparency value="#112233" onChange={onChange} />
    );
    fireEvent.change(screen.getByPlaceholderText("hex или rgba"), {
      target: { value: "#445566" },
    });
    expect(onChange).toHaveBeenCalledWith("#445566");

    const colorInput = container.querySelector(
      'input[type="color"]'
    ) as HTMLInputElement;
    fireEvent.change(colorInput, { target: { value: "#778899" } });
    expect(onChange).toHaveBeenCalledWith("#778899");
  });

  it("переключает прозрачность кнопкой туда-обратно", () => {
    const onChange = vi.fn();
    const { rerender } = render(
      <ColorPickerWithTransparency value="#ffffff" onChange={onChange} />
    );
    fireEvent.click(screen.getByTitle("Сделать прозрачным"));
    expect(onChange).toHaveBeenCalledWith("rgba(255, 255, 255, 0)");

    // родитель применил прозрачный цвет — теперь кнопка ведёт обратно
    rerender(
      <ColorPickerWithTransparency
        value="rgba(255, 255, 255, 0)"
        onChange={onChange}
      />
    );
    fireEvent.click(screen.getByTitle("Сделать непрозрачным"));
    expect(onChange).toHaveBeenCalledWith("#ffffff");
  });

  it("rgba с нулевой альфой через ввод помечает прозрачным", () => {
    const onChange = vi.fn();
    render(
      <ColorPickerWithTransparency
        value="rgba(1, 2, 3, 0.5)"
        onChange={onChange}
      />
    );
    fireEvent.change(screen.getByPlaceholderText("hex или rgba"), {
      target: { value: "rgba(9, 9, 9, 0)" },
    });
    expect(screen.getByTitle("Сделать непрозрачным")).toBeTruthy();
  });
});
