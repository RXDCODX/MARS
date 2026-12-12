/* eslint-disable unicorn/filename-case -- директории компонентов названы в PascalCase */
import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import RainbowText from "./RainbowText";

describe("RainbowText", () => {
  it("renders children inside the animated gradient wrapper", () => {
    const { container } = render(<RainbowText>Привет</RainbowText>);

    const root = container.firstElementChild as HTMLElement;

    expect(root.className).toContain("animated-gradient-text");
    expect(screen.getByText("Привет")).toBeTruthy();
  });

  it("appends the caller class name to the wrapper", () => {
    const { container } = render(
      <RainbowText className="hero-title">Заголовок</RainbowText>
    );

    const root = container.firstElementChild as HTMLElement;

    expect(root.className).toContain("animated-gradient-text");
    expect(root.className).toContain("hero-title");
  });

  it("draws the border overlay only when showBorder is set", () => {
    const { container, rerender } = render(
      <RainbowText>Без рамки</RainbowText>
    );

    expect(container.querySelector(".gradient-overlay")).toBeNull();

    rerender(<RainbowText showBorder>С рамкой</RainbowText>);

    expect(container.querySelector(".gradient-overlay")).toBeTruthy();
  });
});
