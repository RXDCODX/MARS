import { act, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import CustomRoulette from "./CustomRoulette";

const prizes = [
  { id: "p1", text: "Первый приз", image: "https://example.test/p1.png" },
  { id: "p2", text: "Второй приз" },
  { id: "p3", text: "Третий приз", image: "https://example.test/p3.png" },
] as never;

function trackElement(container: HTMLElement): HTMLElement {
  const track = container.querySelector<HTMLElement>(
    "div[style*='translateX']"
  );
  expect(track).toBeTruthy();
  return track!;
}

describe("CustomRoulette", () => {
  beforeEach(() => {
    vi.spyOn(console, "log").mockImplementation(() => {});
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  it("renders five repeats of the prizes without spinning when start is false", () => {
    render(<CustomRoulette prizes={prizes} prizeIndex={0} start={false} />);

    expect(screen.getAllByText("Первый приз")).toHaveLength(5);
    expect(screen.getAllByText("Второй приз")).toHaveLength(5);
    expect(screen.getAllByText("Третий приз")).toHaveLength(5);

    const images = screen.getAllByRole("img");
    expect(images).toHaveLength(10);
    expect(images[0]?.getAttribute("alt")).toBe("Первый приз");
  });

  it("renders nothing but the track for empty prizes", () => {
    const { container } = render(
      <CustomRoulette prizes={[]} prizeIndex={0} start />
    );

    expect(screen.queryByRole("img")).toBeNull();
    expect(trackElement(container).childElementCount).toBe(0);
  });

  it("computes the target transform and spinning transition when start flips true", () => {
    vi.useFakeTimers();
    const onComplete = vi.fn();
    const { container, rerender } = render(
      <CustomRoulette
        prizes={prizes}
        prizeIndex={1}
        start={false}
        spinningTime={7}
        onComplete={onComplete}
      />
    );

    rerender(
      <CustomRoulette
        prizes={prizes}
        prizeIndex={1}
        start
        spinningTime={7}
        onComplete={onComplete}
      />
    );

    // jsdom offsetWidth is 0, so the fallback width of 1000 applies:
    // centerOffset = 400, target index = 2*3+1 = 7, step = 220px.
    act(() => vi.advanceTimersByTime(50));

    const track = trackElement(container);
    expect(track.style.transform).toBe("translateX(-1140px)");
    expect(track.style.transition).toContain("transform 7s");
  });

  it("does not spin when there are no prizes even if start is true", () => {
    vi.useFakeTimers();
    const onComplete = vi.fn();
    const { container } = render(
      <CustomRoulette
        prizes={[]}
        prizeIndex={0}
        start
        spinningTime={1}
        onComplete={onComplete}
      />
    );

    act(() => vi.advanceTimersByTime(2000));

    expect(trackElement(container).style.transform).toBe("translateX(0px)");
    expect(onComplete).not.toHaveBeenCalled();
  });

  it("isReversed only affects the spin computation log, rendering stays the same", () => {
    const { container } = render(
      <CustomRoulette prizes={prizes} prizeIndex={2} isReversed start={false} />
    );

    expect(screen.getAllByText("Третий приз")).toHaveLength(5);
    expect(trackElement(container).style.transition).toBe("none");
  });
});
