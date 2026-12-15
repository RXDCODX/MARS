import { act, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import IntroStage from "./IntroStage";
import WaitingStage from "./WaitingStage";

describe("MikuMonday stages timers", () => {
  afterEach(() => {
    vi.useRealTimers();
  });

  it("IntroStage: fadeOut по таймеру и onComplete в конце", () => {
    vi.useFakeTimers();
    const onComplete = vi.fn();
    render(
      <IntroStage
        twitchUser={{ displayName: "Pyro", userLogin: "pyro" } as never}
        durationMs={7000}
        onComplete={onComplete}
      />
    );
    expect(screen.getByText(/Pyro/)).toBeTruthy();

    act(() => {
      vi.advanceTimersByTime(6400);
    });
    expect(onComplete).not.toHaveBeenCalled();

    act(() => {
      vi.advanceTimersByTime(600);
    });
    expect(onComplete).toHaveBeenCalledTimes(1);
  });

  it("IntroStage: без displayName — userLogin и fallback-символ", () => {
    render(
      <IntroStage
        twitchUser={{ userLogin: "zelda" } as never}
        durationMs={7000}
        onComplete={vi.fn()}
      />
    );
    expect(screen.getByText(/zelda/i)).toBeTruthy();
  });

  it("WaitingStage: fadeOut и onComplete по таймеру дефолтной длительности", () => {
    vi.useFakeTimers();
    const onComplete = vi.fn();
    const { container } = render(<WaitingStage onComplete={onComplete} />);
    expect(container.firstElementChild).toBeTruthy();

    act(() => {
      vi.advanceTimersByTime(2400);
    });
    expect(onComplete).not.toHaveBeenCalled();

    act(() => {
      vi.advanceTimersByTime(600);
    });
    expect(onComplete).toHaveBeenCalledTimes(1);
  });
});
