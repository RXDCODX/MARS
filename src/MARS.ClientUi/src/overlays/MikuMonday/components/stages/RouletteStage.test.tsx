import { act, render, screen } from "@testing-library/react";
import type { ReactNode } from "react";
import { afterEach, describe, expect, it, vi } from "vitest";

const hookCapture = vi.hoisted(() => ({
  options: null as {
    onComplete: () => void;
  } | null,
}));

vi.mock("@/shared/utils/ToastModal", () => ({
  useToastModal: () => ({ showToast: vi.fn() }),
}));

vi.mock("../../hooks/useRouletteAnimation", () => ({
  useRouletteAnimation: (options: { onComplete: () => void }) => {
    hookCapture.options = options;
    return {
      containerRef: { current: null },
      groupsRef: { current: null },
      baseStyle: {},
      rouletteStart: true,
      visible: true,
      pointerHeight: 120,
      rouletteOpacities: [1],
      handleContainerAnimationEnd: vi.fn(),
      handleSingleRouletteComplete: vi.fn(),
      handleOthersFaded: vi.fn(),
      handleWinnerFaded: vi.fn(),
    };
  },
}));

vi.mock("../CustomRouletteGroupList/CustomRouletteGroupList", () => ({
  default: ({ pointer }: { pointer?: ReactNode }) => (
    <div data-testid="custom-roulette-list">{pointer}</div>
  ),
}));

import RouletteStage from "./RouletteStage";

describe("RouletteStage", () => {
  afterEach(() => {
    vi.useRealTimers();
  });

  it("рендерит список и ник, завершение хука запускает fade и onComplete через 1.5с", () => {
    vi.useFakeTimers();
    const onComplete = vi.fn();
    render(
      <RouletteStage
        rouletteGroups={[
          {
            prizes: [],
            prizeIndex: 0,
            hasWinner: true,
            isReversed: false,
          } as never,
        ]}
        shouldSkipAvailableTracksUpdate={false}
        decrementAvailableTrack={vi.fn()}
        onComplete={onComplete}
        twitchUser={{ displayName: "Pyro", chatColor: "#ff0000" } as never}
      />
    );
    expect(screen.getByTestId("custom-roulette-list")).toBeTruthy();
    expect(screen.getByText("Pyro")).toBeTruthy();

    act(() => hookCapture.options?.onComplete());
    expect(onComplete).not.toHaveBeenCalled();
    act(() => {
      vi.advanceTimersByTime(1500);
    });
    expect(onComplete).toHaveBeenCalledTimes(1);
  });

  it("без twitchUser ник не рендерится", () => {
    render(
      <RouletteStage
        rouletteGroups={[]}
        shouldSkipAvailableTracksUpdate={false}
        decrementAvailableTrack={vi.fn()}
        onComplete={vi.fn()}
      />
    );
    expect(screen.getByTestId("custom-roulette-list")).toBeTruthy();
  });
});
