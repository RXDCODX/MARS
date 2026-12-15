import { act, fireEvent, render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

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

vi.mock("./AllRefund", () => ({
  default: ({
    user,
    onComplete,
  }: {
    user: { displayName?: string; twitchId: string };
    onComplete: () => void;
  }) => (
    <div data-testid="all-refund-child">
      <span>{user.displayName ?? user.twitchId}</span>
      <button type="button" onClick={onComplete}>
        refund-complete
      </button>
    </div>
  ),
}));

import AllRefundManager from "./AllRefundManager";

const emitUser = (twitchId: string, displayName: string) =>
  act(() => captured.handler?.({ user: { twitchId, displayName } }));

describe("AllRefundManager", () => {
  beforeEach(() => {
    captured.handler = null;
  });

  it("показывает первого, второй в очереди, onComplete продвигает очередь", () => {
    render(<AllRefundManager />);
    expect(screen.getByTestId("obs-all-refund")).toBeTruthy();

    emitUser("1", "First");
    expect(screen.getByText("First")).toBeTruthy();

    emitUser("2", "Second");
    expect(screen.queryByText("Second")).toBeNull();
    expect(screen.getByText("First")).toBeTruthy();

    fireEvent.click(screen.getByText("refund-complete"));
    expect(screen.getByText("Second")).toBeTruthy();
    expect(screen.queryByText("First")).toBeNull();

    fireEvent.click(screen.getByText("refund-complete"));
    expect(screen.queryByTestId("all-refund-child")).toBeNull();
  });

  it("игнорирует события без user", () => {
    render(<AllRefundManager />);
    act(() => captured.handler?.({}));
    act(() => captured.handler?.(null));
    expect(screen.queryByTestId("all-refund-child")).toBeNull();
  });

  it("Announce скрывается по клику", () => {
    render(<AllRefundManager />);
    fireEvent.click(screen.getByText("announce-done"));
    expect(screen.queryByText("announce-done")).toBeNull();
  });
});
