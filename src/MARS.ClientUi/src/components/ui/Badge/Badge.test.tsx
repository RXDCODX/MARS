/* eslint-disable unicorn/filename-case -- директории компонентов названы в PascalCase */
import { screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import Badge from "./index";

describe("Badge", () => {
  it("renders the count and its children", () => {
    renderWithProviders(
      <Badge count={7}>
        <span>Почта</span>
      </Badge>
    );

    expect(screen.getByText("7")).toBeTruthy();
    expect(screen.getByText("Почта")).toBeTruthy();
  });

  it("uses bg as the counter colour", () => {
    const { container } = renderWithProviders(<Badge count={7} bg="#ff0000" />);

    const counter = container.querySelector(".ant-badge-count") as HTMLElement;

    expect(counter).toBeTruthy();
    expect(counter.style.background).toBe("rgb(255, 0, 0)");
  });

  it("gives an explicit color priority over bg", () => {
    const { container } = renderWithProviders(
      <Badge count={7} bg="#ff0000" color="#00ff00" />
    );

    const counter = container.querySelector(".ant-badge-count") as HTMLElement;

    expect(counter.style.background).toBe("rgb(0, 255, 0)");
  });

  it("uses bg for the dot as well", () => {
    const { container } = renderWithProviders(<Badge dot bg="#123456" />);

    const dot = container.querySelector(".ant-badge-status-dot") as HTMLElement;

    expect(dot).toBeTruthy();
    expect(dot.style.background).toBe("rgb(18, 52, 86)");
  });
});
