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

  it("does not overwrite local value from prop while pointer is captured", () => {
    const onChange = vi.fn();
    const { container, rerender } = render(
      <ElasticSlider value={0} onChange={onChange} />
    );
    const root = sliderRoot(container);
    fireEvent.pointerDown(root, { clientX: 200, buttons: 1, pointerId: 1 });
    expect(onChange).toHaveBeenCalledWith(50);
    expect(screen.getByText("50%")).toBeTruthy();

    rerender(<ElasticSlider value={10} onChange={onChange} />);
    expect(screen.getByText("50%")).toBeTruthy();

    fireEvent.pointerUp(root, { pointerId: 1 });
    rerender(<ElasticSlider value={10} onChange={onChange} />);
    // После отпускания следующий prop снова синхронизирует значение.
    rerender(<ElasticSlider value={20} onChange={onChange} />);
    expect(screen.getByText("20%")).toBeTruthy();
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

  it("pointer beyond the left edge clamps to min, beyond the right edge to max", () => {
    const onChange = vi.fn();
    const { container } = render(
      <ElasticSlider value={50} onChange={onChange} />
    );
    const root = sliderRoot(container);
    fireEvent.pointerMove(root, { clientX: 40, buttons: 1, pointerId: 1 });
    expect(onChange).toHaveBeenLastCalledWith(0);
    expect(screen.getByText("0%")).toBeTruthy();

    fireEvent.pointerMove(root, { clientX: 400, buttons: 1, pointerId: 1 });
    expect(onChange).toHaveBeenLastCalledWith(100);
    expect(screen.getByText("100%")).toBeTruthy();
  });

  it("pointer down without buttons captures pointer but does not change value", () => {
    const onChange = vi.fn();
    const { container } = render(
      <ElasticSlider value={10} onChange={onChange} />
    );
    const root = sliderRoot(container);
    fireEvent.pointerDown(root, { clientX: 200, buttons: 0, pointerId: 7 });
    expect(root.setPointerCapture).toHaveBeenCalledWith(7);
    expect(onChange).not.toHaveBeenCalled();
    fireEvent.pointerUp(root, { pointerId: 7 });
    expect(onChange).not.toHaveBeenCalled();
    expect(screen.getByText("10%")).toBeTruthy();
  });

  it("step=0 disables rounding to step", () => {
    const onChange = vi.fn();
    const { container } = render(
      <ElasticSlider value={0} onChange={onChange} step={0} />
    );
    const root = sliderRoot(container);
    // 101px of 200px range = 50.5, without rounding.
    fireEvent.pointerMove(root, { clientX: 201, buttons: 1, pointerId: 1 });
    expect(onChange).toHaveBeenCalledWith(50.5);
  });

  it("min === max renders the value and clamps every move to it", () => {
    const onChange = vi.fn();
    const { container } = render(
      <ElasticSlider value={50} onChange={onChange} min={50} max={50} />
    );
    expect(screen.getByText("50%")).toBeTruthy();
    const root = sliderRoot(container);
    fireEvent.pointerMove(root, { clientX: 200, buttons: 1, pointerId: 1 });
    expect(onChange).toHaveBeenCalledWith(50);
    expect(screen.getByText("50%")).toBeTruthy();
  });

  it("hover and touch on the slider container do not change the value", () => {
    const onChange = vi.fn();
    const { container } = render(
      <ElasticSlider value={30} onChange={onChange} />
    );
    const root = sliderRoot(container);
    const hoverTarget = root.parentElement ?? root;
    for (const target of [hoverTarget, root]) {
      fireEvent.mouseEnter(target);
      fireEvent.pointerEnter(target);
      fireEvent.pointerOver(target);
      fireEvent.mouseLeave(target);
      fireEvent.pointerLeave(target);
      fireEvent.pointerOut(target);
      fireEvent.touchStart(target);
      fireEvent.touchEnd(target);
    }
    expect(onChange).not.toHaveBeenCalled();
    expect(screen.getByText("30%")).toBeTruthy();
  });

  it("hover and touch are inert when disabled", () => {
    const onChange = vi.fn();
    const { container } = render(
      <ElasticSlider value={30} onChange={onChange} disabled />
    );
    const root = sliderRoot(container);
    const hoverTarget = root.parentElement ?? root;
    for (const target of [hoverTarget, root]) {
      fireEvent.mouseEnter(target);
      fireEvent.pointerEnter(target);
      fireEvent.touchStart(target);
      fireEvent.touchEnd(target);
      fireEvent.mouseLeave(target);
    }
    fireEvent.pointerUp(root, { pointerId: 1 });
    expect(onChange).not.toHaveBeenCalled();
    expect(screen.getByText("30%")).toBeTruthy();
  });
});
