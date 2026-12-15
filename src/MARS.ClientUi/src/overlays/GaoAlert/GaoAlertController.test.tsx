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

vi.mock("./GaoAlert", () => ({
  GaoAlert: ({
    dto,
    onComplete,
  }: {
    dto: { id: string };
    onComplete: () => void;
  }) => (
    <div data-testid="gao-alert-child">
      <span>{dto.id}</span>
      <button type="button" onClick={onComplete}>
        gao-complete
      </button>
    </div>
  ),
}));

import GaoAlertController from "./GaoAlertController";

const emit = (payload: unknown) => act(() => captured.handler?.(payload));

describe("GaoAlertController", () => {
  beforeEach(() => {
    vi.useFakeTimers();
    captured.handler = null;
    vi.spyOn(console, "warn").mockImplementation(() => {});
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it("показывает первый алерт, второй ставит в очередь, complete продвигает", () => {
    render(<GaoAlertController />);
    expect(screen.getByTestId("obs-gao-alert")).toBeTruthy();

    emit({ id: "a1" });
    expect(screen.getByText("a1")).toBeTruthy();

    emit({ id: "a2" });
    expect(screen.queryByText("a2")).toBeNull();

    // завершение первого: remove + таймаут 1200 на следующий
    fireEvent.click(screen.getByText("gao-complete"));
    act(() => {
      vi.advanceTimersByTime(1200);
    });
    expect(screen.getByText("a2")).toBeTruthy();
  });

  it("игнорирует null payload", () => {
    render(<GaoAlertController />);
    emit(null);
    expect(screen.queryByTestId("gao-alert-child")).toBeNull();
  });

  it("Announce скрывается по клику", () => {
    render(<GaoAlertController />);
    fireEvent.click(screen.getByText("announce-done"));
    expect(screen.queryByText("announce-done")).toBeNull();
  });
});
