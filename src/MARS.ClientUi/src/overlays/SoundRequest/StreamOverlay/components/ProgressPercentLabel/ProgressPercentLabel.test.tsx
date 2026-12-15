import { act, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { useStreamOverlayStore } from "../../store/useStreamOverlayStore";
import { ProgressPercentLabel } from "./ProgressPercentLabel";

/** Ручной rAF: кадр запускается только когда тест об этом попросит. */
function installManualRaf() {
  let callback: FrameRequestCallback | null = null;
  const raf = vi.fn((cb: FrameRequestCallback) => {
    callback = cb;
    return 1;
  });
  const caf = vi.fn();
  vi.stubGlobal("requestAnimationFrame", raf);
  vi.stubGlobal("cancelAnimationFrame", caf);
  return {
    runFrame() {
      const cb = callback;
      callback = null;
      cb?.(0);
    },
    raf,
    caf,
  };
}

describe("ProgressPercentLabel", () => {
  beforeEach(() => {
    useStreamOverlayStore.setState({ getCurrentTimeRef: null });
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    useStreamOverlayStore.setState({ getCurrentTimeRef: null });
  });

  it("обновляет процент по времени из стора на каждом кадре", () => {
    const { runFrame } = installManualRaf();
    useStreamOverlayStore.setState({ getCurrentTimeRef: () => 90 });

    render(<ProgressPercentLabel trackDuration="3:00" />);
    expect(screen.getByText("0.0%")).toBeTruthy();

    act(() => runFrame());
    expect(screen.getByText("50.0%")).toBeTruthy();
  });

  it("без длительности трека кадр не запускает", () => {
    const { raf } = installManualRaf();
    useStreamOverlayStore.setState({ getCurrentTimeRef: () => 90 });

    render(<ProgressPercentLabel />);
    expect(raf).not.toHaveBeenCalled();
    expect(screen.getByText("0.0%")).toBeTruthy();
  });

  it("без получателя времени кадр не трогает подпись", () => {
    const { runFrame } = installManualRaf();
    render(<ProgressPercentLabel trackDuration="3:00" />);
    act(() => runFrame());
    expect(screen.getByText("0.0%")).toBeTruthy();
  });
});
