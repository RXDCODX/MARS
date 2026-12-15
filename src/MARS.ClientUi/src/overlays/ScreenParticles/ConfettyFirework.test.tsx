import { act, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

vi.mock("react-canvas-confetti/dist/presets/fireworks", () => ({
  default: () => <div data-testid="confetti-fireworks" />,
}));

vi.mock("react-canvas-confetti/dist/presets/pride", () => ({
  default: () => <div data-testid="confetti-pride" />,
}));

import { Confettyv1, Confettyv2 } from "./Confetty";
import Firework from "./Firework";

describe("Confetty/Firework", () => {
  afterEach(() => {
    vi.useRealTimers();
  });

  it("Confettyv1 рендерит fireworks-пресет", () => {
    render(<Confettyv1 callback={vi.fn()} />);
    expect(screen.getByTestId("confetti-fireworks")).toBeTruthy();
  });

  it("Confettyv2 рендерит две pride-пушки и зовёт callback через 10с", () => {
    vi.useFakeTimers();
    const callback = vi.fn();
    render(<Confettyv2 callback={callback} />);
    expect(screen.getAllByTestId("confetti-pride")).toHaveLength(2);
    act(() => {
      vi.advanceTimersByTime(10_000);
    });
    expect(callback).toHaveBeenCalledTimes(1);
  });

  it("Firework рендерит пресет и зовёт callback через 10с", () => {
    vi.useFakeTimers();
    const callback = vi.fn();
    render(<Firework callback={callback} />);
    expect(screen.getByTestId("confetti-fireworks")).toBeTruthy();
    act(() => {
      vi.advanceTimersByTime(10_000);
    });
    expect(callback).toHaveBeenCalledTimes(1);
  });
});
