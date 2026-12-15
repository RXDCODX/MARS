import { act, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import useTwitchStore from "@/shared/stores/twitchStore";

import ResultStage from "./ResultStage";

const sendMessage = vi.fn();

const track = (overrides: Record<string, unknown> = {}) =>
  ({
    id: "t1",
    number: 7,
    title: "Мiku Song",
    artist: "Miku",
    url: "https://example.test/track.mp3",
    thumbnailUrl: "",
    ...overrides,
  }) as never;

const twitchUser = (overrides: Record<string, unknown> = {}) =>
  ({
    displayName: "MikuFan",
    chatColor: "#ff00aa",
    ...overrides,
  }) as never;

beforeEach(() => {
  sendMessage.mockClear();
  useTwitchStore.setState({ sendMsgToPyrokxnezxz: sendMessage } as never);
});

afterEach(() => {
  vi.useRealTimers();
});

describe("ResultStage", () => {
  it("announces the track once and renders user, track and number", () => {
    const onComplete = vi.fn();
    const { rerender } = render(
      <ResultStage
        track={track()}
        twitchUser={twitchUser()}
        onComplete={onComplete}
      />
    );

    expect(sendMessage).toHaveBeenCalledTimes(1);
    expect(sendMessage).toHaveBeenCalledWith(
      "@MikuFan, выпал трек: Miku - Мiku Song (#7) https://example.test/track.mp3"
    );
    expect(
      screen.getByText("Мику решила сегодня благословить тебя")
    ).toBeTruthy();
    expect(screen.getByText("MikuFan")).toBeTruthy();
    expect(screen.getByText(/Miku - Мiku Song/)).toBeTruthy();
    expect(screen.getByText("Трек #7")).toBeTruthy();
    expect(
      screen.getByText("Пусть этот трек наполнит эфир чистой магией.")
    ).toBeTruthy();

    rerender(
      <ResultStage
        track={track()}
        twitchUser={twitchUser()}
        onComplete={onComplete}
      />
    );
    expect(sendMessage).toHaveBeenCalledTimes(1);
  });

  it("applies fade-out 600ms before completing at the default duration", () => {
    vi.useFakeTimers();
    const onComplete = vi.fn();
    render(
      <ResultStage
        track={track()}
        twitchUser={twitchUser()}
        onComplete={onComplete}
      />
    );

    const article = screen.getByText("MikuFan").closest("article")!;
    expect(article.className).toContain("fadeIn");

    act(() => vi.advanceTimersByTime(6399));
    expect(article.className).toContain("fadeIn");
    expect(onComplete).not.toHaveBeenCalled();

    act(() => vi.advanceTimersByTime(1));
    expect(article.className).toContain("fadeOut");

    act(() => vi.advanceTimersByTime(599));
    expect(onComplete).not.toHaveBeenCalled();

    act(() => vi.advanceTimersByTime(1));
    expect(onComplete).toHaveBeenCalledTimes(1);
  });

  it("respects a custom durationMs", () => {
    vi.useFakeTimers();
    const onComplete = vi.fn();
    render(
      <ResultStage
        track={track()}
        twitchUser={twitchUser()}
        durationMs={2000}
        onComplete={onComplete}
      />
    );

    act(() => vi.advanceTimersByTime(2000));
    expect(onComplete).toHaveBeenCalledTimes(1);
  });

  it("uses the thumbnail as background and the user chat color", () => {
    render(
      <ResultStage
        track={track({ thumbnailUrl: "https://example.test/cover.jpg" })}
        twitchUser={twitchUser()}
        onComplete={vi.fn()}
      />
    );

    const article = screen.getByText("MikuFan").closest("article")!;
    expect(article.style.backgroundImage).toContain(
      "https://example.test/cover.jpg"
    );
    expect(screen.getByText("MikuFan").getAttribute("style")).toContain(
      "color: rgb(255, 0, 170)"
    );
  });

  it("falls back to the highlight color without a chat color or cover", () => {
    render(
      <ResultStage
        track={track()}
        twitchUser={twitchUser({ chatColor: undefined })}
        onComplete={vi.fn()}
      />
    );

    const article = screen.getByText("MikuFan").closest("article")!;
    expect(article.style.backgroundImage).toBe("");
    expect(screen.getByText("MikuFan").getAttribute("style")).toContain(
      "color: rgb(57, 197, 187)"
    );
  });

  it("clears its timers on unmount", () => {
    vi.useFakeTimers();
    const onComplete = vi.fn();
    const { unmount } = render(
      <ResultStage
        track={track()}
        twitchUser={twitchUser()}
        onComplete={onComplete}
      />
    );

    unmount();
    act(() => vi.advanceTimersByTime(10_000));
    expect(onComplete).not.toHaveBeenCalled();
  });
});
