import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import { ElasticSlider } from "./ElasticSlider";

function sliderRoot(container: HTMLElement): HTMLDivElement {
  const candidates = [...container.querySelectorAll<HTMLDivElement>("div")];
  const root = candidates.find(
    element =>
      element.style.cursor === "pointer" ||
      element.style.cursor === "not-allowed"
  );
  if (!root) throw new Error("slider root not found");
  root.getBoundingClientRect = () =>
    ({
      left: 100,
      right: 300,
      width: 200,
      height: 20,
      top: 0,
      bottom: 20,
      x: 100,
      y: 0,
      toJSON: () => {},
    }) as DOMRect;
  root.setPointerCapture = vi.fn();
  root.releasePointerCapture = vi.fn();
  return root;
}

describe("ElasticSlider", () => {
  it("renders the current value", () => {
    render(<ElasticSlider value={40} onChange={vi.fn()} />);
    expect(screen.getByText("40%")).toBeTruthy();
  });

  it("syncs local value when the value prop changes", () => {
    const { rerender } = render(
      <ElasticSlider value={40} onChange={vi.fn()} />
    );
    rerender(<ElasticSlider value={65} onChange={vi.fn()} />);
    expect(screen.getByText("65%")).toBeTruthy();
  });

  it("calls onChange on pointer move with buttons pressed", () => {
    const onChange = vi.fn();
    const { container } = render(
      <ElasticSlider value={0} onChange={onChange} />
    );
    const root = sliderRoot(container);
    fireEvent.pointerMove(root, { clientX: 200, buttons: 1, pointerId: 1 });
    expect(onChange).toHaveBeenCalledWith(50);
    expect(screen.getByText("50%")).toBeTruthy();
  });

  it("calls onChange on pointer down and clamps to min/max", () => {
    const onChange = vi.fn();
    const { container } = render(
      <ElasticSlider value={0} onChange={onChange} />
    );
    const root = sliderRoot(container);
    fireEvent.pointerDown(root, { clientX: 1000, buttons: 1, pointerId: 1 });
    expect(onChange).toHaveBeenCalledWith(100);
    expect(root.setPointerCapture).toHaveBeenCalled();
    fireEvent.pointerUp(root, { pointerId: 1 });
  });

  it("rounds to step", () => {
    const onChange = vi.fn();
    const { container } = render(
      <ElasticSlider value={0} onChange={onChange} step={10} />
    );
    const root = sliderRoot(container);
    // 190px of 200px range = 95 -> rounded to 100 with step 10.
    fireEvent.pointerMove(root, { clientX: 290, buttons: 1, pointerId: 1 });
    expect(onChange).toHaveBeenCalledWith(100);
  });

  it("does not call onChange without buttons pressed or when disabled", () => {
    const onChange = vi.fn();
    const { container } = render(
      <ElasticSlider value={10} onChange={onChange} />
    );
    const root = sliderRoot(container);
    fireEvent.pointerMove(root, { clientX: 200, buttons: 0, pointerId: 1 });
    expect(onChange).not.toHaveBeenCalled();
  });

  it("is inert when disabled", () => {
    const onChange = vi.fn();
    const { container } = render(
      <ElasticSlider value={10} onChange={onChange} disabled />
    );
    const root = sliderRoot(container);
    expect(root.style.cursor).toBe("not-allowed");
    fireEvent.pointerMove(root, { clientX: 200, buttons: 1, pointerId: 1 });
    fireEvent.pointerDown(root, { clientX: 200, buttons: 1, pointerId: 1 });
    fireEvent.pointerUp(root, { pointerId: 1 });
    expect(onChange).not.toHaveBeenCalled();
  });

  it("respects custom min/max range", () => {
    const onChange = vi.fn();
    const { container } = render(
      <ElasticSlider value={50} onChange={onChange} min={0} max={200} />
    );
    expect(screen.getByText("50%")).toBeTruthy();
    const root = sliderRoot(container);
    // Middle of the track with max=200 -> 100.
    fireEvent.pointerMove(root, { clientX: 200, buttons: 1, pointerId: 1 });
    expect(onChange).toHaveBeenCalledWith(100);
  });
});
