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

vi.mock("./EmojiRoulette", () => ({
  default: ({
    result,
    onComplete,
  }: {
    result: { outcome: string };
    onComplete: () => void;
  }) => (
    <div data-testid="emoji-roulette-child">
      <span>{result.outcome}</span>
      <button type="button" onClick={onComplete}>
        roulette-complete
      </button>
    </div>
  ),
}));

import EmojiRouletteManager from "./EmojiRouletteManager";

const slots = [
  { provider: "twitch", scope: "global", emoteId: "25", name: "Kappa" },
  { provider: "twitch", scope: "global", emoteId: "25", name: "Kappa" },
  { provider: "twitch", scope: "global", emoteId: "25", name: "Kappa" },
];

const event = (outcome: string) => ({
  user: { twitchId: "1001", displayName: "Pyro" },
  slots,
  outcome,
  refundedPoints: 320,
  refundedRedemptions: 3,
});

const emit = (payload: unknown) => act(() => captured.handler?.(payload));

describe("EmojiRouletteManager", () => {
  beforeEach(() => {
    captured.handler = null;
  });

  it("играет события по очереди: второе ждёт завершения первого", () => {
    render(<EmojiRouletteManager />);
    expect(screen.getByTestId("obs-emoji-roulette")).toBeTruthy();

    emit(event("Jackpot"));
    expect(screen.getByText("Jackpot")).toBeTruthy();

    emit(event("Miss"));
    expect(screen.queryByText("Miss")).toBeNull();
    expect(screen.getByText("Jackpot")).toBeTruthy();

    fireEvent.click(screen.getByText("roulette-complete"));
    expect(screen.getByText("Miss")).toBeTruthy();
    expect(screen.queryByText("Jackpot")).toBeNull();

    fireEvent.click(screen.getByText("roulette-complete"));
    expect(screen.queryByTestId("emoji-roulette-child")).toBeNull();
  });

  it("игнорирует неизвестную форму полезной нагрузки", () => {
    render(<EmojiRouletteManager />);

    emit(null);
    emit({});
    emit({ ...event("Jackpot"), slots: slots.slice(0, 2) });
    emit({ ...event("Jackpot"), outcome: "Unknown" });
    emit({ ...event("Jackpot"), refundedPoints: undefined });
    emit({
      ...event("Jackpot"),
      slots: [{ provider: "twitch" }, slots[1], slots[2]],
    });

    expect(screen.queryByTestId("emoji-roulette-child")).toBeNull();
  });

  it("принимает событие без зрителя", () => {
    render(<EmojiRouletteManager />);

    emit({ ...event("SameEmoji"), user: null });

    expect(screen.getByText("SameEmoji")).toBeTruthy();
  });

  it("Announce скрывается по клику", () => {
    render(<EmojiRouletteManager />);

    fireEvent.click(screen.getByText("announce-done"));

    expect(screen.queryByText("announce-done")).toBeNull();
  });
});
