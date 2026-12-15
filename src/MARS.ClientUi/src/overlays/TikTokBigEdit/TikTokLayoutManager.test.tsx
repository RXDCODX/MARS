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

vi.mock("./template/AlertTemplate", () => ({
  default: ({
    secondPart,
    callback,
  }: {
    secondPart: { message: string };
    callback: () => void;
  }) => (
    <div data-testid="tiktok-alert">
      <span>{secondPart.message}</span>
      <button type="button" onClick={callback}>
        alert-done
      </button>
    </div>
  ),
}));

import TikTokLayoutManager from "./TikTokLayoutManager";

describe("TikTokLayoutManager", () => {
  beforeEach(() => {
    captured.handler = null;
  });

  it("показывает первый алерт и продвигает очередь по callback", () => {
    render(<TikTokLayoutManager />);
    expect(screen.getByTestId("obs-tiktok-layout")).toBeTruthy();

    act(() => captured.handler?.({ guid: "g1", text: "первый текст" }));
    expect(screen.getByTestId("tiktok-alert")).toBeTruthy();
    const firstText = screen.getByTestId("tiktok-alert").textContent;

    act(() => captured.handler?.({ guid: "g2", text: "второй текст" }));
    // второй в очереди — на экране по-прежнему первый
    expect(screen.getByTestId("tiktok-alert").textContent).toBe(firstText);

    fireEvent.click(screen.getByText("alert-done"));
    expect(screen.getByTestId("tiktok-alert")).toBeTruthy();
    expect(screen.getByTestId("tiktok-alert").textContent).not.toBe(firstText);
  });

  it("игнорирует события без guid/text", () => {
    render(<TikTokLayoutManager />);
    act(() => captured.handler?.({ guid: "g1" }));
    act(() => captured.handler?.({ text: "без guid" }));
    act(() => captured.handler?.(null));
    expect(screen.queryByTestId("tiktok-alert")).toBeNull();
  });

  it("Announce скрывается по клику", () => {
    render(<TikTokLayoutManager />);
    fireEvent.click(screen.getByText("announce-done"));
    expect(screen.queryByText("announce-done")).toBeNull();
  });
});
