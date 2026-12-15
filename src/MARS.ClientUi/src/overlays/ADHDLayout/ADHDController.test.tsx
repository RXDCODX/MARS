import { act, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const captured = vi.hoisted(() => ({
  handler: null as ((payload: unknown) => void) | null,
}));

vi.mock("@/shared/api/realtime/useOverlayEvent", () => ({
  useOverlayEvent: (_name: string, handler: (payload: unknown) => void) => {
    captured.handler = handler;
  },
}));

vi.mock("@/shared/utils/Announce/Announce", () => ({
  default: ({ callback }: { callback: () => void }) => (
    <button type="button" onClick={callback}>
      announce-done
    </button>
  ),
}));

vi.mock("./ADHDPage", () => ({
  ADHDPage: () => <div data-testid="adhd-page" />,
}));

import { ADHDController } from "./ADHDController";

describe("ADHDController", () => {
  beforeEach(() => {
    vi.useFakeTimers();
    captured.handler = null;
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it("timed-режим: показывает таймер, отсчитывает и скрывает после взрыва", () => {
    render(<ADHDController />);
    expect(screen.queryByTestId("obs-adhd")).toBeNull();

    act(() => captured.handler?.({ seconds: 30 }));
    expect(screen.getByTestId("obs-adhd")).toBeTruthy();
    // DEV-сокращение длительности до 10с
    expect(screen.getByTestId("text-adhd-timer-value").textContent).toBe(
      "00:10"
    );

    act(() => {
      vi.advanceTimersByTime(3000);
    });
    expect(screen.getByTestId("text-adhd-timer-value").textContent).toBe(
      "00:07"
    );

    act(() => {
      vi.advanceTimersByTime(7000);
    });
    // время вышло, но скрытие — через 2с после взрыва
    expect(screen.getByTestId("obs-adhd")).toBeTruthy();

    act(() => {
      vi.advanceTimersByTime(2000);
    });
    expect(screen.queryByTestId("obs-adhd")).toBeNull();
  });

  it("permanent-режим: секундомер вверх и повторное событие выключает", () => {
    render(<ADHDController />);
    act(() => captured.handler?.({}));

    expect(screen.getByTestId("obs-adhd")).toBeTruthy();
    act(() => {
      vi.advanceTimersByTime(2000);
    });
    expect(screen.getByTestId("text-adhd-timer-value").textContent).toBe(
      "00:02"
    );

    act(() => captured.handler?.({ seconds: 0 }));
    expect(screen.queryByTestId("obs-adhd")).toBeNull();
  });

  it("Announce скрывается по клику", () => {
    render(<ADHDController />);
    fireEvent.click(screen.getByText("announce-done"));
    expect(screen.queryByText("announce-done")).toBeNull();
  });
});
