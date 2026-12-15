import { act, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

const playerCaptured = vi.hoisted(() => ({
  volume: undefined as number | undefined,
}));

vi.mock("react-player", () => ({
  default: (properties: {
    volume?: number;
    onPlay?: () => void;
    onPause?: () => void;
    onEnded?: () => void;
    onError?: () => void;
  }) => {
    playerCaptured.volume = properties.volume;
    return (
      <div data-testid="react-player">
        <button
          type="button"
          data-testid="player-play"
          onClick={properties.onPlay}
        >
          play
        </button>
        <button
          type="button"
          data-testid="player-pause"
          onClick={properties.onPause}
        >
          pause
        </button>
        <button
          type="button"
          data-testid="player-ended"
          onClick={properties.onEnded}
        >
          ended
        </button>
        <button
          type="button"
          data-testid="player-error"
          onClick={properties.onError}
        >
          error
        </button>
      </div>
    );
  },
}));

vi.mock("./components/stages/WaitingStage", () => ({
  default: ({ onComplete }: { onComplete?: () => void }) => (
    <div data-testid="waiting-stage">
      <button type="button" data-testid="waiting-done" onClick={onComplete}>
        waiting done
      </button>
    </div>
  ),
}));

vi.mock("./components/stages/IntroStage", () => ({
  default: ({
    twitchUser,
    onComplete,
  }: {
    twitchUser: { displayName: string };
    onComplete: () => void;
  }) => (
    <div data-testid="intro-stage">
      {twitchUser.displayName}
      <button type="button" onClick={onComplete}>
        intro done
      </button>
    </div>
  ),
}));

vi.mock("./components/stages/RouletteStage", () => ({
  default: ({ onComplete }: { onComplete: () => void }) => (
    <div data-testid="roulette-stage">
      <button type="button" onClick={onComplete}>
        roulette done
      </button>
    </div>
  ),
}));

vi.mock("./components/stages/ResultStage", () => ({
  default: ({
    track,
    onComplete,
  }: {
    track: { title: string };
    onComplete: () => void;
  }) => (
    <div data-testid="result-stage">
      {track.title}
      <button type="button" onClick={onComplete}>
        result done
      </button>
    </div>
  ),
}));

import MikuMonday from "./MikuMonday";
import useMikuMondayStore from "./store/mikuMondayStore";

const selectedTrack = {
  id: "t1",
  number: 1,
  title: "Song One",
  artist: "Artist One",
  url: "https://example.test/t1.mp3",
  thumbnailUrl: "",
};
const otherTrack = {
  id: "t2",
  number: 2,
  title: "Song Two",
  artist: "Artist Two",
  url: "https://example.test/t2.mp3",
  thumbnailUrl: "",
};

const alert = {
  id: "alert-1",
  queueId: "alert-1",
  selectedTrack,
  availableTracks: [selectedTrack, otherTrack],
  skipAvailableTracksUpdate: false,
  twitchUser: {
    twitchId: "u1",
    userLogin: "mikufan",
    displayName: "MikuFan",
    isModerator: false,
    isVip: false,
    isBroadcaster: false,
    lastUpdated: "2026-01-01T00:00:00.000Z",
    createdAt: "2026-01-01T00:00:00.000Z",
    isInBlockList: false,
    isSimpleUser: true,
  },
};

async function walkToResult() {
  render(<MikuMonday />);
  await screen.findByTestId("intro-stage");
  await act(async () => {
    screen.getByRole("button", { name: "intro done" }).click();
  });
  await screen.findByTestId("roulette-stage");
  await act(async () => {
    screen.getByRole("button", { name: "roulette done" }).click();
  });
  await screen.findByTestId("result-stage");
  await waitFor(() => {
    expect(screen.queryByTestId("react-player")).toBeTruthy();
  });
}

beforeEach(() => {
  vi.useRealTimers();
  playerCaptured.volume = undefined;
  vi.spyOn(console, "log").mockImplementation(() => {});
  vi.spyOn(console, "warn").mockImplementation(() => {});
  HTMLMediaElement.prototype.load = vi.fn() as never;
  HTMLMediaElement.prototype.play = vi.fn(async () => {}) as never;
  HTMLMediaElement.prototype.pause = vi.fn() as never;
  useMikuMondayStore.setState({
    currentAlert: undefined,
    alerts: [],
    isAlertShowing: false,
    availableTracks: [],
    availableTracksCount: 0,
  } as never);
});

describe("MikuMonday", () => {
  it("renders waiting stage and background video without an alert", async () => {
    const { container } = render(<MikuMonday />);
    expect(await screen.findByTestId("waiting-stage")).toBeTruthy();
    expect(container.querySelector("video")).toBeTruthy();
    expect(screen.queryByTestId("intro-stage")).toBeNull();
  });

  it("walks intro -> roulette -> result -> waiting for an alert", async () => {
    useMikuMondayStore.setState({ currentAlert: alert } as never);
    render(<MikuMonday />);

    const intro = await screen.findByTestId("intro-stage");
    expect(intro.textContent).toContain("MikuFan");

    await act(async () => {
      screen.getByRole("button", { name: "intro done" }).click();
    });
    expect(await screen.findByTestId("roulette-stage")).toBeTruthy();

    await act(async () => {
      screen.getByRole("button", { name: "roulette done" }).click();
    });
    const result = await screen.findByTestId("result-stage");
    expect(result.textContent).toContain("Song One");

    // Background track (t2) is picked while an alert is on screen.
    await waitFor(() => {
      expect(screen.queryByTestId("react-player")).toBeTruthy();
    });

    vi.useFakeTimers();
    await act(async () => {
      screen.getByRole("button", { name: "result done" }).click();
    });
    await act(async () => {
      vi.advanceTimersByTime(2100);
    });
    expect(useMikuMondayStore.getState().currentAlert).toBeUndefined();
    vi.useRealTimers();
    expect(await screen.findByTestId("waiting-stage")).toBeTruthy();
  });

  it("кликабельна заглушка waiting-стейджа", async () => {
    render(<MikuMonday />);
    await act(async () => {
      screen.getByTestId("waiting-done").click();
    });
    expect(screen.getByTestId("waiting-stage")).toBeTruthy();
  });

  it("фейдит фоновый трек: play поднимает громкость, pause/ended/error гасят", async () => {
    useMikuMondayStore.setState({ currentAlert: alert } as never);
    await walkToResult();

    vi.useFakeTimers();
    try {
      await act(async () => {
        screen.getByTestId("player-play").click();
      });
      await act(async () => {
        vi.advanceTimersByTime(5500);
      });
      expect(playerCaptured.volume).toBeCloseTo(0.25);

      await act(async () => {
        screen.getByTestId("player-pause").click();
      });
      await act(async () => {
        vi.advanceTimersByTime(5500);
      });
      expect(playerCaptured.volume).toBe(0);

      // ended при нулевой громкости уходит в ранний выход fade без интервала.
      await act(async () => {
        screen.getByTestId("player-ended").click();
      });
      expect(playerCaptured.volume).toBe(0);

      await act(async () => {
        screen.getByTestId("player-play").click();
      });
      await act(async () => {
        vi.advanceTimersByTime(1000);
      });
      expect(playerCaptured.volume).toBeGreaterThan(0);

      await act(async () => {
        screen.getByTestId("player-error").click();
      });
      await act(async () => {
        vi.advanceTimersByTime(5500);
      });
      expect(playerCaptured.volume).toBe(0);
    } finally {
      vi.useRealTimers();
    }
  });

  it("предупреждает, когда полного трека победителя нет в availableTracks", async () => {
    const warn = vi.spyOn(console, "warn").mockImplementation(() => {});
    useMikuMondayStore.setState({
      currentAlert: { ...alert, availableTracks: [otherTrack] },
    } as never);
    render(<MikuMonday />);
    await screen.findByTestId("intro-stage");
    await act(async () => {
      screen.getByRole("button", { name: "intro done" }).click();
    });

    expect(await screen.findByTestId("roulette-stage")).toBeTruthy();
    expect(warn).toHaveBeenCalledWith(
      expect.stringContaining("Не найден полный объект трека"),
      expect.objectContaining({ prizeId: "t1" })
    );
    warn.mockRestore();
  });

  it("снимает фоновый трек после завершения алерта", async () => {
    useMikuMondayStore.setState({ currentAlert: alert } as never);
    await walkToResult();

    vi.useFakeTimers();
    try {
      await act(async () => {
        screen.getByRole("button", { name: "result done" }).click();
      });
      await act(async () => {
        vi.advanceTimersByTime(2100);
      });
      // Эффект очистки фонового трека планирует timeout(0) уже после dequeue.
      await act(async () => {
        vi.advanceTimersByTime(100);
      });
      expect(useMikuMondayStore.getState().currentAlert).toBeUndefined();
      expect(screen.queryByTestId("react-player")).toBeNull();
    } finally {
      vi.useRealTimers();
    }
  });

  it("снимает фоновый трек, когда кандидатов больше нет", async () => {
    useMikuMondayStore.setState({ currentAlert: alert } as never);
    await walkToResult();
    expect(screen.getByTestId("react-player")).toBeTruthy();

    const nextAlert = {
      ...alert,
      id: "alert-2",
      queueId: "alert-2",
      selectedTrack: otherTrack,
      availableTracks: [otherTrack],
    };
    await act(async () => {
      useMikuMondayStore.setState({ currentAlert: nextAlert } as never);
    });

    await waitFor(() => {
      expect(screen.queryByTestId("react-player")).toBeNull();
    });
  });

  it("новый алерт во время паузы после результата отменяет dequeue по таймеру", async () => {
    useMikuMondayStore.setState({ currentAlert: alert } as never);
    await walkToResult();

    vi.useFakeTimers();
    try {
      await act(async () => {
        screen.getByRole("button", { name: "result done" }).click();
      });
      const nextAlert = {
        ...alert,
        id: "alert-2",
        queueId: "alert-2",
        twitchUser: { ...alert.twitchUser, displayName: "SecondFan" },
      };
      await act(async () => {
        useMikuMondayStore.setState({ currentAlert: nextAlert } as never);
      });
      await act(async () => {
        vi.advanceTimersByTime(2100);
      });

      const intro = screen.queryByTestId("intro-stage");
      expect(intro).toBeTruthy();
      expect(intro?.textContent).toContain("SecondFan");
      expect(useMikuMondayStore.getState().currentAlert?.id).toBe("alert-2");
    } finally {
      vi.useRealTimers();
    }
  });

  it("предупреждает при отказе video.play()", async () => {
    const warn = vi.spyOn(console, "warn").mockImplementation(() => {});
    const play = HTMLMediaElement.prototype.play as unknown as {
      mockRejectedValueOnce: (error: Error) => void;
    };
    play.mockRejectedValueOnce(new Error("video blocked"));
    useMikuMondayStore.setState({ currentAlert: alert } as never);
    render(<MikuMonday />);

    await screen.findByTestId("intro-stage");
    await waitFor(() => {
      expect(warn).toHaveBeenCalledWith(
        "[MikuMonday] Не удалось воспроизвести видео:",
        expect.any(Error)
      );
    });
    warn.mockRestore();
  });

  it("cleanup при размонтировании снимает ожидающий dequeue-таймер", async () => {
    useMikuMondayStore.setState({ currentAlert: alert } as never);
    const view = render(<MikuMonday />);
    await screen.findByTestId("intro-stage");
    await act(async () => {
      screen.getByRole("button", { name: "intro done" }).click();
    });
    await screen.findByTestId("roulette-stage");
    await act(async () => {
      screen.getByRole("button", { name: "roulette done" }).click();
    });
    await screen.findByTestId("result-stage");

    vi.useFakeTimers();
    try {
      await act(async () => {
        screen.getByRole("button", { name: "result done" }).click();
      });
      view.unmount();
      await act(async () => {
        vi.advanceTimersByTime(5000);
      });
      expect(useMikuMondayStore.getState().currentAlert?.id).toBe("alert-1");
    } finally {
      vi.useRealTimers();
    }
  });

  it("смена алерта до срабатывания stage-sync снимает предыдущий таймер", async () => {
    render(<MikuMonday />);
    await screen.findByTestId("waiting-stage");

    vi.useFakeTimers();
    try {
      await act(async () => {
        useMikuMondayStore.setState({ currentAlert: alert } as never);
      });
      const nextAlert = {
        ...alert,
        id: "alert-2",
        queueId: "alert-2",
        twitchUser: { ...alert.twitchUser, displayName: "SecondFan" },
      };
      await act(async () => {
        useMikuMondayStore.setState({ currentAlert: nextAlert } as never);
      });
      await act(async () => {
        vi.advanceTimersByTime(100);
      });

      const intro = screen.queryByTestId("intro-stage");
      expect(intro?.textContent).toContain("SecondFan");
    } finally {
      vi.useRealTimers();
    }
  });
});
