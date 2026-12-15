import { act, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("react-player", () => ({
  default: () => <div data-testid="react-player" />,
}));

vi.mock("./components/stages/WaitingStage", () => ({
  default: () => <div data-testid="waiting-stage" />,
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

beforeEach(() => {
  vi.useRealTimers();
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
});
